using Corvus.Text.Json;
using Corvus.Text.Json.RuntimeEvaluator;

namespace Corvus.Text.Json.RuntimeEvaluator.Tests.Unit;

[TestClass]
public class ResultsTests
{
    private const string PersonSchema = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "type": "object",
          "title": "Person",
          "properties": {
            "name": {"type": "string", "minLength": 1, "description": "The name"},
            "age": {"type": "integer", "minimum": 0}
          },
          "required": ["name"],
          "additionalProperties": false
        }
        """;

    private static List<(bool IsMatch, string Eval, string Schema, string Document, string Message)> Collect(string schema, string instance, JsonSchemaResultsLevel level, out bool valid)
    {
        using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile(schema);
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(instance);
        using JsonSchemaResultsCollector collector = JsonSchemaResultsCollector.Create(level);
        valid = evaluator.Evaluate(doc.RootElement, collector);
        var results = new List<(bool, string, string, string, string)>();
        foreach (JsonSchemaResultsCollector.Result r in collector.EnumerateResults())
        {
            results.Add((r.IsMatch, r.GetEvaluationLocationText(), r.GetSchemaEvaluationLocationText(), r.GetDocumentEvaluationLocationText(), r.GetMessageText()));
        }

        return results;
    }

    [TestMethod]
    public void FlagAndCollectingAgree()
    {
        using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile(PersonSchema);
        foreach ((string instance, bool expected) in new[]
        {
            ("""{"name": "a", "age": 3}""", true),
            ("""{"name": "", "age": 3}""", false),
            ("""{"age": 3}""", false),
            ("""{"name": "a", "extra": 1}""", false),
            ("""{"name": "a", "age": -1}""", false),
            ("[]", false),
        })
        {
            using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(instance);
            Assert.AreEqual(expected, evaluator.Evaluate(doc.RootElement), instance);
            foreach (JsonSchemaResultsLevel level in new[] { JsonSchemaResultsLevel.Basic, JsonSchemaResultsLevel.Detailed, JsonSchemaResultsLevel.Verbose })
            {
                using JsonSchemaResultsCollector collector = JsonSchemaResultsCollector.Create(level);
                Assert.AreEqual(expected, evaluator.Evaluate(doc.RootElement, collector), $"{instance} at {level}");
            }
        }
    }

    [TestMethod]
    public void BasicResultsReportFailingKeywordWithLocations()
    {
        var results = Collect(PersonSchema, """{"name": "", "age": -1}""", JsonSchemaResultsLevel.Basic, out bool valid);
        Assert.IsFalse(valid);
        var failures = results.Where(r => !r.IsMatch).ToList();
        string dump = string.Join("\n", failures);
        Assert.IsTrue(failures.Any(f => f.Eval.EndsWith("/minLength") && f.Document == "/name"), dump);
        Assert.IsTrue(failures.Any(f => f.Eval.EndsWith("/minimum") && f.Document == "/age"), dump);
        Assert.IsTrue(failures.Any(f => f.Schema == "/properties/name"), dump);
    }

    [TestMethod]
    public void VerboseAnnotationsAreProduced()
    {
        using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile(PersonSchema);
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse("""{"name": "a"}""");
        using JsonSchemaResultsCollector collector = JsonSchemaResultsCollector.Create(JsonSchemaResultsLevel.Verbose);
        Assert.IsTrue(evaluator.Evaluate(doc.RootElement, collector));
        var annotations = JsonSchemaAnnotationProducer.CollectAnnotations(collector);
        Assert.IsTrue(annotations.TryGetValue(("", "title"), out var title), string.Join(",", annotations.Keys));
        Assert.AreEqual("\"Person\"", title["#"]);
        Assert.IsTrue(annotations.TryGetValue(("/name", "description"), out var description));
        Assert.AreEqual("\"The name\"", description["#/properties/name"]);
    }

    [TestMethod]
    public void CollectorIsReusableAcrossEvaluations()
    {
        using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile(PersonSchema);
        for (int i = 0; i < 3; i++)
        {
            using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse("""{"age": "x"}""");
            using JsonSchemaResultsCollector collector = JsonSchemaResultsCollector.Create(JsonSchemaResultsLevel.Detailed);
            Assert.IsFalse(evaluator.Evaluate(doc.RootElement, collector));
            Assert.IsTrue(collector.GetResultCount() > 0);
        }
    }

    /// <summary>
    /// Generated models report the keyword's message on a match as well as on a mismatch; verbose consumers
    /// (and the core library's schema-location tests) depend on that text being present.
    /// </summary>
    [TestMethod]
    public void MatchingKeywordsCarryTheGeneratedModelMessage()
    {
        const string schema = """
            {
              "$schema": "https://json-schema.org/draft/2020-12/schema",
              "type": ["integer", "array"],
              "uniqueItems": true,
              "properties": { "n": { "type": "integer" } }
            }
            """;

        var results = Collect(schema, "[1, 2]", JsonSchemaResultsLevel.Verbose, out bool valid);
        Assert.IsTrue(valid);
        string dump = string.Join("\n", results);
        Assert.IsTrue(results.Any(r => r.IsMatch && r.Eval == "/type" && r.Message == "The value was expected to be of type '[\"array\", \"integer\"]'"), dump);
        Assert.IsTrue(results.Any(r => r.IsMatch && r.Eval == "/uniqueItems" && r.Message.Length > 0), dump);

        results = Collect(schema, "[1, 1]", JsonSchemaResultsLevel.Verbose, out valid);
        Assert.IsFalse(valid);
        dump = string.Join("\n", results);
        Assert.IsTrue(results.Any(r => !r.IsMatch && r.Eval == "/uniqueItems" && r.Message.Length > 0), dump);

        results = Collect("""{"type": "integer"}""", "3", JsonSchemaResultsLevel.Verbose, out valid);
        Assert.IsTrue(valid);
        dump = string.Join("\n", results);
        Assert.IsTrue(results.Any(r => r.IsMatch && r.Eval == "/type" && r.Message == "The value was expected to be of type 'integer'"), dump);
    }

    /// <summary>
    /// The annotations of an instance location are not contiguous in the results when several subschemas apply to it,
    /// and the JSON written for them still has each instance location once.
    /// </summary>
    [TestMethod]
    [DataRow(
        """{"allOf": [{"title": "T", "properties": {"a": {"title": "A"}}}, {"description": "D", "properties": {"a": {"description": "AD"}}}]}""",
        """{"a": 1}""",
        """{"/a":{"title":{"#/allOf/0/properties/a":"A"},"description":{"#/allOf/1/properties/a":"AD"}},"":{"title":{"#/allOf/0":"T"},"description":{"#/allOf/1":"D"}}}""")]
    [DataRow(
        """{"allOf": [{"title": "T0", "properties": {"a": {"title": "A0"}}}, {"title": "T1", "properties": {"a": {"title": "A1"}}}]}""",
        """{"a": 1}""",
        """{"/a":{"title":{"#/allOf/0/properties/a":"A0","#/allOf/1/properties/a":"A1"}},"":{"title":{"#/allOf/0":"T0","#/allOf/1":"T1"}}}""")]
    [DataRow("""{"type": "integer"}""", "1", "{}")]
    [DataRow("""{"title": "T"}""", "1", """{"":{"title":{"#":"T"}}}""")]
    public void WriteAnnotationsToWritesEachInstanceLocationOnce(string schema, string instance, string expected)
    {
        using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile(schema);
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(instance);
        using JsonSchemaResultsCollector collector = JsonSchemaResultsCollector.Create(JsonSchemaResultsLevel.Verbose);
        Assert.IsTrue(evaluator.Evaluate(doc.RootElement, collector));

        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, default))
        {
            JsonSchemaAnnotationProducer.WriteAnnotationsTo(collector, writer);
        }

        Assert.AreEqual(expected, System.Text.Encoding.UTF8.GetString(buffer.ToArray()));
    }
}
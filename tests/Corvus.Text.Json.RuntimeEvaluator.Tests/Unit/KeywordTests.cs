using Corvus.Text.Json.RuntimeEvaluator;

namespace Corvus.Text.Json.RuntimeEvaluator.Tests.Unit;

[TestClass]
public class KeywordTests
{
    private static bool Eval(string schema, string instance, JsonSchemaEvaluatorOptions? options = null)
    {
        using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile(schema, options);
        return evaluator.Evaluate(instance);
    }

    [TestMethod]
    [DataRow("1", true)]
    [DataRow("1.0", true)]
    [DataRow("1e2", true)]
    [DataRow("1.5", false)]
    [DataRow("1e-2", false)]
    [DataRow("\"1\"", false)]
    public void IntegerType(string instance, bool expected)
    {
        Assert.AreEqual(expected, Eval("""{"type": "integer"}""", instance));
    }

    [TestMethod]
    public void NumericBoundsUseDecimalComparison()
    {
        Assert.IsTrue(Eval("""{"maximum": 12345678901234567890.5}""", "12345678901234567890"));
        Assert.IsFalse(Eval("""{"maximum": 12345678901234567890.5}""", "12345678901234567891"));
        Assert.IsTrue(Eval("""{"multipleOf": 0.0001}""", "0.0075"));
        Assert.IsFalse(Eval("""{"multipleOf": 0.0001}""", "0.00751"));
        Assert.IsTrue(Eval("""{"multipleOf": 1e-8}""", "12391239123"));
    }

    [TestMethod]
    [DataRow("""{"multipleOf": 0.25}""", "0.5", true)]
    [DataRow("""{"multipleOf": 0.25}""", "0.6", false)]
    [DataRow("""{"multipleOf": 2.5}""", "5", true)]
    [DataRow("""{"multipleOf": 2.5}""", "6", false)]
    [DataRow("""{"multipleOf": 25}""", "50", true)]
    [DataRow("""{"multipleOf": 25}""", "60", false)]
    [DataRow("""{"multipleOf": 25}""", "1.5e2", true)]
    [DataRow("""{"multipleOf": 25}""", "1.6e2", false)]
    [DataRow("""{"minimum": 0.0, "multipleOf": 25}""", "50", true)]
    [DataRow("""{"minimum": 0.0, "multipleOf": 25}""", "60", false)]
    [DataRow("""{"multipleOf": 10000000000000000005}""", "20000000000000000010", true)]
    [DataRow("""{"multipleOf": 10000000000000000005}""", "20000000000000000011", false)]
    [DataRow("""{"multipleOf": 300000000000000000000000000007}""", "600000000000000000000000000014000", true)]
    [DataRow("""{"multipleOf": 300000000000000000000000000007}""", "600000000000000000000000000015000", false)]
    [DataRow("""{"multipleOf": 524288}""", "1e18", false)]
    [DataRow("""{"multipleOf": 524288}""", "1e19", true)]
    public void MultipleOfCountsTrailingZeros(string schema, string instance, bool expected)
    {
        // Issue #1095: a multiple whose normalized significand needs right-padded zeros to
        // align with the divisor, in every engine and at every results level.
        AssertEveryMode(schema, instance, expected);
    }

    [TestMethod]
    [DataRow("""{"minimum": 0.011}""", "0.01", false)]
    [DataRow("""{"minimum": 0.011}""", "0.011", true)]
    [DataRow("""{"minimum": 0.011}""", "0.012", true)]
    [DataRow("""{"maximum": 0.01}""", "0.09", false)]
    [DataRow("""{"maximum": 0.01}""", "0.01", true)]
    [DataRow("""{"maximum": 0.01}""", "0.009", true)]
    [DataRow("""{"exclusiveMinimum": 0.01}""", "0.02", true)]
    [DataRow("""{"exclusiveMinimum": 0.01}""", "0.01", false)]
    [DataRow("""{"exclusiveMaximum": 0.011}""", "0.01", true)]
    [DataRow("""{"exclusiveMaximum": 0.011}""", "0.011", false)]
    [DataRow("""{"const": 0.01}""", "0.02", false)]
    [DataRow("""{"const": 0.01}""", "0.01", true)]
    [DataRow("""{"const": 0.01}""", "1e-2", true)]
    [DataRow("""{"enum": [0.01]}""", "0.02", false)]
    [DataRow("""{"enum": [0.01]}""", "0.01", true)]
    [DataRow("""{"minimum": -0.011}""", "-0.012", false)]
    [DataRow("""{"minimum": -0.011}""", "-0.01", true)]
    public void SmallDecimalsCompareByDigits(string schema, string instance, bool expected)
    {
        // Issue #1096: distinct values of the same magnitude below 0.1.
        AssertEveryMode(schema, instance, expected);
    }

    [TestMethod]
    [DataRow("""{"type": "integer"}""", "1.5e-2147483648", false)]
    [DataRow("""{"type": "integer"}""", "1.5e-2147483650", false)]
    [DataRow("""{"type": "integer"}""", "1e-9999999999", false)]
    [DataRow("""{"type": "integer"}""", "1.5e2147483648", true)]
    [DataRow("""{"type": "integer"}""", "1e9999999999", true)]
    [DataRow("""{"type": "integer"}""", "1e99999999999999999999999", true)]
    [DataRow("""{"type": "integer"}""", "0e9999999999", true)]
    [DataRow("""{"type": "integer"}""", "-0.0e-99999999999999999999999", true)]
    [DataRow("""{"maximum": 100}""", "1e2147483647", false)]
    [DataRow("""{"maximum": 100}""", "1.5e2147483647", false)]
    [DataRow("""{"maximum": 100}""", "1e9999999999", false)]
    [DataRow("""{"maximum": 100}""", "-1e9999999999", true)]
    [DataRow("""{"maximum": 100}""", "0e9999999999", true)]
    [DataRow("""{"minimum": 100}""", "1e2147483647", true)]
    [DataRow("""{"minimum": 100}""", "1e9999999999", true)]
    [DataRow("""{"minimum": 100}""", "-1e2147483647", false)]
    [DataRow("""{"minimum": 0.5}""", "0.05e-2147483648", false)]
    [DataRow("""{"exclusiveMinimum": 0}""", "1e-9999999999", true)]
    [DataRow("""{"exclusiveMaximum": 1}""", "1e-9999999999", true)]
    [DataRow("""{"multipleOf": 0.5}""", "1e2147483647", true)]
    [DataRow("""{"multipleOf": 0.5}""", "1e9999999999", true)]
    [DataRow("""{"multipleOf": 100}""", "1.5e-2147483648", false)]
    [DataRow("""{"multipleOf": 100}""", "1e-2147483648", false)]
    [DataRow("""{"const": 1}""", "1e9999999999", false)]
    [DataRow("""{"const": 0}""", "0e9999999999", true)]
    [DataRow("""{"enum": [1, 2]}""", "1e-9999999999", false)]
    [DataRow("""{"uniqueItems": true}""", "[1, 1e9999999999]", true)]
    [DataRow("""{"uniqueItems": true}""", "[0, 0e9999999999]", false)]
    public void ExponentsBeyondTheRangeOfAnInt(string schema, string instance, bool expected)
    {
        // The exponent as written, or once it is adjusted for the digits, does not fit in an int.
        AssertEveryMode(schema, instance, expected);
    }

    private static void AssertEveryMode(string schema, string instance, bool expected)
    {
        foreach (JsonSchemaCodeGeneration generation in new[] { JsonSchemaCodeGeneration.Disabled, JsonSchemaCodeGeneration.Eager })
        {
            var options = new JsonSchemaEvaluatorOptions { CodeGeneration = generation };
            using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile(schema, options);
            Assert.AreEqual(expected, evaluator.Evaluate(instance), $"{generation}, boolean");

            foreach (JsonSchemaResultsLevel level in new[] { JsonSchemaResultsLevel.Basic, JsonSchemaResultsLevel.Detailed, JsonSchemaResultsLevel.Verbose })
            {
                using JsonSchemaResultsCollector collector = JsonSchemaResultsCollector.Create(level);
                Assert.AreEqual(expected, evaluator.Evaluate(instance, collector), $"{generation}, {level}");
            }
        }
    }

    [TestMethod]
    public void StringLengthCountsCodePoints()
    {
        Assert.IsTrue(Eval("""{"maxLength": 2}""", "\"\\uD83D\\uDCA9\\uD83D\\uDCA9\""));
        Assert.IsFalse(Eval("""{"maxLength": 1}""", "\"\\uD83D\\uDCA9\\uD83D\\uDCA9\""));
        Assert.IsTrue(Eval("""{"minLength": 2}""", "\"é1\""));
    }

    [TestMethod]
    public void PatternUsesEcma262Semantics()
    {
        Assert.IsTrue(Eval("""{"pattern": "^\\d+$"}""", "\"123\""));
        Assert.IsFalse(Eval("""{"pattern": "^\\d+$"}""", "\"١٢٣\""), "non-ASCII digits are not \\d in ECMA-262");
        Assert.IsTrue(Eval("""{"pattern": "^abc"}""", "\"abcdef\""));
        Assert.IsFalse(Eval("""{"pattern": "^abc"}""", "\"xabc\""));
        Assert.IsTrue(Eval("""{"pattern": "^.{2,4}$"}""", "\"abc\""));
        Assert.IsFalse(Eval("""{"pattern": "^.{2,4}$"}""", "\"abcde\""));
    }

    [TestMethod]
    public void EnumAndConst()
    {
        Assert.IsTrue(Eval("""{"enum": ["a", "b"]}""", "\"b\""));
        Assert.IsFalse(Eval("""{"enum": ["a", "b"]}""", "\"c\""));
        Assert.IsTrue(Eval("""{"enum": [1, {"x": [1, 2]}, null]}""", """{"x": [1, 2]}"""));
        Assert.IsFalse(Eval("""{"enum": [1, {"x": [1, 2]}, null]}""", """{"x": [2, 1]}"""));
        Assert.IsTrue(Eval("""{"const": 1.0}""", "1"));
        Assert.IsTrue(Eval("""{"const": {"a": [1, "b"]}}""", """{"a": [1, "b"]}"""));
        Assert.IsFalse(Eval("""{"const": "a"}""", "\"b\""));
    }

    [TestMethod]
    public void ObjectKeywordsInOnePass()
    {
        const string schema = """
            {
              "properties": {"a": {"type": "integer"}, "b": true},
              "patternProperties": {"^x": {"type": "string"}},
              "additionalProperties": {"type": "boolean"},
              "required": ["a"],
              "dependentRequired": {"b": ["c"]},
              "dependentSchemas": {"c": {"properties": {"d": {"type": "null"}}}},
              "propertyNames": {"maxLength": 3},
              "minProperties": 1,
              "maxProperties": 6
            }
            """;
        Assert.IsTrue(Eval(schema, """{"a": 1}"""));
        Assert.IsFalse(Eval(schema, """{"a": "1"}"""));
        Assert.IsFalse(Eval(schema, """{"b": 1}"""), "required a");
        Assert.IsTrue(Eval(schema, """{"a": 1, "xy": "s"}"""));
        Assert.IsFalse(Eval(schema, """{"a": 1, "xy": 1}"""));
        Assert.IsTrue(Eval(schema, """{"a": 1, "z": true}"""));
        Assert.IsFalse(Eval(schema, """{"a": 1, "z": 1}"""));
        Assert.IsFalse(Eval(schema, """{"a": 1, "b": 1}"""), "b requires c");
        Assert.IsTrue(Eval(schema, """{"a": 1, "b": 1, "c": true}"""));
        Assert.IsFalse(Eval(schema, """{"a": 1, "c": true, "d": 1}"""), "dependent schema");
        Assert.IsFalse(Eval(schema, """{"a": 1, "long": true}"""), "propertyNames");
        Assert.IsFalse(Eval(schema, "{}"), "minProperties");
    }

    [TestMethod]
    public void ArrayKeywordsInOnePass()
    {
        const string schema = """
            {
              "prefixItems": [{"type": "integer"}, {"type": "string"}],
              "items": {"type": "boolean"},
              "contains": {"const": true},
              "minContains": 1,
              "maxContains": 2,
              "uniqueItems": true,
              "minItems": 1,
              "maxItems": 5
            }
            """;
        Assert.IsTrue(Eval(schema, """[1, "a", true]"""));
        Assert.IsFalse(Eval(schema, """[1, "a", 1]"""), "items");
        Assert.IsFalse(Eval(schema, """["a", "a", true]"""), "prefixItems");
        Assert.IsFalse(Eval(schema, """[1, "a", false]"""), "contains");
        Assert.IsFalse(Eval(schema, """[1, "a", true, true, true]"""), "maxContains and uniqueItems");
        Assert.IsFalse(Eval(schema, """[1, "a", true, false, false]"""), "uniqueItems");
        Assert.IsFalse(Eval(schema, "[]"), "minItems");
    }

    [TestMethod]
    public void UnevaluatedItemsAndProperties()
    {
        const string schema = """
            {
              "allOf": [{"properties": {"a": true}}, {"patternProperties": {"^b": true}}],
              "anyOf": [{"required": ["c"], "properties": {"c": true}}, {"required": ["d"], "properties": {"d": true}}],
              "if": {"required": ["e"], "properties": {"e": {"type": "integer"}}},
              "then": {"properties": {"f": true}},
              "unevaluatedProperties": false
            }
            """;
        Assert.IsTrue(Eval(schema, """{"a": 1, "b1": 2, "c": 3}"""));
        Assert.IsTrue(Eval(schema, """{"c": 3, "d": 4}"""));
        Assert.IsFalse(Eval(schema, """{"c": 3, "x": 4}"""));
        Assert.IsTrue(Eval(schema, """{"c": 3, "e": 1, "f": 2}"""));
        Assert.IsFalse(Eval(schema, """{"c": 3, "e": "s", "f": 2}"""), "if fails so then does not apply and f is unevaluated");
        Assert.IsFalse(Eval(schema, """{"c": 3, "e": "s"}"""), "if fails, e unevaluated");

        const string items = """
            {
              "prefixItems": [true],
              "contains": {"type": "string"},
              "unevaluatedItems": {"type": "integer"}
            }
            """;
        Assert.IsTrue(Eval(items, """["x", 1, "y", 2]"""));
        Assert.IsFalse(Eval(items, """["x", 1, "y", 2.5]"""));
    }

    [TestMethod]
    public void FormatIsAnnotationByDefaultAndAssertionOnRequest()
    {
        const string schema = """{"format": "ipv4"}""";
        Assert.IsTrue(Eval(schema, "\"not an ip\""));
        var assert = new JsonSchemaEvaluatorOptions { AssertFormat = true };
        Assert.IsFalse(Eval(schema, "\"not an ip\"", assert));
        Assert.IsTrue(Eval(schema, "\"127.0.0.1\"", assert));
    }

    [TestMethod]
    public void BooleanSchemas()
    {
        Assert.IsTrue(Eval("true", "1"));
        Assert.IsFalse(Eval("false", "1"));
        Assert.IsTrue(Eval("{}", "[1, {}]"));
        Assert.IsFalse(Eval("""{"properties": {"a": false}}""", """{"a": 1}"""));
        Assert.IsTrue(Eval("""{"properties": {"a": false}}""", """{"b": 1}"""));
    }

    [TestMethod]
    public void RunawayRecursionIsDetected()
    {
        using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile("""{"allOf": [{"$ref": "#"}]}""");
        Assert.ThrowsExactly<JsonSchemaEvaluationException>(() => evaluator.Evaluate("1"));
    }

    [TestMethod]
    public void RunawayRecursionThroughDynamicRefIsDetected()
    {
        using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile("""{"$dynamicAnchor": "node", "anyOf": [{"type": "string"}, {"$dynamicRef": "#node"}]}""");
        Assert.IsTrue(evaluator.Evaluate("\"a\""));
        Assert.ThrowsExactly<JsonSchemaEvaluationException>(() => evaluator.Evaluate("1"));
    }

    [TestMethod]
    public void RunawayRecursionThroughDependentSchemaIsDetected()
    {
        using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile("""{"dependentSchemas": {"a": {"not": {"$ref": "#"}}}}""");
        Assert.IsTrue(evaluator.Evaluate("""{"b": 1}"""));
        Assert.ThrowsExactly<JsonSchemaEvaluationException>(() => evaluator.Evaluate("""{"a": 1}"""));
    }

    [TestMethod]
    public void DeepAcyclicInPlaceChainIsNotLimitedByMaxDepth()
    {
        // A 300-link chain of $ref/allOf exceeds MaxDepth, but nothing recurses, so no guard applies.
        var sb = new System.Text.StringBuilder("""{"$ref": "#/$defs/n0", "$defs": {""");
        for (int i = 0; i < 300; i++)
        {
            sb.Append("\"n").Append(i).Append("\": {\"allOf\": [{\"$ref\": \"#/$defs/n").Append(i + 1).Append("\"}]}, ");
        }

        sb.Append("\"n300\": {\"type\": \"integer\"}}}");

        using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile(sb.ToString(), new JsonSchemaEvaluatorOptions { MaxDepth = 16 });
        Assert.IsTrue(evaluator.Evaluate("1"));
        Assert.IsFalse(evaluator.Evaluate("\"x\""));
    }

    [TestMethod]
    public void RecursionThroughConsumingKeywordsIsNotGuarded()
    {
        using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile("""{"type": ["integer", "array"], "items": {"$ref": "#"}}""", new JsonSchemaEvaluatorOptions { MaxDepth = 2 });
        Assert.IsTrue(evaluator.Evaluate("[[[[[[1]]]]]]"));
        Assert.IsFalse(evaluator.Evaluate("[[[[[[\"x\"]]]]]]"));
    }
}

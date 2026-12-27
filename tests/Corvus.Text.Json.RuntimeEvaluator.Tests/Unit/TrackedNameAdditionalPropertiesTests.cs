using System.Text;
using Corvus.Text.Json.RuntimeEvaluator;

namespace Corvus.Text.Json.RuntimeEvaluator.Tests.Unit;

/// <summary>
/// Issue #1098: a member the schema names only in <c>required</c>, <c>dependentRequired</c>, <c>dependentSchemas</c>
/// or <c>dependencies</c> is not declared by <c>properties</c>, so <c>additionalProperties</c> applies to it, with
/// or without a results collector and in either engine.
/// </summary>
[TestClass]
public class TrackedNameAdditionalPropertiesTests
{
    [TestMethod]
    [DataRow("""{"required":["a"],"additionalProperties":false}""", """{"a":1}""", false)]
    [DataRow("""{"required":["a"],"additionalProperties":false}""", """{}""", false)]
    [DataRow("""{"required":["a"],"additionalProperties":false}""", """{"b":1}""", false)]
    [DataRow("""{"properties":{"b":true},"required":["a"],"additionalProperties":false}""", """{"a":1}""", false)]
    [DataRow("""{"properties":{"b":true},"required":["a"],"additionalProperties":false}""", """{"a":1,"b":2}""", false)]
    [DataRow("""{"properties":{"b":true},"required":["b"],"additionalProperties":false}""", """{"b":1}""", true)]
    [DataRow("""{"properties":{"a":true},"required":["a"],"additionalProperties":false}""", """{"a":1}""", true)]
    [DataRow("""{"properties":{"a":{"type":"integer"}},"required":["a","b"],"additionalProperties":false}""", """{"a":1,"b":2}""", false)]
    [DataRow("""{"required":["a"],"additionalProperties":true}""", """{"a":1}""", true)]
    [DataRow("""{"required":["a"],"additionalProperties":{}}""", """{"a":1}""", true)]
    public void RequiredNameWithAdditionalPropertiesFalse(string schema, string instance, bool expected)
    {
        AssertEveryMode(schema, instance, expected);
    }

    [TestMethod]
    [DataRow("""{"required":["a"],"additionalProperties":{"type":"string"}}""", """{"a":1}""", false)]
    [DataRow("""{"required":["a"],"additionalProperties":{"type":"string"}}""", """{"a":"x"}""", true)]
    [DataRow("""{"required":["a"],"additionalProperties":{"type":"string"}}""", """{"a":"x","b":1}""", false)]
    [DataRow("""{"required":["a"],"additionalProperties":{"type":"integer"}}""", """{"a":1.5}""", false)]
    [DataRow("""{"required":["a"],"additionalProperties":{"type":"integer"}}""", """{"a":1.0}""", true)]
    [DataRow("""{"properties":{"b":{"type":"string"}},"required":["a"],"additionalProperties":{"type":"integer"}}""", """{"a":"x","b":"y"}""", false)]
    [DataRow("""{"properties":{"b":{"type":"string"}},"required":["a"],"additionalProperties":{"type":"integer"}}""", """{"a":1,"b":"y"}""", true)]
    [DataRow("""{"required":["a"],"additionalProperties":{"const":"k"}}""", """{"a":"j"}""", false)]
    [DataRow("""{"required":["a"],"additionalProperties":{"const":"k"}}""", """{"a":"k"}""", true)]
    [DataRow("""{"required":["a"],"additionalProperties":{"enum":["k","l"]}}""", """{"a":"m"}""", false)]
    [DataRow("""{"required":["a"],"additionalProperties":{"enum":["k","l"]}}""", """{"a":"l"}""", true)]
    [DataRow("""{"required":["a"],"additionalProperties":{"minLength":2}}""", """{"a":"x"}""", false)]
    [DataRow("""{"required":["a"],"additionalProperties":{"minLength":2}}""", """{"a":"xy"}""", true)]
    [DataRow("""{"required":["a"],"additionalProperties":{"type":"string","maxLength":1}}""", """{"a":1}""", false)]
    [DataRow("""{"required":["a"],"additionalProperties":{"minimum":5}}""", """{"a":4}""", false)]
    [DataRow("""{"required":["a"],"additionalProperties":{"minimum":5}}""", """{"a":5}""", true)]
    [DataRow("""{"required":["a"],"additionalProperties":{"type":"object","minimum":5}}""", """{"a":7}""", false)]
    [DataRow("""{"required":["a"],"additionalProperties":{"type":"object","properties":{"x":{"type":"integer"}},"additionalProperties":false}}""", """{"a":{"x":1}}""", true)]
    [DataRow("""{"required":["a"],"additionalProperties":{"type":"object","properties":{"x":{"type":"integer"}},"additionalProperties":false}}""", """{"a":{"y":1}}""", false)]
    [DataRow("""{"required":["a"],"additionalProperties":{"type":"object","properties":{"x":{"type":"integer"}},"additionalProperties":false}}""", """{"a":1}""", false)]
    [DataRow("""{"required":["a"],"additionalProperties":{"required":["x"],"additionalProperties":false}}""", """{"a":{"x":1}}""", false)]
    public void RequiredNameTakesTheAdditionalPropertiesSchema(string schema, string instance, bool expected)
    {
        AssertEveryMode(schema, instance, expected);
    }

    [TestMethod]
    [DataRow("""{"dependentRequired":{"a":["c"]},"additionalProperties":false}""", """{"a":1,"c":2}""", false)]
    [DataRow("""{"dependentRequired":{"a":["c"]},"additionalProperties":false}""", """{"a":1}""", false)]
    [DataRow("""{"dependentRequired":{"a":["c"]},"additionalProperties":false}""", """{"c":2}""", false)]
    [DataRow("""{"dependentRequired":{"a":["c"]},"additionalProperties":false}""", """{}""", true)]
    [DataRow("""{"dependentRequired":{"a":["c"]},"additionalProperties":{"type":"integer"}}""", """{"a":1,"c":2}""", true)]
    [DataRow("""{"dependentRequired":{"a":["c"]},"additionalProperties":{"type":"integer"}}""", """{"a":1}""", false)]
    [DataRow("""{"dependentRequired":{"a":["c"]},"additionalProperties":{"type":"integer"}}""", """{"a":"x","c":2}""", false)]
    [DataRow("""{"dependentRequired":{"a":["c"]},"additionalProperties":{"type":"integer"}}""", """{"a":1,"c":"x"}""", false)]
    [DataRow("""{"properties":{"a":true},"dependentRequired":{"a":["c"]},"additionalProperties":false}""", """{"a":1,"c":2}""", false)]
    [DataRow("""{"properties":{"a":true,"c":true},"dependentRequired":{"a":["c"]},"additionalProperties":false}""", """{"a":1,"c":2}""", true)]
    [DataRow("""{"dependentSchemas":{"a":true},"additionalProperties":false}""", """{"a":1}""", false)]
    [DataRow("""{"dependentSchemas":{"a":{"required":["c"]}},"additionalProperties":false}""", """{"a":1,"c":2}""", false)]
    [DataRow("""{"dependentSchemas":{"a":{"required":["c"]}},"additionalProperties":{"type":"integer"}}""", """{"a":1,"c":2}""", true)]
    [DataRow("""{"dependentSchemas":{"a":{"required":["c"]}},"additionalProperties":{"type":"integer"}}""", """{"a":"x","c":2}""", false)]
    [DataRow("""{"dependentSchemas":{"a":{"properties":{"a":true}}},"additionalProperties":false}""", """{"a":1}""", false)]
    [DataRow("""{"$schema":"http://json-schema.org/draft-07/schema#","dependencies":{"a":["c"]},"additionalProperties":false}""", """{"a":1,"c":2}""", false)]
    [DataRow("""{"$schema":"http://json-schema.org/draft-07/schema#","dependencies":{"a":["c"]},"additionalProperties":{"type":"integer"}}""", """{"a":1,"c":"x"}""", false)]
    [DataRow("""{"$schema":"http://json-schema.org/draft-07/schema#","dependencies":{"a":{"required":["c"]}},"additionalProperties":false}""", """{"a":1,"c":2}""", false)]
    [DataRow("""{"$schema":"http://json-schema.org/draft-04/schema#","required":["a"],"additionalProperties":{"type":"integer"}}""", """{"a":1.0}""", false)]
    [DataRow("""{"$schema":"http://json-schema.org/draft-04/schema#","required":["a"],"additionalProperties":false}""", """{"a":1}""", false)]
    public void DependencyNames(string schema, string instance, bool expected)
    {
        AssertEveryMode(schema, instance, expected);
    }

    [TestMethod]
    [DataRow("""{"required":["a"],"patternProperties":{"^a":{"type":"integer"}},"additionalProperties":false}""", """{"a":1}""", true)]
    [DataRow("""{"required":["a"],"patternProperties":{"^a":{"type":"integer"}},"additionalProperties":false}""", """{"a":"x"}""", false)]
    [DataRow("""{"required":["b"],"patternProperties":{"^a":{"type":"integer"}},"additionalProperties":false}""", """{"b":1}""", false)]
    [DataRow("""{"required":["b"],"patternProperties":{"^a":{"type":"integer"}},"additionalProperties":{"type":"string"}}""", """{"b":1}""", false)]
    [DataRow("""{"required":["b"],"patternProperties":{"^a":{"type":"integer"}},"additionalProperties":{"type":"string"}}""", """{"b":"x","a":1}""", true)]
    [DataRow("""{"properties":{"c":true},"required":["b"],"patternProperties":{"^a":{"type":"integer"}},"additionalProperties":false}""", """{"b":1,"c":1}""", false)]
    [DataRow("""{"properties":{"c":true},"required":["a"],"patternProperties":{"^a":{"type":"integer"}},"additionalProperties":false}""", """{"a":1,"c":1}""", true)]
    [DataRow("""{"dependentRequired":{"b":["a"]},"patternProperties":{"^a":true},"additionalProperties":false}""", """{"b":1,"a":1}""", false)]
    [DataRow("""{"dependentRequired":{"a":["ab"]},"patternProperties":{"^a":true},"additionalProperties":false}""", """{"a":1,"ab":1}""", true)]
    public void PatternPropertiesStillCoverATrackedName(string schema, string instance, bool expected)
    {
        AssertEveryMode(schema, instance, expected);
    }

    [TestMethod]
    [DataRow("""{"properties":{"o":{"required":["a"],"additionalProperties":false}}}""", """{"o":{"a":1}}""", false)]
    [DataRow("""{"properties":{"o":{"type":"object","required":["a"],"additionalProperties":{"type":"string"}}},"additionalProperties":false}""", """{"o":{"a":1}}""", false)]
    [DataRow("""{"properties":{"o":{"type":"object","required":["a"],"additionalProperties":{"type":"string"}}},"additionalProperties":false}""", """{"o":{"a":"x"}}""", true)]
    [DataRow("""{"items":{"type":"object","required":["a"],"additionalProperties":false}}""", """[{"a":1}]""", false)]
    [DataRow("""{"type":"object","required":["a"],"additionalProperties":false}""", """{"a":1}""", false)]
    [DataRow("""{"type":"object","required":["a"],"additionalProperties":false,"minProperties":1}""", """{"a":1}""", false)]
    [DataRow("""{"allOf":[{"required":["a"]}],"additionalProperties":false}""", """{"a":1}""", false)]
    [DataRow("""{"required":["a"],"additionalProperties":false,"allOf":[{"properties":{"a":true}}]}""", """{"a":1}""", false)]
    [DataRow("""{"required":["a"],"additionalProperties":false,"propertyNames":{"maxLength":3}}""", """{"a":1}""", false)]
    [DataRow("""{"allOf":[{"required":["a"],"additionalProperties":false}]}""", """{"a":1}""", false)]
    [DataRow("""{"allOf":[{"properties":{"b":true}},{"required":["a"],"additionalProperties":{"type":"string"}}]}""", """{"a":1}""", false)]
    [DataRow("""{"allOf":[{"properties":{"a":true}},{"required":["a"],"additionalProperties":{"type":"string"}}]}""", """{"a":1}""", false)]
    [DataRow("""{"allOf":[{"properties":{"b":true}},{"required":["a"],"additionalProperties":{"type":"string"}}]}""", """{"a":"x"}""", true)]
    [DataRow("""{"properties":{"k":{"const":1}},"required":["a"],"additionalProperties":false,"if":{"properties":{"k":{"const":1}}},"then":{"required":["z"]}}""", """{"k":2,"a":1}""", false)]
    [DataRow("""{"properties":{"k":{"const":1}},"required":["a"],"additionalProperties":{"type":"string"},"if":{"properties":{"k":{"const":1}}},"then":{"required":["z"]}}""", """{"k":1,"a":"x","z":"y"}""", true)]
    [DataRow("""{"properties":{"k":{"const":1}},"required":["a"],"additionalProperties":{"type":"string"},"if":{"properties":{"k":{"const":1}}},"then":{"required":["z"]}}""", """{"k":1,"a":"x","z":2}""", false)]
    [DataRow("""{"properties":{"k":{"enum":["x","y"]}},"required":["k","a"],"additionalProperties":false,"oneOf":[{"properties":{"k":{"const":"x"}}},{"properties":{"k":{"const":"y"}}}]}""", """{"k":"x","a":1}""", false)]
    [DataRow("""{"anyOf":[{"required":["a"],"additionalProperties":false},{"type":"string"}]}""", """{"a":1}""", false)]
    [DataRow("""{"oneOf":[{"required":["a"],"additionalProperties":{"type":"string"}},{"required":["b"]}]}""", """{"a":1}""", false)]
    [DataRow("""{"if":{"required":["a"],"additionalProperties":false},"then":false}""", """{"a":1}""", true)]
    [DataRow("""{"not":{"required":["a"],"additionalProperties":false}}""", """{"a":1}""", true)]
    [DataRow("""{"$ref":"#/$defs/o","$defs":{"o":{"required":["a"],"additionalProperties":false}}}""", """{"a":1}""", false)]
    [DataRow("""{"required":["a"],"unevaluatedProperties":false}""", """{"a":1}""", false)]
    [DataRow("""{"required":["a"],"unevaluatedProperties":{"type":"string"}}""", """{"a":"x"}""", true)]
    [DataRow("""{"required":["a\"b"],"additionalProperties":false}""", """{"a\"b":1}""", false)]
    [DataRow("""{"required":["a"],"additionalProperties":false}""", """{"\u0061":1}""", false)]
    [DataRow("""{"required":["a"],"additionalProperties":{"type":"string"}}""", """{"\u0061":1}""", false)]
    public void InEveryPlaceAnObjectSchemaCanStand(string schema, string instance, bool expected)
    {
        AssertEveryMode(schema, instance, expected);
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void MoreNamesThanOneWordOfSeenBits(bool declareOne, bool additionalIsSchema)
    {
        // More than 64 tracked names: the seen bits no longer fit one word, which takes a different loop.
        var required = new StringBuilder();
        var instance = new StringBuilder("{");
        for (int i = 0; i < 70; i++)
        {
            required.Append(i == 0 ? string.Empty : ",").Append("\"p").Append(i).Append('"');
            instance.Append(i == 0 ? string.Empty : ",").Append("\"p").Append(i).Append("\":").Append(i);
        }

        instance.Append('}');
        string properties = declareOne ? """ "properties":{"p0":true}, """ : string.Empty;
        string additional = additionalIsSchema ? """{"type":"string"}""" : "false";
        string schema = "{" + properties + "\"required\":[" + required + "],\"additionalProperties\":" + additional + "}";
        AssertEveryMode(schema, instance.ToString(), false);
        if (additionalIsSchema)
        {
            AssertEveryMode(schema, instance.ToString().Replace(":", ":\"v").Replace(",", "\",").Replace("}", "\"}"), true);
        }
    }

    private static void AssertEveryMode(string schema, string instance, bool expected)
    {
        foreach (JsonSchemaCodeGeneration generation in new[] { JsonSchemaCodeGeneration.Disabled, JsonSchemaCodeGeneration.Eager })
        {
            var options = new JsonSchemaEvaluatorOptions { CodeGeneration = generation };
            using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile(schema, options);
            Assert.AreEqual(expected, evaluator.Evaluate(instance), $"{generation}, no collector: {schema} {instance}");

            foreach (JsonSchemaResultsLevel level in new[] { JsonSchemaResultsLevel.Basic, JsonSchemaResultsLevel.Detailed, JsonSchemaResultsLevel.Verbose })
            {
                using JsonSchemaResultsCollector collector = JsonSchemaResultsCollector.Create(level);
                Assert.AreEqual(expected, evaluator.Evaluate(instance, collector), $"{generation}, {level}: {schema} {instance}");
            }
        }
    }
}
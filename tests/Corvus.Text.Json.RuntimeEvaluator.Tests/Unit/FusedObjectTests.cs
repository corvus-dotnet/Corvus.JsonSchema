// <copyright file="FusedObjectTests.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

using System.Linq;
using Corvus.Text.Json;
using Corvus.Text.Json.RuntimeEvaluator;
using Corvus.Text.Json.RuntimeEvaluator.Compilation;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Corvus.Text.Json.RuntimeEvaluator.Tests.Unit;

/// <summary>
/// The fused object plan (flag mode) must agree with the general path (which collecting mode always takes) on
/// schemas whose object semantics are spread over allOf, $ref and if/then/else, with per-branch additional and
/// pattern properties, required lists, and unevaluatedProperties.
/// </summary>
[TestClass]
public class FusedObjectTests
{
    private const string AllOfWithUnevaluated = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "allOf": [
            {"properties": {"id": {"type": "integer"}, "name": {"type": "string"}}},
            {"properties": {"email": {"type": "string"}, "tags": {"type": "array"}}},
            {"if": {"required": ["active"]}, "then": {"properties": {"active": {"type": "boolean"}, "score": {"type": "number"}}}}
          ],
          "properties": {"address": {"type": "object"}},
          "unevaluatedProperties": false
        }
        """;

    private const string PerBranchAdditional = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "allOf": [
            {"properties": {"a": {"type": "integer"}}, "additionalProperties": {"type": "string"}},
            {"properties": {"b": {"type": "string"}}, "patternProperties": {"^x-": {"type": "number"}}, "additionalProperties": false, "required": ["b"]},
            {"minProperties": 1, "maxProperties": 4}
          ],
          "unevaluatedProperties": {"type": "string"}
        }
        """;

    private const string RefChainWithElse = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "$ref": "#/$defs/base",
          "if": {"required": ["kind"]},
          "then": {"properties": {"kind": {"enum": ["a", "b"]}, "payload": {"type": "object"}}, "required": ["payload"]},
          "else": {"properties": {"legacy": {"type": "string"}}, "required": ["legacy"]},
          "unevaluatedProperties": {"type": "boolean"},
          "$defs": {
            "base": {"$ref": "#/$defs/core", "properties": {"version": {"type": "integer", "minimum": 1}}},
            "core": {"properties": {"id": {"type": "string"}}, "required": ["id"]}
          }
        }
        """;

    private const string ValueConditions = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "allOf": [
            {"properties": {"in": {"enum": ["query", "path", "header"]}, "name": {"type": "string"}}, "required": ["in", "name"]},
            {"if": {"properties": {"in": {"const": "path"}}, "required": ["in"]}, "then": {"properties": {"required": {"const": true}}, "required": ["required"]}},
            {"if": {"properties": {"in": {"const": "query"}}}, "then": {"properties": {"allowEmptyValue": {"type": "boolean"}}}, "else": {"properties": {"style": {"type": "string"}}}},
            {"if": {"properties": {"version": {"enum": [1, 2]}}, "required": ["version"]}, "then": {"properties": {"legacy": {"type": "boolean"}}}}
          ],
          "unevaluatedProperties": false
        }
        """;

    private const string OpenApiLikeParameter = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "type": "object",
          "properties": {
            "name": {"type": "string"},
            "in": {"enum": ["query", "header", "path", "cookie"]},
            "required": {"type": "boolean"},
            "schema": {"type": "object"},
            "content": {"type": "object"}
          },
          "required": ["in", "name"],
          "oneOf": [{"required": ["schema"]}, {"required": ["content"]}],
          "if": {"properties": {"in": {"const": "query"}}, "required": ["in"]},
          "then": {"properties": {"allowEmptyValue": {"type": "boolean"}}},
          "dependentSchemas": {
            "schema": {
              "properties": {"style": {"type": "string"}, "explode": {"type": "boolean"}},
              "allOf": [
                {"if": {"properties": {"in": {"const": "path"}}, "required": ["in"]}, "then": {"properties": {"required": {"const": true}}, "required": ["required"]}},
                {"if": {"properties": {"style": {"const": "form"}}, "required": ["style"]}, "then": {"properties": {"explode": {"default": true}}}, "else": {"properties": {"explode": {"default": false}}}},
                {"if": {"properties": {"in": {"const": "header"}, "scheme": {"type": "string", "pattern": "^[Bb]earer$"}}, "required": ["in", "scheme"]}, "then": {"properties": {"bearerFormat": {"type": "string"}}}}
              ]
            }
          },
          "dependentRequired": {"content": ["name"]},
          "unevaluatedProperties": false
        }
        """;

    private const string NestedConditionsAndAlternatives = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "type": "object",
          "properties": {"kind": {"type": "string"}, "mode": {"type": "string"}, "flag": {"type": "boolean"}, "a": true, "b": true, "c": true},
          "anyOf": [{"required": ["a"]}, {"required": ["b", "c"]}],
          "if": {"properties": {"flag": {"const": true}}, "required": ["flag"]},
          "then": {
            "if": {"properties": {"kind": {"const": "x"}}, "required": ["kind"]},
            "then": {"properties": {"x": {"type": "integer"}}, "required": ["x"]},
            "else": {"properties": {"y": {"type": "integer"}}}
          },
          "else": {
            "if": {"properties": {"mode": {"pattern": "^[a-z]+$"}}},
            "then": {"properties": {"m": {"type": "string"}}},
            "else": {"properties": {"n": {"type": "string"}}}
          },
          "unevaluatedProperties": false
        }
        """;

    private const string NotRequired = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "type": "object",
          "properties": {"summary": {"type": "string"}, "value": true, "externalValue": {"type": "string"}},
          "not": {"required": ["value", "externalValue"]},
          "$ref": "#/$defs/extensions",
          "dependentSchemas": {"summary": {"not": {"required": ["id", "name"]}}},
          "unevaluatedProperties": false,
          "$defs": {"extensions": {"patternProperties": {"^x-": true}}}
        }
        """;

    private const string AbsentPattern = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "type": "object",
          "properties": {"default": {"type": "integer"}, "id": true},
          "patternProperties": {"^[1-5](?:[0-9]{2}|XX)$": {"type": "integer"}},
          "$ref": "#/$defs/extensions",
          "unevaluatedProperties": false,
          "if": {"patternProperties": {"^[1-5](?:[0-9]{2}|XX)$": false}},
          "then": {"required": ["default"]},
          "else": {"if": {"properties": {"id": {"const": 1}}, "patternProperties": {"^x-": false}}, "then": {"required": ["name"]}},
          "$defs": {"extensions": {"patternProperties": {"^x-": true}, "properties": {"name": true, "x-known": true}}}
        }
        """;

    private const string Flat = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "allOf": [
            {"$ref": "#/$defs/base"},
            {"properties": {"name": {"type": "string"}, "tags": {"type": "array"}}, "required": ["name"], "maxProperties": 4}
          ],
          "properties": {"id": {"type": "integer"}, "active": true},
          "minProperties": 1,
          "$defs": {"base": {"properties": {"id": {"type": "integer"}, "address": {"type": "object", "properties": {"city": {"type": "string"}}}}, "required": ["id"]}}
        }
        """;

    private static readonly string[] Instances =
    [
        """{"summary": "s", "value": 1}""",
        """{"value": 1, "externalValue": "u"}""",
        """{"externalValue": 2}""",
        """{"x-y": 1, "summary": "s", "id": 1, "name": "n"}""",
        """{"summary": "s", "id": 1}""",
        """{"default": 1}""",
        """{"200": 1}""",
        """{"2XX": 1, "x-a": 1}""",
        """{"600": 1}""",
        """{"default": "a", "404": 1}""",
        """{"200": 1, "id": 1}""",
        """{"200": 1, "id": 1, "name": "n"}""",
        """{"200": 1, "id": 1, "x-known": 1}""",
        """{"200": 1, "id": 1, "x-other": 1}""",
        """{"20\u0030": 1, "id": 2}""",
        """{"id": 1, "name": "n", "address": {"city": "c"}}""",
        """{"id": 1, "name": "n", "address": {"city": 1}}""",
        """{"id": 1, "name": "n", "tags": [], "active": 1, "other": 2}""",
        """{"name": "n"}""",
        """{"id": "1", "name": "n"}""",
        """{"i\u0064": 1, "name": "n"}""",
        """{"id": 1, "name": "n", "email": "e", "tags": [], "address": {}}""",
        """{"id": 1, "active": true, "score": 2}""",
        """{"id": 1, "score": 2}""",
        """{"id": 1, "active": "no"}""",
        """{"id": "x"}""",
        """{"other": 1}""",
        """{}""",
        """{"a": 1, "b": "s"}""",
        """{"a": 1, "b": "s", "x-1": 2}""",
        """{"a": 1, "b": "s", "x-1": "no"}""",
        """{"a": 1, "b": "s", "c": "str"}""",
        """{"a": "no", "b": "s"}""",
        """{"a": 1}""",
        """{"a": 1, "b": "s", "x-1": 1, "x-2": 2, "x-3": 3}""",
        """{"id": "i", "version": 2, "kind": "a", "payload": {}}""",
        """{"id": "i", "version": 2, "kind": "c", "payload": {}}""",
        """{"id": "i", "version": 2, "kind": "a"}""",
        """{"id": "i", "legacy": "old"}""",
        """{"id": "i"}""",
        """{"id": "i", "legacy": "old", "flag": true}""",
        """{"id": "i", "legacy": "old", "flag": "no"}""",
        """{"version": 0, "legacy": "old"}""",
        """[1, 2]""",
        "\"string\"",
        """{"in": "query", "name": "q", "allowEmptyValue": true}""",
        """{"in": "query", "name": "q", "style": "form"}""",
        """{"in": "path", "name": "id", "required": true}""",
        """{"in": "path", "name": "id"}""",
        """{"in": "path", "name": "id", "required": false}""",
        """{"in": "header", "name": "h", "style": "simple"}""",
        """{"in": "header", "name": "h", "allowEmptyValue": true}""",
        """{"in": "cookie", "name": "c"}""",
        """{"in": "query", "name": "q", "version": 2, "legacy": true}""",
        """{"in": "query", "name": "q", "version": 2.0, "legacy": true}""",
        """{"in": "query", "name": "q", "version": 3, "legacy": true}""",
        """{"in": "query", "name": "q", "version": "2", "legacy": true}""",
        """{"in": 5, "name": "q"}""",
        """{"in": "query", "name": "q", "schema": {}}""",
        """{"in": "query", "name": "q", "content": {}}""",
        """{"in": "query", "name": "q", "schema": {}, "content": {}}""",
        """{"in": "query", "name": "q"}""",
        """{"in": "query", "name": "q", "schema": {}, "style": "form", "explode": true}""",
        """{"in": "query", "name": "q", "schema": {}, "style": "form", "explode": "yes"}""",
        """{"in": "query", "name": "q", "content": {}, "style": "form"}""",
        """{"in": "path", "name": "id", "schema": {}, "required": true}""",
        """{"in": "path", "name": "id", "schema": {}}""",
        """{"in": "path", "name": "id", "content": {}}""",
        """{"in": "header", "name": "h", "schema": {}, "scheme": "Bearer", "bearerFormat": "JWT"}""",
        """{"in": "header", "name": "h", "schema": {}, "scheme": "Basic", "bearerFormat": "JWT"}""",
        """{"in": "header", "name": "h", "schema": {}, "scheme": 7, "bearerFormat": "JWT"}""",
        """{"in": "query", "name": "q", "schema": {}, "allowEmptyValue": true}""",
        """{"in": "header", "name": "h", "schema": {}, "allowEmptyValue": true}""",
        """{"a": 1, "flag": true, "kind": "x", "x": 1}""",
        """{"a": 1, "flag": true, "kind": "x"}""",
        """{"a": 1, "flag": true, "kind": "x", "x": "no"}""",
        """{"a": 1, "flag": true, "kind": "z", "y": 2}""",
        """{"a": 1, "flag": true, "kind": "z", "x": 2}""",
        """{"a": 1, "flag": true, "y": 2}""",
        """{"a": 1, "flag": false, "mode": "abc", "m": "s"}""",
        """{"a": 1, "flag": false, "mode": "abc", "n": "s"}""",
        """{"a": 1, "flag": false, "mode": "ABC", "n": "s"}""",
        """{"a": 1, "flag": false, "mode": "ABC", "m": "s"}""",
        """{"a": 1, "flag": false, "mode": 5, "m": "s"}""",
        """{"a": 1, "flag": false, "m": "s"}""",
        """{"a": 1, "mode": "abc", "m": "s"}""",
        """{"a": 1, "flag": "true", "kind": "x", "x": 1}""",
        """{"b": 1, "c": 2, "flag": false, "n": "s"}""",
        """{"b": 1, "flag": false, "n": "s"}""",
        """{"flag": false, "n": "s"}""",
        """{"a": 1, "b": 1, "c": 1, "flag": true, "kind": "x", "x": 1}""",
    ];

    [TestMethod]
    [DataRow(AllOfWithUnevaluated, DisplayName = "allOf with unevaluatedProperties")]
    [DataRow(PerBranchAdditional, DisplayName = "per-branch additional and pattern properties")]
    [DataRow(ValueConditions, DisplayName = "conditions on property values")]
    [DataRow(OpenApiLikeParameter, DisplayName = "dependent schemas, required-only oneOf, nested and pattern conditions")]
    [DataRow(NestedConditionsAndAlternatives, DisplayName = "if nested in then and else, boolean and untyped pattern tests, required-only anyOf")]
    [DataRow(RefChainWithElse, DisplayName = "$ref chain with if/then/else")]
    [DataRow(NotRequired, DisplayName = "not with a required list, also under a dependency")]
    [DataRow(AbsentPattern, DisplayName = "if with patternProperties of false, nested under else with a value test")]
    [DataRow(Flat, DisplayName = "flat: allOf and $ref of plain objects")]
    public void FusedPlanAgreesWithTheGeneralPath(string schema)
    {
        using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile(schema);
        Assert.AreEqual(NodePlan.FusedObject, evaluator.Program.Nodes[evaluator.RootNode].Plan, "The root is expected to fuse.");

        using JsonSchemaEvaluator loaded = JsonSchemaEvaluator.FromProgramImage(evaluator.ToProgramImage());
        Assert.AreEqual(NodePlan.FusedObject, loaded.Program.Nodes[loaded.RootNode].Plan, "The plan is rebuilt on load.");

        foreach (string instance in Instances)
        {
            using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(instance);
            using JsonSchemaResultsCollector collector = JsonSchemaResultsCollector.Create(JsonSchemaResultsLevel.Basic);
            bool general = evaluator.Evaluate(doc.RootElement, collector);
            Assert.AreEqual(general, evaluator.Evaluate(doc.RootElement), $"flag mode differs for {instance}");
            Assert.AreEqual(general, loaded.Evaluate(doc.RootElement), $"image differs for {instance}");
        }
    }

    [TestMethod]
    public void PlainCompositionsTakeTheFlatLoop()
    {
        using JsonSchemaEvaluator flat = JsonSchemaEvaluator.Compile(Flat);
        FusedObject fused = flat.Program.Nodes[flat.RootNode].Fused!;
        Assert.IsNotNull(fused.FlatEntries, "Every name resolves to one schema and nothing is conditional.");
        using JsonSchemaEvaluator loaded = JsonSchemaEvaluator.FromProgramImage(flat.ToProgramImage());
        Assert.IsNotNull(loaded.Program.Nodes[loaded.RootNode].Fused!.FlatEntries, "The flat entries are rebuilt on load.");

        // Two different schemas for one name, a condition, or unevaluatedProperties keep the fused pass.
        foreach (string schema in new[]
        {
            """{"allOf": [{"properties": {"a": {"type": "integer"}}}], "properties": {"a": {"minimum": 1}, "b": true}}""",
            """{"allOf": [{"properties": {"a": {"type": "integer"}}}], "properties": {"b": true}, "if": {"required": ["a"]}, "then": {"required": ["b"]}}""",
            """{"allOf": [{"properties": {"a": {"type": "integer"}}}], "properties": {"b": true}, "unevaluatedProperties": false}""",
            """{"allOf": [{"properties": {"a": {"type": "integer"}}, "additionalProperties": false}], "properties": {"b": true}}""",
        })
        {
            using JsonSchemaEvaluator e = JsonSchemaEvaluator.Compile(schema);
            Assert.AreEqual(NodePlan.FusedObject, e.Program.Nodes[e.RootNode].Plan, schema);
            Assert.IsNull(e.Program.Nodes[e.RootNode].Fused!.FlatEntries, schema);
        }
    }

    [TestMethod]
    public void ContributorsInTheNodesOwnResourceFuseBelowADynamicReference()
    {
        // The items' $dynamicRef resolves through the scope to "strict", whose allOf contributor is in its own resource.
        const string schema = """
            {
              "$schema": "https://json-schema.org/draft/2020-12/schema",
              "$id": "https://example.com/root",
              "$ref": "strict",
              "$defs": {
                "strict": {
                  "$id": "https://example.com/strict",
                  "$dynamicAnchor": "node",
                  "type": "object",
                  "properties": {"data": true, "y": true, "children": {"type": "array", "items": {"$ref": "tree#/$defs/kids"}}},
                  "allOf": [{"$ref": "#/$defs/extra"}],
                  "unevaluatedProperties": false,
                  "$defs": {"extra": {"properties": {"x": {"type": "integer"}}}}
                },
                "tree": {
                  "$id": "https://example.com/tree",
                  "$dynamicAnchor": "node",
                  "type": "object",
                  "$defs": {"kids": {"$dynamicRef": "#node"}}
                }
              }
            }
            """;
        using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile(schema);
        Assert.IsTrue(evaluator.UsesDynamicScope);
        Assert.IsTrue(evaluator.Program.Nodes.Any(n => n.Plan == NodePlan.FusedObject), "strict fuses: its contributor is in its own resource.");
        using JsonSchemaEvaluator loaded = JsonSchemaEvaluator.FromProgramImage(evaluator.ToProgramImage());
        foreach ((string instance, bool expected) in new[]
        {
            ("""{}""", true),
            ("""{"data": 1, "x": 2}""", true),
            ("""{"x": "a"}""", false),
            ("""{"y": 1, "children": [{"y": 1}]}""", true),
            ("""{"children": [{"z": 1}]}""", false),
            ("""{"children": [{"x": 1, "children": [{"y": 2, "data": 3}]}]}""", true),
            ("""{"children": [{"children": [{"x": "no"}]}]}""", false),
            ("""{"z": 1}""", false),
        })
        {
            using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(instance);
            using JsonSchemaResultsCollector collector = JsonSchemaResultsCollector.Create(JsonSchemaResultsLevel.Basic);
            Assert.AreEqual(expected, evaluator.Evaluate(doc.RootElement, collector), "general " + instance);
            Assert.AreEqual(expected, evaluator.Evaluate(doc.RootElement), "fused " + instance);
            Assert.AreEqual(expected, loaded.Evaluate(doc.RootElement), "image " + instance);
        }
    }

    [TestMethod]
    public void SeveralKeyedConditionsOnOnePropertyShareOneLookup()
    {
        // Three conditions key the same property: two by string constants, one by integers. One lookup of the value
        // must decide all of them, including a non-canonical number that equals a keyed integer.
        const string schema = """
            {
              "$schema": "https://json-schema.org/draft/2020-12/schema",
              "properties": {"kind": true, "a": {"type": "integer"}, "b": {"type": "string"}, "c": {"type": "boolean"}},
              "allOf": [
                {"if": {"properties": {"kind": {"const": "alpha"}}, "required": ["kind"]}, "then": {"required": ["a"]}},
                {"if": {"properties": {"kind": {"enum": ["alpha", "beta"]}}, "required": ["kind"]}, "then": {"required": ["b"]}},
                {"if": {"properties": {"kind": {"enum": [1, 2]}}, "required": ["kind"]}, "then": {"required": ["c"]}}
              ],
              "unevaluatedProperties": false
            }
            """;
        using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile(schema);
        Assert.AreEqual(NodePlan.FusedObject, evaluator.Program.Nodes[evaluator.RootNode].Plan);
        FusedEntry kind = evaluator.Program.Nodes[evaluator.RootNode].Fused!.EntryList.First(e => e.Name.AsSpan().SequenceEqual("kind"u8));
        Assert.AreEqual(3, kind.KeyedTests.Length);
        Assert.IsNotNull(kind.MergedAllowed, "The keyed tests merge into one map.");

        using JsonSchemaEvaluator loaded = JsonSchemaEvaluator.FromProgramImage(evaluator.ToProgramImage());
        foreach ((string instance, bool expected) in new[]
        {
            ("""{"kind": "alpha", "a": 1, "b": "x"}""", true),
            ("""{"kind": "alpha", "a": 1}""", false),
            ("""{"kind": "alpha", "b": "x"}""", false),
            ("""{"kind": "beta", "b": "x"}""", true),
            ("""{"kind": "beta"}""", false),
            ("""{"kind": 2, "c": true}""", true),
            ("""{"kind": 2}""", false),
            ("""{"kind": 2.0, "c": true}""", true),
            ("""{"kind": 2.0}""", false),
            ("""{"kind": "gamma"}""", true),
            ("""{"kind": null}""", true),
            ("""{"kind": "\u0061lpha", "a": 1, "b": "x"}""", true),
        })
        {
            using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(instance);
            using JsonSchemaResultsCollector collector = JsonSchemaResultsCollector.Create(JsonSchemaResultsLevel.Basic);
            bool general = evaluator.Evaluate(doc.RootElement, collector);
            Assert.AreEqual(expected, general, "general " + instance);
            Assert.AreEqual(expected, evaluator.Evaluate(doc.RootElement), "fused " + instance);
            Assert.AreEqual(expected, loaded.Evaluate(doc.RootElement), "image " + instance);
        }
    }

    [TestMethod]
    public void NegativeZeroIsTheKeyedIntegerZero()
    {
        // -0 is the number 0, and it is not written as the key is, so it is tested by value as 0.0 is.
        const string schema = """
            {
              "$schema": "https://json-schema.org/draft/2020-12/schema",
              "properties": {"kind": true, "a": {"type": "integer"}, "b": {"type": "string"}, "c": {"type": "boolean"}},
              "allOf": [
                {"if": {"properties": {"kind": {"const": "alpha"}}, "required": ["kind"]}, "then": {"required": ["a"]}},
                {"if": {"properties": {"kind": {"enum": ["alpha", "beta"]}}, "required": ["kind"]}, "then": {"required": ["b"]}},
                {"if": {"properties": {"kind": {"enum": [0, 2]}}, "required": ["kind"]}, "then": {"required": ["c"]}}
              ],
              "unevaluatedProperties": false
            }
            """;
        using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile(schema);
        Assert.AreEqual(NodePlan.FusedObject, evaluator.Program.Nodes[evaluator.RootNode].Plan);
        FusedEntry kind = evaluator.Program.Nodes[evaluator.RootNode].Fused!.EntryList.First(e => e.Name.AsSpan().SequenceEqual("kind"u8));
        Assert.AreEqual(3, kind.KeyedTests.Length);

        using JsonSchemaEvaluator loaded = JsonSchemaEvaluator.FromProgramImage(evaluator.ToProgramImage());
        foreach ((string instance, bool expected) in new[]
        {
            ("""{"kind": 0, "c": true}""", true),
            ("""{"kind": 0}""", false),
            ("""{"kind": -0, "c": true}""", true),
            ("""{"kind": -0}""", false),
            ("""{"kind": -0.0}""", false),
            ("""{"kind": -2}""", true),
        })
        {
            using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(instance);
            using JsonSchemaResultsCollector collector = JsonSchemaResultsCollector.Create(JsonSchemaResultsLevel.Basic);
            bool general = evaluator.Evaluate(doc.RootElement, collector);
            Assert.AreEqual(expected, general, "general " + instance);
            Assert.AreEqual(expected, evaluator.Evaluate(doc.RootElement), "fused " + instance);
            Assert.AreEqual(expected, loaded.Evaluate(doc.RootElement), "image " + instance);
        }
    }

    [TestMethod]
    public void AlternativesWithPropertiesFuseWhenCoverageIsNotTracked()
    {
        // jsconfig's root: allOf of property branches plus an anyOf whose branches carry properties, no required.
        const string schema = """
            {
              "type": "object",
              "allOf": [
                {"properties": {"compilerOptions": {"type": "object"}}},
                {"properties": {"extends": {"type": "string"}}},
                {"anyOf": [
                  {"properties": {"files": {"type": "array"}}},
                  {"properties": {"exclude": {"type": "array"}}},
                  {"properties": {"include": {"type": "array"}}, "required": ["include"]}
                ]}
              ]
            }
            """;
        using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile(schema);
        Assert.AreEqual(NodePlan.FusedObject, evaluator.Program.Nodes[evaluator.RootNode].Plan, "The anyOf branches become an alternative group.");
        Assert.AreEqual(1, evaluator.Program.Nodes[evaluator.RootNode].Fused!.AltGroups.Length);
        using JsonSchemaEvaluator loaded = JsonSchemaEvaluator.FromProgramImage(evaluator.ToProgramImage());

        const string oneOfSchema = """
            {
              "type": "object",
              "oneOf": [
                {"properties": {"files": {"type": "array"}}, "required": ["files"]},
                {"properties": {"exclude": {"type": "array"}}, "required": ["exclude"], "additionalProperties": {"type": "string"}}
              ]
            }
            """;
        using JsonSchemaEvaluator oneOf = JsonSchemaEvaluator.Compile(oneOfSchema);
        Assert.AreEqual(NodePlan.FusedObject, oneOf.Program.Nodes[oneOf.RootNode].Plan);
        using JsonSchemaEvaluator oneOfLoaded = JsonSchemaEvaluator.FromProgramImage(oneOf.ToProgramImage());

        foreach ((JsonSchemaEvaluator e, JsonSchemaEvaluator l, string instance, bool expected) in new[]
        {
            (evaluator, loaded, """{"compilerOptions": {}, "files": []}""", true),
            (evaluator, loaded, """{"files": 1}""", true),
            (evaluator, loaded, """{"files": 1, "exclude": 1}""", false),
            (evaluator, loaded, """{"files": 1, "exclude": 1, "include": []}""", true),
            (evaluator, loaded, """{"files": 1, "exclude": 1, "include": 1}""", false),
            (evaluator, loaded, """{"compilerOptions": 1, "files": []}""", false),
            (evaluator, loaded, """{}""", true),
            (evaluator, loaded, """{"extends": 1}""", false),
            (oneOf, oneOfLoaded, """{"files": []}""", true),
            (oneOf, oneOfLoaded, """{"exclude": [], "x": "s"}""", true),
            (oneOf, oneOfLoaded, """{"files": [], "exclude": []}""", true),
            (oneOf, oneOfLoaded, """{"files": [], "exclude": [], "x": 1}""", true),
            (oneOf, oneOfLoaded, """{"exclude": [], "x": 1}""", false),
            (oneOf, oneOfLoaded, """{}""", false),
        })
        {
            using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(instance);
            using JsonSchemaResultsCollector collector = JsonSchemaResultsCollector.Create(JsonSchemaResultsLevel.Basic);
            bool general = e.Evaluate(doc.RootElement, collector);
            Assert.AreEqual(expected, general, "general " + instance);
            Assert.AreEqual(expected, e.Evaluate(doc.RootElement), "fused " + instance);
            Assert.AreEqual(expected, l.Evaluate(doc.RootElement), "image " + instance);
        }

        // With unevaluatedProperties the group is refused, since a failed branch must not count as coverage.
        using JsonSchemaEvaluator tracked = JsonSchemaEvaluator.Compile("""{"anyOf": [{"properties": {"a": {"type": "integer"}}}, {"properties": {"b": {"type": "integer"}}}], "unevaluatedProperties": false}""");
        Assert.AreNotEqual(NodePlan.FusedObject, tracked.Program.Nodes[tracked.RootNode].Plan);
        Assert.IsFalse(tracked.Evaluate("""{"a": "x", "b": 1}"""), "a is unevaluated once its branch fails.");
    }

    [TestMethod]
    public void NullKeysAConditionOnAValue()
    {
        // ui5's shape: a condition on a property whose enum or const includes null.
        const string schema = """
            {
              "type": "object",
              "properties": {"kind": {"enum": ["project", "extension", null]}},
              "if": {"properties": {"kind": {"enum": ["project", null]}}},
              "then": {"required": ["type"], "if": {"properties": {"type": {"const": null}}}, "then": {"required": ["name"]}},
              "else": {"required": ["extends"]}
            }
            """;
        using JsonSchemaEvaluator e = JsonSchemaEvaluator.Compile(schema);
        using JsonSchemaEvaluator l = JsonSchemaEvaluator.FromProgramImage(e.ToProgramImage());
        Assert.AreEqual(NodePlan.FusedObject, e.Program.Nodes[e.RootNode].Plan, "null is a keyable value in a fused condition.");
        Assert.AreEqual(NodePlan.FusedObject, l.Program.Nodes[l.RootNode].Plan);

        foreach ((string instance, bool expected) in new[]
        {
            ("""{"kind": null, "type": "application"}""", true),
            ("""{"kind": null}""", false),
            ("""{"kind": null, "type": null}""", false),
            ("""{"kind": null, "type": null, "name": "n"}""", true),
            ("""{"kind": "project", "type": "library"}""", true),
            ("""{"kind": "extension"}""", false),
            ("""{"kind": "extension", "extends": "x"}""", true),
            ("""{"kind": "other", "extends": "x"}""", false),
            ("""{"type": "application"}""", true),
            ("""{}""", false),
        })
        {
            using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(instance);
            using JsonSchemaResultsCollector collector = JsonSchemaResultsCollector.Create(JsonSchemaResultsLevel.Basic);
            Assert.AreEqual(expected, e.Evaluate(doc.RootElement, collector), "general " + instance);
            Assert.AreEqual(expected, e.Evaluate(doc.RootElement), "fused " + instance);
            Assert.AreEqual(expected, l.Evaluate(doc.RootElement), "image " + instance);
        }
    }

    [TestMethod]
    public void ShapesThatCannotFuseKeepTheGeneralPlan()
    {
        // anyOf is not an in-place applicator the plan fuses.
        using JsonSchemaEvaluator anyOf = JsonSchemaEvaluator.Compile("""{"anyOf": [{"properties": {"a": {"type": "integer"}}}, {"required": ["b"]}], "unevaluatedProperties": false}""");
        Assert.AreNotEqual(NodePlan.FusedObject, anyOf.Program.Nodes[anyOf.RootNode].Plan);

        // A condition on a property value fuses even without unevaluatedProperties: one pass decides it.
        using JsonSchemaEvaluator ifValue = JsonSchemaEvaluator.Compile("""{"if": {"properties": {"kind": {"const": "a"}}}, "then": {"required": ["x"]}}""");
        Assert.AreEqual(NodePlan.FusedObject, ifValue.Program.Nodes[ifValue.RootNode].Plan);
        Assert.IsFalse(ifValue.Evaluate("""{"kind": "a"}"""));
        Assert.IsTrue(ifValue.Evaluate("""{"kind": "a", "x": 1}"""));
        Assert.IsTrue(ifValue.Evaluate("""{"kind": "b"}"""));

        // A node whose object keywords are all its own is not fused: the branch adds no object keywords.
        using JsonSchemaEvaluator plain = JsonSchemaEvaluator.Compile("""{"properties": {"a": {"type": "integer"}}, "required": ["a"], "allOf": [{"type": "object"}]}""");
        Assert.AreNotEqual(NodePlan.FusedObject, plain.Program.Nodes[plain.RootNode].Plan);
        Assert.IsTrue(plain.Evaluate("""{"a": 1}"""));
        Assert.IsFalse(plain.Evaluate("""{"a": "x"}"""));

        // A live dynamic scope reachable from the node disables fusion for that node.
        using JsonSchemaEvaluator dynamic = JsonSchemaEvaluator.Compile("""
            {
              "$schema": "https://json-schema.org/draft/2020-12/schema",
              "$id": "https://example.com/outer",
              "$ref": "a",
              "allOf": [{"properties": {"p": {"type": "string"}}}],
              "$defs": {
                "a": {"$id": "a", "$dynamicAnchor": "items", "$ref": "b"},
                "b": {"$id": "b", "$dynamicAnchor": "items", "type": "array", "items": {"$dynamicRef": "#items"}}
              }
            }
            """);
        Assert.IsTrue(dynamic.UsesDynamicScope);
        Assert.AreNotEqual(NodePlan.FusedObject, dynamic.Program.Nodes[dynamic.RootNode].Plan);

        // A property test the pass cannot decide (a number bound) is not a fusable condition.
        using JsonSchemaEvaluator bound = JsonSchemaEvaluator.Compile("""{"if": {"properties": {"n": {"minimum": 1}}}, "then": {"required": ["x"]}, "unevaluatedProperties": false}""");
        Assert.AreNotEqual(NodePlan.FusedObject, bound.Program.Nodes[bound.RootNode].Plan);

        // A pattern test with another string keyword alongside is left to the general path.
        using JsonSchemaEvaluator lengthy = JsonSchemaEvaluator.Compile("""{"if": {"properties": {"s": {"pattern": "^a", "minLength": 3}}}, "then": {"required": ["x"]}, "unevaluatedProperties": false}""");
        Assert.AreNotEqual(NodePlan.FusedObject, lengthy.Program.Nodes[lengthy.RootNode].Plan);

        // An alternative whose branch constrains a property is not a required-only alternative.
        using JsonSchemaEvaluator branchy = JsonSchemaEvaluator.Compile("""{"oneOf": [{"required": ["a"]}, {"properties": {"b": {"type": "integer"}}, "required": ["b"]}], "unevaluatedProperties": false}""");
        Assert.AreNotEqual(NodePlan.FusedObject, branchy.Program.Nodes[branchy.RootNode].Plan);

        // A dependent schema with a keyword the plan does not fuse keeps the whole node on the general path.
        using JsonSchemaEvaluator negated = JsonSchemaEvaluator.Compile("""{"dependentSchemas": {"a": {"not": {"properties": {"b": {"type": "string"}}}}}, "unevaluatedProperties": false}""");
        Assert.AreNotEqual(NodePlan.FusedObject, negated.Program.Nodes[negated.RootNode].Plan);
    }

    [TestMethod]
    public void ADynamicReferenceElsewhereInTheProgramDoesNotBlockFusion()
    {
        // A generated program compiles every schema of a compilation as one program with an entry point per type. A
        // live $dynamicRef in one schema must not cost the fused plan in an unrelated one.
        const string program = """
            {
              "$schema": "https://json-schema.org/draft/2020-12/schema",
              "$id": "https://example.com/program",
              "$defs": {
                "fusable": {
                  "allOf": [
                    {"properties": {"id": {"type": "integer"}, "name": {"type": "string"}}},
                    {"if": {"required": ["active"]}, "then": {"properties": {"active": {"type": "boolean"}}}}
                  ],
                  "unevaluatedProperties": false
                },
                "dynamic": {
                  "$id": "dynamic",
                  "$ref": "a",
                  "$defs": {
                    "a": {"$id": "a", "$dynamicAnchor": "items", "$ref": "b"},
                    "b": {"$id": "b", "$dynamicAnchor": "items", "type": "array", "items": {"$dynamicRef": "#items"}}
                  }
                }
              }
            }
            """;
        using JsonSchemaEvaluator root = JsonSchemaEvaluator.Compile(System.Text.Encoding.UTF8.GetBytes(program), "#/$defs/fusable");
        root.RegisterEntryPoints(["#/$defs/dynamic"]);
        Assert.IsTrue(root.UsesDynamicScope, "The dynamic schema keeps its dynamic scope.");
        Assert.AreEqual(NodePlan.FusedObject, root.Program.Nodes[root.RootNode].Plan, "The unrelated schema still fuses.");

        JsonSchemaEvaluator fusable = root.ForEntryPoint("#/$defs/fusable");
        Assert.IsTrue(fusable.Evaluate("""{"id": 1, "name": "n", "active": true}"""));
        Assert.IsFalse(fusable.Evaluate("""{"id": 1, "other": true}"""));
        Assert.IsFalse(fusable.Evaluate("""{"active": "no"}"""));

        JsonSchemaEvaluator dynamic = root.ForEntryPoint("#/$defs/dynamic");
        Assert.IsTrue(dynamic.Evaluate("[[], [[]]]"));
        Assert.IsFalse(dynamic.Evaluate("[1]"));
    }
}

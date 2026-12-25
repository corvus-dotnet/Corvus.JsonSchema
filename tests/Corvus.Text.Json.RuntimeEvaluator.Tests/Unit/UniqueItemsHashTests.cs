// <copyright file="UniqueItemsHashTests.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

using System.Text;
using Corvus.Text.Json.RuntimeEvaluator;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Corvus.Text.Json.RuntimeEvaluator.Tests.Unit;

/// <summary>
/// The evaluator's <c>uniqueItems</c> set hashes an item as JSON equality reads it, so equal items written
/// differently are found, and distinct items (including numbers too large for a double) are not taken as equal.
/// </summary>
[TestClass]
public class UniqueItemsHashTests
{
    [TestMethod]
    [DataRow("[12345.6, 1.23456e4]")]
    [DataRow("[1, 1.0, 10e-1]")]
    [DataRow("[1e400, 10e399]")]
    [DataRow("[0, -0, 0.0]")]
    [DataRow("[0, -0]")]
    [DataRow("[-0, 0]")]
    [DataRow("[-0, -0.0]")]
    [DataRow("[[0], [-0]]")]
    [DataRow("[{\"a\": 0}, {\"a\": -0}]")]
    [DataRow("[1, 2, 3, 4, 5, 6, 7, 8, 0, -0]")]
    [DataRow("[\"A\", \"\\u0041\"]")]
    [DataRow("[\"caf\\u00e9\", \"caf\u00e9\"]")]
    [DataRow("[{\"\\u0061\": 1}, {\"a\": 1}]")]
    [DataRow("[{\"a\": 1, \"b\": 2}, {\"b\": 2, \"a\": 1}]")]
    [DataRow("[[12345.6], [1.23456e4]]")]
    public void EqualItemsAreFound(string json)
    {
        using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile("""{"uniqueItems": true}""");
        Assert.IsFalse(evaluator.Evaluate(json));
    }

    [TestMethod]
    [DataRow("[1e400, 2e400, 1e401]")]
    [DataRow("[{\"a\": 1, \"b\": 2}, {\"a\": 2, \"b\": 1}]")]
    [DataRow("[\"A\", \"a\"]")]
    public void DistinctItemsAreUnique(string json)
    {
        using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile("""{"uniqueItems": true}""");
        Assert.IsTrue(evaluator.Evaluate(json));
    }

    [TestMethod]
    public void ManyDistinctStringsAndNumbersAreUnique()
    {
        var json = new StringBuilder("[");
        for (int i = 0; i < 2_000; i++)
        {
            json.Append(i == 0 ? string.Empty : ",").Append("\"item").Append(i).Append("\",").Append(i).Append("e400");
        }

        json.Append(']');
        using JsonSchemaEvaluator evaluator = JsonSchemaEvaluator.Compile("""{"uniqueItems": true}""");
        Assert.IsTrue(evaluator.Evaluate(json.ToString()));
    }
}
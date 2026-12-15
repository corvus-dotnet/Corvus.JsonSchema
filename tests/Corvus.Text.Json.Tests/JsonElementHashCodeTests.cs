// <copyright file="JsonElementHashCodeTests.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

using System;
using System.Collections.Generic;
using System.Text;
using Corvus.Text.Json;
using Corvus.Text.Json.Internal;
using Generated = Corvus.Text.Json.Tests.GeneratedModels.Draft202012;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Corvus.Text.Json.Tests;

/// <summary>
/// The hash code of a JSON value agrees with JSON equality (equal values have equal hash codes), and spreads distinct
/// values, so that a hash set of values, such as the one that checks <c>uniqueItems</c>, takes linear time.
/// </summary>
[TestClass]
public class JsonElementHashCodeTests
{
    private const int DistinctValueCount = 2_000;

    // A few collisions between 2,000 random 32-bit hash codes are possible; a broken hash gives hundreds or one.
    private const int MinimumDistinctHashCodes = DistinctValueCount - 10;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void DistinctStringsHaveDistinctHashCodes(bool mutable)
    {
        var json = new StringBuilder("[");
        for (int i = 0; i < DistinctValueCount; i++)
        {
            json.Append(i == 0 ? "\"" : ",\"").Append("item").Append(i).Append('"');
        }

        json.Append(']');
        Assert.IsTrue(CountDistinctItemHashCodes(json.ToString(), mutable) >= MinimumDistinctHashCodes);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void DistinctNumbersHaveDistinctHashCodes(bool mutable)
    {
        var json = new StringBuilder("[");
        for (int i = 0; i < DistinctValueCount; i++)
        {
            json.Append(i == 0 ? string.Empty : ",").Append(i * 37).Append('.').Append(i % 10 + 1);
        }

        json.Append(']');
        Assert.IsTrue(CountDistinctItemHashCodes(json.ToString(), mutable) >= MinimumDistinctHashCodes);
    }

    [TestMethod]
    [DataRow(false, "[\"A\", \"\\u0041\"]")]
    [DataRow(true, "[\"A\", \"\\u0041\"]")]
    [DataRow(false, "[\"caf\\u00e9\", \"café\"]")]
    [DataRow(true, "[\"caf\\u00e9\", \"café\"]")]
    [DataRow(false, "[{\"\\u0061\": 1}, {\"a\": 1}]")]
    [DataRow(true, "[{\"\\u0061\": 1}, {\"a\": 1}]")]
    [DataRow(false, "[12345.6, 1.23456e4, 123456e-1, 0.0123456e6]")]
    [DataRow(true, "[12345.6, 1.23456e4, 123456e-1, 0.0123456e6]")]
    [DataRow(false, "[1, 1.0, 10e-1, 0.1e1]")]
    [DataRow(true, "[1, 1.0, 10e-1, 0.1e1]")]
    [DataRow(false, "[0, 0.0, 0e5]")]
    [DataRow(true, "[0, 0.0, 0e5]")]
    [DataRow(false, "[-0.5, -5e-1, -50E-2]")]
    [DataRow(true, "[-0.5, -5e-1, -50E-2]")]
    [DataRow(false, "[[12345.6, \"A\"], [1.23456e4, \"\\u0041\"]]")]
    [DataRow(true, "[[12345.6, \"A\"], [1.23456e4, \"\\u0041\"]]")]
    public void EqualValuesHaveEqualHashCodes(bool mutable, string json)
    {
        Assert.AreEqual(1, CountDistinctItemHashCodes(json, mutable));
    }

    [TestMethod]
    public void AnEscapedLoneSurrogateHasTheHashCodeOfTheBytesItIsReadAs()
    {
        // An escape of half of a surrogate pair is equal to the generalized UTF-8 bytes it is read as.
        byte[] json = [.. "[\"\\ud800\", \""u8.ToArray(), 0xED, 0xA0, 0x80, .. "\"]"u8.ToArray()];
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        JsonElement escaped = doc.RootElement[0];
        JsonElement raw = doc.RootElement[1];
        Assert.IsTrue(escaped.Equals(raw));
        Assert.AreEqual(escaped.GetHashCode(), raw.GetHashCode());
    }

    [TestMethod]
    [DataRow("[12345.6, 1.23456e4]")]
    [DataRow("[1, 1.0]")]
    [DataRow("[\"A\", \"\\u0041\"]")]
    [DataRow("[\"caf\\u00e9\", \"café\"]")]
    [DataRow("[{\"\\u0061\": 1}, {\"a\": 1}]")]
    [DataRow("[[12345.6], [1.23456e4]]")]
    public void AGeneratedUniqueItemsCheckFindsEqualItems(string json)
    {
        using ParsedJsonDocument<Generated.UniqueItemsArray> doc = ParsedJsonDocument<Generated.UniqueItemsArray>.Parse(json);
        Assert.IsFalse(doc.RootElement.EvaluateSchema());
    }

    [TestMethod]
    public void AGeneratedUniqueItemsCheckAcceptsDistinctStrings()
    {
        var json = new StringBuilder("[");
        for (int i = 0; i < DistinctValueCount; i++)
        {
            json.Append(i == 0 ? "\"" : ",\"").Append("item").Append(i).Append('"');
        }

        json.Append(']');
        using ParsedJsonDocument<Generated.UniqueItemsArray> doc = ParsedJsonDocument<Generated.UniqueItemsArray>.Parse(json.ToString());
        Assert.IsTrue(doc.RootElement.EvaluateSchema());
    }

    [TestMethod]
    [DataRow("[12345.6, 1.23456e4]")]
    [DataRow("[1, 1.0]")]
    [DataRow("[\"A\", \"\\u0041\"]")]
    [DataRow("[\"caf\\u00e9\", \"café\"]")]
    [DataRow("[{\"\\u0061\": 1}, {\"a\": 1}]")]
    [DataRow("[[12345.6], [1.23456e4]]")]
    public void UniqueItemsHashSetFindsEqualItems(string json)
    {
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        Assert.IsFalse(AddsEveryItem(doc.RootElement));
    }

    [TestMethod]
    public void UniqueItemsHashSetAcceptsManyDistinctStrings()
    {
        var json = new StringBuilder("[");
        for (int i = 0; i < DistinctValueCount; i++)
        {
            json.Append(i == 0 ? "\"" : ",\"").Append("item").Append(i).Append('"');
        }

        json.Append(']');
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json.ToString());
        Assert.IsTrue(AddsEveryItem(doc.RootElement));
    }

    private static bool AddsEveryItem(JsonElement array)
    {
        IJsonDocument parent = ((IJsonElement)array).ParentDocument;
        int parentIndex = ((IJsonElement)array).ParentDocumentIndex;
        using var set = new UniqueItemsHashSet(parent, array.GetArrayLength(), stackalloc int[UniqueItemsHashSet.StackAllocBucketSize], stackalloc byte[UniqueItemsHashSet.StackAllocEntrySize]);
        bool addedEvery = true;
        var enumerator = new ArrayEnumerator(parent, parentIndex);
        while (enumerator.MoveNext())
        {
            addedEvery &= set.AddItemIfNotExists(enumerator.CurrentIndex);
        }

        return addedEvery;
    }

    private static int CountDistinctItemHashCodes(string json, bool mutable)
    {
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        var hashCodes = new HashSet<int>();
        if (mutable)
        {
            using JsonWorkspace workspace = JsonWorkspace.Create();
            using JsonDocumentBuilder<JsonElement.Mutable> builder = doc.RootElement.CreateBuilder(workspace);
            foreach (JsonElement.Mutable item in builder.RootElement.EnumerateArray())
            {
                hashCodes.Add(item.GetHashCode());
            }
        }
        else
        {
            foreach (JsonElement item in doc.RootElement.EnumerateArray())
            {
                hashCodes.Add(item.GetHashCode());
            }
        }

        return hashCodes.Count;
    }
}
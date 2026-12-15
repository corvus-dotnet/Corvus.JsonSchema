// <copyright file="PropertyNameHashTests.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

using System;
using System.Collections.Generic;
using System.Text;
using Corvus.Text.Json;
using Corvus.Text.Json.Internal;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Corvus.Text.Json.Tests;

/// <summary>
/// <see cref="Utf8Hash"/>, the hash of the property maps of a document (and of the key sets that JSONata, JMESPath,
/// YAML and TOON build from their input), spreads property names that an attacker chooses, while a name of up to
/// <see cref="Utf8Hash.PerfectHashLength"/> bytes keeps the hash that is its own bytes.
/// </summary>
[TestClass]
public class PropertyNameHashTests
{
    private const int NameCount = 2_000;

    // A few collisions between 2,000 random 32-bit hash codes are possible; a hash an attacker can collide gives one.
    private const int MinimumDistinctHashCodes = NameCount - 10;

    [TestMethod]
    public void LongNamesThatShareTheirFirstBytesLengthAndLastByteHaveDistinctHashCodes()
    {
        var hashCodes = new HashSet<ulong>();
        for (int i = 0; i < NameCount; i++)
        {
            hashCodes.Add(Utf8Hash.GetHashCode(Encoding.UTF8.GetBytes($"prop_aaX{i:D6}Z")));
        }

        Assert.IsTrue(hashCodes.Count >= MinimumDistinctHashCodes, $"{hashCodes.Count} distinct hash codes");
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("a")]
    [DataRow("ab")]
    [DataRow("abc")]
    [DataRow("abcd")]
    [DataRow("abcde")]
    [DataRow("abcdef")]
    [DataRow("abcdefg")]
    public void AShortNameHasThePerfectHashOfItsBytes(string name)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(name);
        ulong expected = 0;
        for (int i = 0; i < bytes.Length; i++)
        {
            expected |= (ulong)bytes[i] << (8 * i);
        }

        Assert.AreEqual(expected, Utf8Hash.GetHashCode(bytes));
        Assert.AreEqual(0UL, Utf8Hash.GetHashCode(bytes) & Utf8Hash.HashMask);
    }

    [TestMethod]
    public void ALongNameHasAHashThatNoShortNameHas()
    {
        for (int length = Utf8Hash.PerfectHashLength + 1; length <= 64; length++)
        {
            for (int fill = 0; fill < 256; fill++)
            {
                byte[] bytes = new byte[length];
                bytes.AsSpan().Fill((byte)fill);
                Assert.AreNotEqual(0UL, Utf8Hash.GetHashCode(bytes) & Utf8Hash.HashMask, $"length {length}, byte {fill}");
            }
        }
    }

    [TestMethod]
    [DataRow("abcdefgh")]
    [DataRow("a much longer property name")]
    public void EqualLongNamesHaveEqualHashCodes(string name)
    {
        byte[] first = Encoding.UTF8.GetBytes(name);
        byte[] second = Encoding.UTF8.GetBytes("x" + name).AsSpan(1).ToArray();
        Assert.AreEqual(Utf8Hash.GetHashCode(first), Utf8Hash.GetHashCode(second));
    }

    [TestMethod]
    public void AnObjectWithLongNamesThatShareTheirFirstBytesFindsEachProperty()
    {
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(ObjectWithLongNames(reversed: false));
        JsonElement root = doc.RootElement;
        root.EnsurePropertyMap();
        for (int i = 0; i < NameCount; i++)
        {
            Assert.IsTrue(root.TryGetProperty($"prop_aaX{i:D6}Z", out JsonElement value));
            Assert.AreEqual(i, value.GetInt32());
        }

        Assert.IsFalse(root.TryGetProperty("prop_aaX999999Z", out _));
    }

    [TestMethod]
    public void ObjectsWithLongNamesThatShareTheirFirstBytesAreEqualInAnyOrder()
    {
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse($"[{ObjectWithLongNames(reversed: false)},{ObjectWithLongNames(reversed: true)}]");
        Assert.IsTrue(doc.RootElement[0].Equals(doc.RootElement[1]));
    }

    private static string ObjectWithLongNames(bool reversed)
    {
        var json = new StringBuilder("{");
        for (int n = 0; n < NameCount; n++)
        {
            int i = reversed ? NameCount - 1 - n : n;
            json.Append(n == 0 ? "\"" : ",\"").Append($"prop_aaX{i:D6}Z").Append("\":").Append(i);
        }

        return json.Append('}').ToString();
    }
}
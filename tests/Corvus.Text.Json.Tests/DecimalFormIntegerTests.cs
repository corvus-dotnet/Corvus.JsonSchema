// <copyright file="DecimalFormIntegerTests.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text;
using Corvus.Text.Json.Internal;
using Corvus.Text.Json.Tests.GeneratedModels.Draft202012;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Corvus.Text.Json.Tests;

/// <summary>
/// Reading, as a .NET integer, a number that is an integer but is written with a fractional part or an exponent
/// (such as <c>312.0</c> or <c>3e2</c>). JSON Schema takes these for integers, so a value that is valid for an
/// integer type has to convert to it.
/// </summary>
/// <remarks>See https://github.com/corvus-dotnet/Corvus.JsonSchema/issues/1100.</remarks>
[TestClass]
public class DecimalFormIntegerTests
{
    /// <summary>
    /// Gets numbers, each with its integer value, or <see langword="null"/> when it is not an integer.
    /// </summary>
    public static IEnumerable<object?[]> Numbers
    {
        get
        {
            // The forms in the issue.
            yield return ["312", "312"];
            yield return ["312.0", "312"];
            yield return ["3e2", "300"];

            // Each way of writing the exponent.
            yield return ["3E2", "300"];
            yield return ["3e+2", "300"];
            yield return ["3e02", "300"];
            yield return ["3e0", "3"];
            yield return ["3e-0", "3"];
            yield return ["-3e2", "-300"];
            yield return ["-312.000", "-312"];

            // The exponent moves the point past the fractional digits, up to them, and not far enough.
            yield return ["1.5e1", "15"];
            yield return ["1.5e3", "1500"];
            yield return ["1.50e1", "15"];
            yield return ["1.25e1", null];
            yield return ["0.03e2", "3"];
            yield return ["0.03e1", null];
            yield return ["1.10e1", "11"];

            // A negative exponent takes trailing zeros away, and cannot take any other digit.
            yield return ["1200e-2", "12"];
            yield return ["1200.00e-2", "12"];
            yield return ["1200e-3", null];
            yield return ["1.0e-1", null];
            yield return ["10.0e-1", "1"];
            yield return ["3000000000000000000000000000000000000000000e-42", "3"];

            // Zero, whatever its sign, places and exponent.
            yield return ["0", "0"];
            yield return ["-0", "0"];
            yield return ["0.0", "0"];
            yield return ["-0.0", "0"];
            yield return ["0e5", "0"];
            yield return ["0.00e-5", "0"];
            yield return ["-0e999999999999999999999", "0"];
            yield return ["0e-999999999999999999999", "0"];

            // Not integers.
            yield return ["312.5", null];
            yield return ["0.5", null];
            yield return ["-0.1", null];
            yield return ["1e-1", null];
            yield return ["312.00000000000000000000000000000000000000001", null];
            yield return ["1e-999999999999999999999", null];

            // Exponents at the edges of int and long, where a wrapped exponent would change the answer.
            yield return ["1.5e-2147483648", null];
            yield return ["1.5e-9223372036854775808", null];
            yield return ["1.5e-9223372036854775809", null];

            // The limits of each type, one past them, and the same limits written with a point and an exponent.
            string[] limits =
            [
                "127", "128", "-128", "-129", "255", "256",
                "32767", "32768", "-32768", "-32769", "65535", "65536",
                "2147483647", "2147483648", "-2147483648", "-2147483649", "4294967295", "4294967296",
                "9223372036854775807", "9223372036854775808", "-9223372036854775808", "-9223372036854775809",
                "18446744073709551615", "18446744073709551616", "18446744073709551620",
                "170141183460469231731687303715884105727", "170141183460469231731687303715884105728",
                "-170141183460469231731687303715884105728", "-170141183460469231731687303715884105729",
                "340282366920938463463374607431768211455", "340282366920938463463374607431768211456",
                "340282366920938463463374607431768211460",
            ];

            foreach (string limit in limits)
            {
                int digits = limit.TrimStart('-').Length;
                int first = limit.Length - digits + 1;
                yield return [limit, limit];
                yield return [limit + ".0", limit];
                yield return [limit + "00e-2", limit];
                yield return [limit.Insert(first, ".") + "e" + (digits - 1).ToString(CultureInfo.InvariantCulture), limit];
                yield return [limit + ".5", null];
            }

            // Powers of ten either side of each type's range.
            foreach (int power in new[] { 2, 3, 4, 5, 9, 10, 18, 19, 20, 38, 39, 100 })
            {
                yield return ["1e" + power.ToString(CultureInfo.InvariantCulture), "1" + new string('0', power)];
                yield return ["-1e" + power.ToString(CultureInfo.InvariantCulture), "-1" + new string('0', power)];
            }
        }
    }

    /// <summary>
    /// Gets the text of <see cref="Numbers"/>.
    /// </summary>
    public static IEnumerable<object?[]> NumberTexts => Numbers.Select(n => new object?[] { n[0] });

    [TestMethod]
    [DynamicData(nameof(Numbers))]
    public void ParsedDocument(string json, string? integer)
    {
        using var document = ParsedJsonDocument<JsonElement>.Parse(json);
        AssertReads(document.RootElement, json, integer);
    }

    [TestMethod]
    [DynamicData(nameof(Numbers))]
    public void DocumentBuilder(string json, string? integer)
    {
        using var workspace = JsonWorkspace.Create();
        using var document = ParsedJsonDocument<JsonElement>.Parse(json);
        using JsonDocumentBuilder<JsonElement.Mutable> builder = document.RootElement.CreateBuilder(workspace);
        AssertReads(builder.RootElement, json, integer);
    }

    [TestMethod]
    [DynamicData(nameof(Numbers))]
    public void FixedValueDocument(string json, string? integer)
    {
        var document = FixedJsonValueDocument<JsonElement>.ForNumberFromSpan(Encoding.UTF8.GetBytes(json));
        AssertReads(document.RootElement, json, integer);
    }

    /// <summary>
    /// The consistency the issue asks for: a generated integer type converts exactly the values it validates.
    /// </summary>
    [TestMethod]
    [DynamicData(nameof(NumberTexts))]
    public void GeneratedTypesConvertWhatTheyValidate(string json)
    {
        using var document = ParsedJsonDocument<FormatTypes>.Parse(
            $$"""
            {
                "sbyte": {{json}},
                "byte": {{json}},
                "int16": {{json}},
                "uint16": {{json}},
                "int32": {{json}},
                "uint32": {{json}},
                "int64": {{json}},
                "uint64": {{json}},
                "int128": {{json}},
                "uint128": {{json}}
            }
            """);

        FormatTypes types = document.RootElement;
        Assert.AreEqual(types.Sbyte.EvaluateSchema(), types.Sbyte.TryGetValue(out sbyte _), $"{json} as sbyte");
        Assert.AreEqual(types.ByteValue.EvaluateSchema(), types.ByteValue.TryGetValue(out byte _), $"{json} as byte");
        Assert.AreEqual(types.Int16Value.EvaluateSchema(), types.Int16Value.TryGetValue(out short _), $"{json} as short");
        Assert.AreEqual(types.Uint16.EvaluateSchema(), types.Uint16.TryGetValue(out ushort _), $"{json} as ushort");
        Assert.AreEqual(types.Int32Value.EvaluateSchema(), types.Int32Value.TryGetValue(out int _), $"{json} as int");
        Assert.AreEqual(types.Uint32.EvaluateSchema(), types.Uint32.TryGetValue(out uint _), $"{json} as uint");
        Assert.AreEqual(types.Int64Value.EvaluateSchema(), types.Int64Value.TryGetValue(out long _), $"{json} as long");
        Assert.AreEqual(types.Uint64.EvaluateSchema(), types.Uint64.TryGetValue(out ulong _), $"{json} as ulong");
#if NET
        Assert.AreEqual(types.Int128.EvaluateSchema(), types.Int128.TryGetValue(out Int128 _), $"{json} as Int128");
        Assert.AreEqual(types.Uint128.EvaluateSchema(), types.Uint128.TryGetValue(out UInt128 _), $"{json} as UInt128");
#endif
    }

    /// <summary>
    /// An integer too large for the type is not valid for it, however large its exponent.
    /// </summary>
    [TestMethod]
    [DataRow("1e2147483647")]
    [DataRow("1.5e2147483647")]
    [DataRow("-1e2147483647")]
    [DataRow("1e9999999999")]
    public void GeneratedTypesRefuseAHugeExponent(string json)
    {
        using var document = ParsedJsonDocument<FormatTypes>.Parse($$"""{"int32": {{json}}, "uint64": {{json}}, "double": {{json}}}""");
        Assert.IsFalse(document.RootElement.Int32Value.EvaluateSchema());
        Assert.IsFalse(document.RootElement.Int32Value.TryGetValue(out int _));
        Assert.IsFalse(document.RootElement.Uint64.EvaluateSchema());
        Assert.IsFalse(document.RootElement.Uint64.TryGetValue(out ulong _));
        Assert.IsFalse(document.RootElement.DoubleValue.EvaluateSchema());
    }

    [TestMethod]
    public void GeneratedConversionOperators()
    {
        using var document = ParsedJsonDocument<FormatTypes>.Parse("""{"int32": 312.0, "int64": 3e2, "uint64": -0}""");
        Assert.AreEqual(312, (int)document.RootElement.Int32Value);
        Assert.AreEqual(300L, (long)document.RootElement.Int64Value);
        Assert.AreEqual(0UL, (ulong)document.RootElement.Uint64);
    }

    /// <summary>
    /// A short text can name a huge integer, so writing one out is bounded.
    /// </summary>
    [TestMethod]
    [DataRow("1e9999", true)]
    [DataRow("1e10000", false)]
    [DataRow("1e2147483647", false)]
    [DataRow("1e999999999999999999999", false)]
    public void BigIntegerIsBounded(string json, bool expected)
    {
        using var document = ParsedJsonDocument<JsonElement>.Parse(json);
        Assert.AreEqual(expected, document.RootElement.TryGetBigInteger(out BigInteger value));
        Assert.AreEqual(expected ? BigInteger.Pow(10, 9999) : BigInteger.Zero, value);
    }

    /// <summary>
    /// The bound is on what an exponent adds, and does not apply to digits that are in the document.
    /// </summary>
    [TestMethod]
    public void BigIntegerDigitsAreNotBounded()
    {
        string digits = new('7', 10_050);
        using var document = ParsedJsonDocument<JsonElement>.Parse(digits);
        Assert.AreEqual(BigInteger.Parse(digits, CultureInfo.InvariantCulture), document.RootElement.GetBigInteger());
    }

    private static void AssertReads<T>(T element, string json, string? integer)
        where T : struct, IJsonElement<T>
    {
        BigInteger? expected = integer is string s ? BigInteger.Parse(s, CultureInfo.InvariantCulture) : null;
        IJsonDocument document = element.ParentDocument;
        int index = element.ParentDocumentIndex;

        AssertRead(document.TryGetValue(index, out sbyte sbyteValue), sbyteValue, sbyte.MinValue, sbyte.MaxValue);
        AssertRead(document.TryGetValue(index, out byte byteValue), byteValue, byte.MinValue, byte.MaxValue);
        AssertRead(document.TryGetValue(index, out short shortValue), shortValue, short.MinValue, short.MaxValue);
        AssertRead(document.TryGetValue(index, out ushort ushortValue), ushortValue, ushort.MinValue, ushort.MaxValue);
        AssertRead(document.TryGetValue(index, out int intValue), intValue, int.MinValue, int.MaxValue);
        AssertRead(document.TryGetValue(index, out uint uintValue), uintValue, uint.MinValue, uint.MaxValue);
        AssertRead(document.TryGetValue(index, out long longValue), longValue, long.MinValue, long.MaxValue);
        AssertRead(document.TryGetValue(index, out ulong ulongValue), ulongValue, ulong.MinValue, ulong.MaxValue);
#if NET
        AssertRead(document.TryGetValue(index, out Int128 int128Value), int128Value, Int128.MinValue, Int128.MaxValue);
        AssertRead(document.TryGetValue(index, out UInt128 uint128Value), uint128Value, UInt128.MinValue, UInt128.MaxValue);
#endif

        Assert.AreEqual(expected.HasValue, document.TryGetValue(index, out BigInteger bigValue), $"{json} as BigInteger");
        Assert.AreEqual(expected ?? BigInteger.Zero, bigValue, $"{json} as BigInteger");

        void AssertRead(bool success, BigInteger value, BigInteger minimum, BigInteger maximum)
        {
            bool inRange = expected is BigInteger e && e >= minimum && e <= maximum;
            Assert.AreEqual(inRange, success, $"{json} in {minimum}..{maximum}");
            Assert.AreEqual(inRange ? expected!.Value : BigInteger.Zero, value, $"{json} in {minimum}..{maximum}");
        }
    }
}
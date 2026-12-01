// <copyright file="BinaryJsonNumberDecimalConversionTests.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

#pragma warning disable SA1600 // Elements should be documented

using System.Globalization;
using System.Text.Json;

namespace Corvus.Json.Specs.Tests.CoverageGap;

/// <summary>
/// The conversion of a binary floating point number to a decimal rounds to 15 significant digits (7 for a float),
/// whatever the runtime's own conversion does: .NET 11 gives the exact value of the binary number.
/// </summary>
[TestClass]
public class BinaryJsonNumberDecimalConversionTests
{
    [TestMethod]
    [DataRow("0.0075", "0.0001", true)]
    [DataRow("0.00751", "0.0001", false)]
    [DataRow("12391239123", "1e-8", true)]
    [DataRow("0.07", "0.01", true)]
    [DataRow("0.075", "0.01", false)]
    [DataRow("4.35", "0.01", true)]
    [DataRow("-4.35", "0.01", true)]
    [DataRow("1e20", "1e15", true)]
    public void AJsonNumberIsAMultipleOfTheDecimalText(string value, string factor, bool expected)
    {
        using var document = JsonDocument.Parse($"[{value}, {factor}]");
        Assert.AreEqual(expected, BinaryJsonNumber.IsMultipleOf(document.RootElement[0], BinaryJsonNumber.FromJson(document.RootElement[1])));
    }

#if NET8_0_OR_GREATER
    [TestMethod]
    [DataRow(0.0001, "0.0001")]
    [DataRow(-0.1, "-0.1")]
    [DataRow(0.30000000000000004, "0.3")]
    [DataRow(1e15, "1000000000000000")]
    [DataRow(1.25e28, "12500000000000000000000000000")]
    [DataRow(1e-28, "0.0000000000000000000000000001")]
    [DataRow(1e-30, "0")]
    [DataRow(123456789.12345678, "123456789.123457")]
    public void ADoubleConvertsWithFifteenDigits(double value, string expected)
    {
        BinaryJsonNumber number = new(value);
        Assert.AreEqual(expected, number.CreateChecked<decimal>().ToString(CultureInfo.InvariantCulture));
        Assert.AreEqual(expected, number.CreateSaturating<decimal>().ToString(CultureInfo.InvariantCulture));
        Assert.AreEqual(expected, number.CreateTruncating<decimal>().ToString(CultureInfo.InvariantCulture));
    }

    [TestMethod]
    [DataRow(0.1f, "0.1")]
    [DataRow(1234.5678f, "1234.568")]
    public void AFloatConvertsWithSevenDigits(float value, string expected)
    {
        Assert.AreEqual(expected, new BinaryJsonNumber(value).CreateChecked<decimal>().ToString(CultureInfo.InvariantCulture));
    }

    [TestMethod]
    public void AHalfConvertsAsAFloatDoes()
    {
        Assert.AreEqual("0.09997559", new BinaryJsonNumber((Half)0.1).CreateChecked<decimal>().ToString(CultureInfo.InvariantCulture)[..10]);
        Assert.AreEqual(1.5m, new BinaryJsonNumber((Half)1.5).CreateChecked<decimal>());
    }

    [TestMethod]
    [DataRow(1e29)]
    [DataRow(-1e29)]
    [DataRow(double.PositiveInfinity)]
    [DataRow(double.NegativeInfinity)]
    [DataRow(double.NaN)]
    public void AValueOutsideTheRangeOverflowsOrSaturates(double value)
    {
        BinaryJsonNumber number = new(value);
        decimal limit = double.IsNaN(value) ? 0 : value > 0 ? decimal.MaxValue : decimal.MinValue;
        Assert.ThrowsExactly<OverflowException>(() => number.CreateChecked<decimal>());
        Assert.AreEqual(limit, number.CreateSaturating<decimal>());
        Assert.AreEqual(limit, number.CreateTruncating<decimal>());
    }

    [TestMethod]
    public void ANonDecimalTargetIsUnaffected()
    {
        BinaryJsonNumber number = new(0.1);
        Assert.AreEqual(0.1, number.CreateChecked<double>());
        Assert.AreEqual(0.1f, number.CreateSaturating<float>());
        Assert.AreEqual(0, number.CreateTruncating<int>());
    }
#endif
}
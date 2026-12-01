// <copyright file="BigNumber.DecimalConversion.Tests.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

using System.Globalization;
using System.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;

namespace Corvus.Numerics.Tests;

/// <summary>
/// The conversion to decimal scales by exact powers of ten. 10^23 and above are not exact as a double, and .NET 11
/// converts a double to its exact value.
/// </summary>
[TestClass]
public class BigNumberDecimalConversionTests
{
    [TestMethod]
    [DataRow(1, 22, "10000000000000000000000")]
    [DataRow(1, 23, "100000000000000000000000")]
    [DataRow(7, 27, "7000000000000000000000000000")]
    [DataRow(-3, 25, "-30000000000000000000000000")]
    [DataRow(123456789, -25, "0.0000000000000000123456789")]
    [DataRow(1, -28, "0.0000000000000000000000000001")]
    public void ScalesByExactPowersOfTen(int significand, int exponent, string expected)
    {
        ((decimal)new BigNumber(new BigInteger(significand), exponent)).ToString(CultureInfo.InvariantCulture).ShouldBe(expected);
    }
}
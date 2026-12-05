// <copyright file="EvaluationTimeErrorTests.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Corvus.Text.Json.Jsonata.Tests;

/// <summary>
/// Errors that jsonata-js raises when the offending call or constructor is evaluated, not
/// when the expression is built. The compiler can see some of them in advance (a built-in
/// called with the wrong number of arguments, a constant <c>$formatNumber</c> picture that
/// cannot be parsed, an object constructor with duplicate constant keys), but the expression
/// is still valid: a branch that never runs never fails, and a user binding may shadow the
/// built-in. Every expected value here was produced by jsonata-js.
/// </summary>
[TestClass]
public class EvaluationTimeErrorTests
{
    private static readonly JsonataEvaluator Evaluator = JsonataEvaluator.Default;

    [TestMethod]
    [DataRow("false ? $sum() : 1", "{}", "1")]
    [DataRow("x ? $length('a','b') : 2", "{}", "2")]
    [DataRow("false ? $formatNumber(20, '#;#;#') : 1", "{}", "1")]
    [DataRow("""false ? $formatNumber(20, '#;#;#', {"per-mille":"x"}) : 1""", "{}", "1")]
    [DataRow("false ? (5 ~> $sum(1, 2)) : 1", "{}", "1")]
    [DataRow("false ? (5 ~> $length('x')) : 1", "{}", "1")]
    [DataRow("""false ? {"a":1,"a":2} : 1""", "{}", "1")]
    [DataRow("""false ? {"a":x,"a":2} : 1""", "{}", "1")]
    [DataRow("""false ? [x.{"a":y,"a":2}] : 1""", "{}", "1")]
    [DataRow("""[x.{"a":y,"a":2}]""", "{}", "[]")]
    public void AnErrorInABranchThatDoesNotRunIsNotRaised(string expression, string data, string expected)
    {
        Assert.AreEqual(expected, Evaluator.EvaluateToString(expression, data));
    }

    [TestMethod]
    [DataRow("($sum := function(){1}; $sum())", "1")]
    [DataRow("($length := function($a,$b){$a & $b}; $length('a','b'))", "\"ab\"")]
    [DataRow("($sum := function($x){$x*2}; 5 ~> $sum())", "10")]
    [DataRow("($sum := function($x){$x*2}; 5 ~> $sum)", "10")]
    [DataRow("($sum := function($x, $y){$x*$y}; 5 ~> $sum(3))", "15")]
    [DataRow("($f := $sum; [1,2] ~> $f())", "3")]
    public void AUserFunctionThatShadowsABuiltInIsCalledWithItsOwnArity(string expression, string expected)
    {
        Assert.AreEqual(expected, Evaluator.EvaluateToString(expression, "{}"));
    }

    [TestMethod]
    [DataRow("$formatNumber(nothing, '#;#;#')")]
    [DataRow("""$formatNumber(nothing, '#;#;#', {"zero-digit":"0"})""")]
    public void FormatNumberOfUndefinedIsUndefinedWhateverThePicture(string expression)
    {
        Assert.IsNull(Evaluator.EvaluateToString(expression, "{}"));
    }

    [TestMethod]
    [DataRow("$sum()", "T0410")]
    [DataRow("$length('a','b')", "T0410")]
    [DataRow("5 ~> $sum(1, 2)", "T0410")]
    [DataRow("(5 ~> $length('x'))", "T0410")]
    [DataRow("$formatNumber(20, '#;#;#')", "D3080")]
    [DataRow("""$formatNumber(20, '#;#;#', {"per-mille":"x"})""", "D3080")]
    public void AnErrorInABranchThatRunsIsRaised(string expression, string expectedCode)
    {
        JsonataException ex = Assert.ThrowsExactly<JsonataException>(() => Evaluator.EvaluateToString(expression, "{}"));
        Assert.AreEqual(expectedCode, ex.Code);
    }

    [TestMethod]
    [DataRow("---", "D3086")]
    [DataRow("%%", "D3086")]
    [DataRow("‰‰", "D3086")]
    [DataRow("%‰", "D3086")]
    [DataRow("#;#;#", "D3080")]
    [DataRow("#.0.0", "D3081")]
    [DataRow("0,,0", "D3089")]
    public void APictureFromTheDataRaisesTheSameErrorAsAConstantPicture(string picture, string expectedCode)
    {
        string data = $$"""{"n":42,"p":"{{picture}}"}""";
        JsonataException fromData = Assert.ThrowsExactly<JsonataException>(() => Evaluator.EvaluateToString("$formatNumber(n, p)", data));
        JsonataException constant = Assert.ThrowsExactly<JsonataException>(() => Evaluator.EvaluateToString($"$formatNumber(n, '{picture}')", data));
        Assert.AreEqual(expectedCode, fromData.Code);
        Assert.AreEqual(expectedCode, constant.Code);
    }

    [TestMethod]
    [DataRow(42, "#,##0.00", "\"42.00\"")]
    [DataRow(1234.5678, "#,##0.00", "\"1,234.57\"")]
    [DataRow(-0.0012, "#,##0.00", "\"-0.00\"")]
    [DataRow(1234.5678, "0.00e0", "\"1.23e3\"")]
    [DataRow(-0.0012, "0.00e0", "\"-1.20e-3\"")]
    [DataRow(1234.5678, "#0.0##", "\"1234.568\"")]
    public void APictureFromTheDataFormatsAsAConstantPicture(double number, string picture, string expected)
    {
        string data = $$"""{"n":{{number.ToString(System.Globalization.CultureInfo.InvariantCulture)}},"p":"{{picture}}"}""";
        Assert.AreEqual(expected, Evaluator.EvaluateToString("$formatNumber(n, p)", data));
        Assert.AreEqual(expected, Evaluator.EvaluateToString($"$formatNumber(n, '{picture}')", data));
    }

    [TestMethod]
    public void ArgumentsAreEvaluatedBeforeTheArityIsChecked()
    {
        // jsonata-js evaluates the arguments, then validates them against the signature:
        // the argument's own error wins.
        JsonataException ex = Assert.ThrowsExactly<JsonataException>(() => Evaluator.EvaluateToString("$length(nosuch(), 'b')", "{}"));
        Assert.AreEqual("T1006", ex.Code);
    }

    [TestMethod]
    public void TheArityErrorIsRaisedOnEveryEvaluation()
    {
        var evaluator = new JsonataEvaluator();
        JsonataException first = Assert.ThrowsExactly<JsonataException>(() => evaluator.EvaluateToString("$sum()", "{}"));
        JsonataException second = Assert.ThrowsExactly<JsonataException>(() => evaluator.EvaluateToString("$sum()", "{}"));
        Assert.AreEqual("T0410", first.Code);
        Assert.AreEqual("T0410", second.Code);
        Assert.AreEqual(first.Message, second.Message);
        Assert.AreNotSame(first, second);
    }

    [TestMethod]
    [DataRow("""{"a":1,"a":2}""", "{}")]
    [DataRow("""[{"a":1,"a":2}]""", "{}")]
    [DataRow("""{"a":1,"b":{"c":1,"c":2}}""", "{}")]
    [DataRow("""x.{"a":1,"a":2}""", """{"x":[1,2]}""")]
    [DataRow("""{"a":x,"a":2}""", """{"x":1}""")]
    [DataRow("""{"a":x,"b":2,"a":3}""", """{"x":1}""")]
    [DataRow("""[x.{"a":y,"a":2}]""", """{"x":[1]}""")]
    [DataRow("""x.{"a":y,"a":2}""", """{"x":[1]}""")]
    public void ConstantObjectWithDuplicateKeysThrowsD1009(string expression, string data)
    {
        JsonataException ex = Assert.ThrowsExactly<JsonataException>(() => Evaluator.EvaluateToString(expression, data));
        Assert.AreEqual("D1009", ex.Code);
    }

    [TestMethod]
    [DataRow("""{"a":1,"A":2}""", """{"a":1,"A":2}""")]
    [DataRow("""[{"a":1},{"a":2}]""", """[{"a":1},{"a":2}]""")]
    public void ConstantObjectsWithDistinctKeysAreUnchanged(string expression, string expected)
    {
        Assert.AreEqual(expected, Evaluator.EvaluateToString(expression, "{}"));
    }
}
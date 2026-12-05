// <copyright file="EvaluationTimeErrorCodeGenTests.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

using System.Reflection;
using System.Text;
using Corvus.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Corvus.Text.Json.Jsonata.CodeGeneration.Tests;

/// <summary>
/// The code-generated path for errors that jsonata-js raises when the offending call or
/// constructor is evaluated, not when the expression is built. Generation must succeed for
/// every expression here, because every one of them is valid. Each expected value was produced
/// by jsonata-js, and the runtime path is checked against the same values in
/// <c>EvaluationTimeErrorTests</c>.
/// </summary>
[TestClass]
public class EvaluationTimeErrorCodeGenTests
{
    private static CodeGenConformanceFixture? s_fixture;

    [ClassInitialize]
    public static void ClassInit(TestContext _)
    {
        s_fixture = new CodeGenConformanceFixture();
    }

    [ClassCleanup]
    public static void ClassCleanupMethod()
    {
        (s_fixture as IDisposable)?.Dispose();
        s_fixture = null;
    }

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
    [DataRow("($sum := function(){1}; $sum())", "{}", "1")]
    [DataRow("($length := function($a,$b){$a & $b}; $length('a','b'))", "{}", "\"ab\"")]
    [DataRow("($sum := function($x){$x*2}; 5 ~> $sum())", "{}", "10")]
    [DataRow("($sum := function($x){$x*2}; 5 ~> $sum)", "{}", "10")]
    [DataRow("($sum := function($x, $y){$x*$y}; 5 ~> $sum(3))", "{}", "15")]
    [DataRow("($f := $sum; [1,2] ~> $f())", "{}", "3")]
    [DataRow("$formatNumber(nothing, '#;#;#')", "{}", "undefined")]
    [DataRow("""$formatNumber(nothing, '#;#;#', {"zero-digit":"0"})""", "{}", "undefined")]
    [DataRow("$formatNumber(n, p)", """{"n":1234.5678,"p":"#,##0.00"}""", "\"1,234.57\"")]
    [DataRow("$formatNumber(n, p)", """{"n":-0.0012,"p":"0.00e0"}""", "\"-1.20e-3\"")]
    public void ValidExpressionsGenerateAndEvaluate(string expression, string data, string expected)
    {
        Assert.AreEqual(expected, Evaluate(expression, data));
    }

    [TestMethod]
    [DataRow("$sum()", "{}", "T0410")]
    [DataRow("$length('a','b')", "{}", "T0410")]
    [DataRow("5 ~> $sum(1, 2)", "{}", "T0410")]
    [DataRow("(5 ~> $length('x'))", "{}", "T0410")]
    [DataRow("$length(nosuch(), 'b')", "{}", "T1006")]
    [DataRow("$formatNumber(20, '#;#;#')", "{}", "D3080")]
    [DataRow("""$formatNumber(20, '#;#;#', {"per-mille":"x"})""", "{}", "D3080")]
    [DataRow("$formatNumber('x', '#')", "{}", "T0410")]
    [DataRow("$formatNumber(n, p)", """{"n":42,"p":"---"}""", "D3086")]
    [DataRow("$formatNumber(n, p)", """{"n":42,"p":"%%"}""", "D3086")]
    [DataRow("$formatNumber(n, p)", """{"n":42,"p":"#;#;#"}""", "D3080")]
    [DataRow("""{"a":1,"a":2}""", "{}", "D1009")]
    [DataRow("""[{"a":1,"a":2}]""", "{}", "D1009")]
    [DataRow("""{"a":1,"b":{"c":1,"c":2}}""", "{}", "D1009")]
    [DataRow("""x.{"a":1,"a":2}""", """{"x":[1,2]}""", "D1009")]
    [DataRow("""{"a":x,"a":2}""", """{"x":1}""", "D1009")]
    [DataRow("""{"a":x,"b":2,"a":3}""", """{"x":1}""", "D1009")]
    [DataRow("""[x.{"a":y,"a":2}]""", """{"x":[1]}""", "D1009")]
    [DataRow("""x.{"a":y,"a":2}""", """{"x":[1]}""", "D1009")]
    [DataRow("""{"a":1, k:2}""", """{"k":"a"}""", "D1009")]
    [DataRow("""{k:1, "a":2}""", """{"k":"a"}""", "D1009")]
    public void ErrorsAreRaisedWhenTheCallRuns(string expression, string data, string expectedCode)
    {
        JsonataException ex = Assert.ThrowsExactly<JsonataException>(() => Evaluate(expression, data));
        Assert.AreEqual(expectedCode, ex.Code);
    }

    [TestMethod]
    public void AConstantPictureIsParsedOnceAndReused()
    {
        const string Expression = "$formatNumber(n, '#,##0.00')";
        Assert.AreEqual("\"1,234.57\"", Evaluate(Expression, """{"n":1234.5678}"""));
        Assert.AreEqual("\"42.00\"", Evaluate(Expression, """{"n":42}"""));
        Assert.AreEqual("undefined", Evaluate(Expression, "{}"));
    }

    [TestMethod]
    public void AnInvalidConstantPictureRaisesItsErrorOnEveryCall()
    {
        const string Expression = "$formatNumber(n, '#;#;#')";
        Assert.AreEqual("undefined", Evaluate(Expression, "{}"));
        Assert.AreEqual("D3080", Assert.ThrowsExactly<JsonataException>(() => Evaluate(Expression, """{"n":1}""")).Code);
        Assert.AreEqual("D3080", Assert.ThrowsExactly<JsonataException>(() => Evaluate(Expression, """{"n":2}""")).Code);
    }

    [TestMethod]
    [DataRow("$match('a', /a{2,1}/)")]
    [DataRow("false ? $match('a', /a{2,1}/) : 1")]
    [DataRow("$match('a', /[^]/)")]
    [DataRow("($sum := function(){1}; $match('a', /a{2,1}/))")]
    public void ARegexThatDotNetCannotParseFailsGeneration(string expression)
    {
        // jsonata-js rejects an invalid pattern when it builds the expression, so the generator
        // rejects it when it generates the code (the source generator reports JASG003), not with
        // a TypeInitializationException from the generated class at run time.
        Assert.Throws<ArgumentException>(() => JsonataCodeGenerator.Generate(expression, "C", "N"));
    }

    [TestMethod]
    public void AValidRegexGeneratesAndEvaluates()
    {
        Assert.AreEqual("\"b\"", Evaluate("$match('abc', /B/i).match", "{}"));
    }

    private static string Evaluate(string expression, string data)
    {
        CompiledExpression compiled = s_fixture!.GetOrCompile(expression);
        Assert.IsNotNull(compiled.Method, $"Code generation failed for a valid expression: {compiled.ErrorCode} {compiled.Error}");

        using var workspace = JsonWorkspace.Create();
        using var dataDoc = ParsedJsonDocument<JsonElement>.Parse(Encoding.UTF8.GetBytes(data));
        try
        {
            object? result = compiled.Method.Invoke(null, [dataDoc.RootElement, workspace]);
            return result is JsonElement { ValueKind: not JsonValueKind.Undefined } element
                ? element.GetRawText()
                : "undefined";
        }
        catch (TargetInvocationException tie) when (tie.InnerException is JsonataException jex)
        {
            throw jex;
        }
    }
}
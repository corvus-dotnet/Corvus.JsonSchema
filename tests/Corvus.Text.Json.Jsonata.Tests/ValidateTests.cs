// <copyright file="ValidateTests.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

using System.Reflection;
using System.Text;
using Corvus.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Corvus.Text.Json.Jsonata.Tests;

/// <summary>
/// Tests for <see cref="JsonataEvaluator.Validate(string)"/> and
/// <see cref="JsonataEvaluator.Validate(byte[], string?)"/>.
/// </summary>
[TestClass]
public class ValidateTests
{
    private static readonly string TestSuiteGroups = Path.Combine(FindRepoRoot(), "Jsonata-Test-Suite", "test", "test-suite", "groups");

    /// <summary>
    /// <see cref="JsonataEvaluator.Validate(string)"/> raises an error for exactly the cases in the
    /// JSONata test suite whose expected error is a static error (an <c>S</c> code), with that code.
    /// </summary>
    /// <remarks>
    /// On the pinned suite these are exactly the expressions for which jsonata-js's
    /// <c>jsonata(expression)</c> throws, each with the expected code; every other expected error
    /// (<c>T</c>, <c>D</c> and <c>U</c> codes) is raised by evaluation.
    /// </remarks>
    [TestMethod]
    [TestCategory("testsuite")]
    [DynamicData(nameof(JsonataTestSuiteRunner.GetTestCases), typeof(JsonataTestSuiteRunner))]
    public void ValidateRaisesTheStaticErrorsOfTheTestSuite(string group, string caseName, string caseFilePath)
    {
        using var caseDoc = ParsedJsonDocument<JsonElement>.Parse(File.ReadAllBytes(caseFilePath));
        JsonElement root = caseDoc.RootElement;
        if (root.ValueKind == JsonValueKind.Array)
        {
            int open = caseName.IndexOf('[');
            root = root[int.Parse(caseName.Substring(open + 1, caseName.IndexOf(']') - open - 1))];
        }

        string expression;
        try
        {
            expression = root.TryGetProperty("expr", out JsonElement exprElement)
                ? exprElement.GetString()!
                : File.ReadAllText(Path.Combine(TestSuiteGroups, group, root.GetProperty("expr-file").GetString()!));
        }
        catch (InvalidOperationException)
        {
            // function-encodeUrl/case002 and function-encodeUrlComponent/case002 contain a lone
            // surrogate, which a string cannot hold (see JsonataTestSuiteRunner).
            return;
        }

        string? expectedCode = root.TryGetProperty("code", out JsonElement code) ? code.GetString()
            : root.TryGetProperty("error", out JsonElement error) && error.TryGetProperty("code", out JsonElement nested) ? nested.GetString()
            : null;

        var evaluator = new JsonataEvaluator();
        if (expectedCode is not null && expectedCode.StartsWith("S", StringComparison.Ordinal))
        {
            JsonataException ex = Assert.ThrowsExactly<JsonataException>(() => evaluator.Validate(expression));
            Assert.AreEqual(expectedCode, ex.Code);
        }
        else
        {
            evaluator.Validate(expression);
        }
    }

    [TestMethod]
    public void AnInvalidFunctionSignatureIsRejected()
    {
        // From issue #1086: jsonata-js 2.2.2 rejects this with S0401.
        JsonataException ex = Assert.ThrowsExactly<JsonataException>(() => JsonataEvaluator.Default.Validate("λ($arg)<n<n>>{$arg}(5)"));
        Assert.AreEqual("S0401", ex.Code);
    }

    [TestMethod]
    public void AnExpressionThatFailsOnlyForSomeInputIsAccepted()
    {
        // From issue #1086: valid, but evaluating it against {} raises T0410.
        const string Expression = "$abs(reading ?? 'missing') + 1";
        JsonataEvaluator.Default.Validate(Expression);
        Assert.AreEqual("T0410", Assert.ThrowsExactly<JsonataException>(() => JsonataEvaluator.Default.EvaluateToString(Expression, "{}")).Code);
        Assert.AreEqual("4", JsonataEvaluator.Default.EvaluateToString(Expression, """{"reading":-3}"""));
    }

    [TestMethod]
    [DataRow("$sum()")]
    [DataRow("false ? $sum() : 1")]
    [DataRow("$length('a','b')")]
    [DataRow("5 ~> $sum(1, 2)")]
    [DataRow("$formatNumber(20, '#;#;#')")]
    [DataRow("""{"a":1,"a":2}""")]
    [DataRow("""x.{"a":1,"a":2}""")]
    [DataRow("$nosuch()")]
    [DataRow("1 + 'a'")]
    public void AnErrorRaisedByEvaluationIsNotRaisedByValidation(string expression)
    {
        // jsonata-js builds every one of these expressions, and raises its error only when
        // the offending part is evaluated.
        JsonataEvaluator.Default.Validate(expression);
    }

    [TestMethod]
    [DataRow("1 +", "S0207")]
    [DataRow("(1", "S0203")]
    [DataRow("\"abc", "S0101")]
    [DataRow("λ($arr)<(sa<n>)>>{$arr}([[1]])", "S0402")]
    [DataRow("function($x)<n<n>>{1}", "S0401")]
    [DataRow("1 := 2", "S0212")]
    public void AStaticErrorIsRaisedWithItsCodeAndPosition(string expression, string expectedCode)
    {
        JsonataException ex = Assert.ThrowsExactly<JsonataException>(() => JsonataEvaluator.Default.Validate(expression));
        Assert.AreEqual(expectedCode, ex.Code);
        Assert.IsTrue(ex.Position >= 0);
    }

    [TestMethod]
    public void ASignatureWithAnUnknownTypeIsRejected()
    {
        // jsonata-js builds this expression and fails only when the function is called (with
        // T0410, naming an undefined type). No call can succeed, so it is rejected here.
        JsonataException ex = Assert.ThrowsExactly<JsonataException>(() => JsonataEvaluator.Default.Validate("function($x)<q>{1}"));
        Assert.AreEqual("S0401", ex.Code);
    }

    [TestMethod]
    [DataRow("$match('a', /a{2,1}/)")]
    [DataRow("false ? $match('a', /a{2,1}/) : 1")]
    [DataRow("$match('a', /[^]/)")]
    public void ARegexThatDotNetCannotParseRaisesTheRegexException(string expression)
    {
        // Regex literals are .NET regular expressions, compiled when the expression is compiled.
        // The exception is the one Regex throws (RegexParseException on .NET 5 and later), not a
        // JsonataException: jsonata-js also rejects an invalid pattern when it builds the
        // expression, with a SyntaxError that has no JSONata code. [^] is valid in JavaScript.
        Assert.Throws<ArgumentException>(() => new JsonataEvaluator().Validate(expression));
        Assert.Throws<ArgumentException>(() => new JsonataEvaluator().EvaluateToString(expression, "{}"));
    }

    [TestMethod]
    public void AValidExpressionIsCachedForEvaluation()
    {
        var evaluator = new JsonataEvaluator();
        evaluator.Validate("a + 1");
        Assert.AreEqual(1, CacheOf(evaluator).Count);

        Assert.AreEqual("3", evaluator.EvaluateToString("a + 1", """{"a":2}"""));
        Assert.AreEqual(1, CacheOf(evaluator).Count);
    }

    [TestMethod]
    public void AnInvalidExpressionIsNotCachedAndIsRejectedEachTime()
    {
        var evaluator = new JsonataEvaluator();
        Assert.AreEqual("S0207", Assert.ThrowsExactly<JsonataException>(() => evaluator.Validate("1 +")).Code);
        Assert.AreEqual("S0207", Assert.ThrowsExactly<JsonataException>(() => evaluator.Validate("1 +")).Code);
        Assert.AreEqual(0, CacheOf(evaluator).Count);
    }

    [TestMethod]
    public void Utf8ExpressionIsValidated()
    {
        var evaluator = new JsonataEvaluator();
        evaluator.Validate(Encoding.UTF8.GetBytes("a + 1"));
        Assert.AreEqual(0, CacheOf(evaluator).Count);

        JsonataException ex = Assert.ThrowsExactly<JsonataException>(() => evaluator.Validate(Encoding.UTF8.GetBytes("λ($arg)<n<n>>{$arg}(5)")));
        Assert.AreEqual("S0401", ex.Code);
    }

    [TestMethod]
    public void Utf8ExpressionWithACacheKeyIsCachedUnderTheKey()
    {
        var evaluator = new JsonataEvaluator();
        byte[] expression = Encoding.UTF8.GetBytes("a + 1");
        evaluator.Validate(expression, "my-key");
        Assert.IsTrue(CacheOf(evaluator).Contains("my-key"));

        using var data = ParsedJsonDocument<JsonElement>.Parse("""{"a":2}"""u8.ToArray());
        using var workspace = JsonWorkspace.Create();
        Assert.AreEqual(3, evaluator.Evaluate(expression, data.RootElement, workspace, "my-key").GetDouble());

        Assert.AreEqual("S0207", Assert.ThrowsExactly<JsonataException>(() => evaluator.Validate(Encoding.UTF8.GetBytes("1 +"), "bad-key")).Code);
        Assert.IsFalse(CacheOf(evaluator).Contains("bad-key"));
    }

    private static System.Collections.IDictionary CacheOf(JsonataEvaluator evaluator)
    {
        FieldInfo field = typeof(JsonataEvaluator).GetField("cache", BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (System.Collections.IDictionary)field.GetValue(evaluator)!;
    }

    private static string FindRepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, "Jsonata-Test-Suite")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Could not find the repository root (Jsonata-Test-Suite).");
    }
}
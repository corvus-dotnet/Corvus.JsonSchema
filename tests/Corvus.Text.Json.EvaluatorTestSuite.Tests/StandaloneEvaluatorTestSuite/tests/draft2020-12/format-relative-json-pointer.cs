using System.Reflection;
using System.Threading.Tasks;
using Corvus.Text.Json;
using TestUtilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace StandaloneEvaluatorTestSuite.Draft202012.FormatRelativeJsonPointer;

[TestCategory("Draft202012")]
[TestClass]
public class SuiteValidationOfNonStringRelativeJsonPointerValues
{
    private static Fixture? s_fixture;

    [ClassInitialize]
    public static async Task ClassInit(TestContext _)
    {
        s_fixture = new Fixture();
        await s_fixture.InitializeAsync();
    }

    [ClassCleanup]
    public static void ClassCleanupMethod()
    {
        s_fixture = null;
    }

    [TestMethod]
    public void TestAllStringFormatsIgnoreIntegers()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("12");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestAllStringFormatsIgnoreFloats()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("13.7");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestAllStringFormatsIgnoreObjects()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("{}");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestAllStringFormatsIgnoreArrays()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("[]");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestAllStringFormatsIgnoreBooleans()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("false");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestAllStringFormatsIgnoreNulls()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("null");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    public class Fixture
    {
        public CompiledEvaluator Evaluator { get; private set; }

        public async Task InitializeAsync()
        {
            this.Evaluator = await TestEvaluatorHelper.GenerateEvaluatorForVirtualFileAsync(
                "tests/draft2020-12/format-relative-json-pointer.json",
                "{\n                \"format\": \"relative-json-pointer\"\n            }",
                "StandaloneEvaluatorTestSuite.Draft202012.FormatRelativeJsonPointer",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuiteRelativeJsonPointerFormat
{
    private static Fixture? s_fixture;

    [ClassInitialize]
    public static async Task ClassInit(TestContext _)
    {
        s_fixture = new Fixture();
        await s_fixture.InitializeAsync();
    }

    [ClassCleanup]
    public static void ClassCleanupMethod()
    {
        s_fixture = null;
    }

    [TestMethod]
    public void TestInvalidRelativeJsonPointerStringIsOnlyAnAnnotationByDefault()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"/foo/bar\"");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    public class Fixture
    {
        public CompiledEvaluator Evaluator { get; private set; }

        public async Task InitializeAsync()
        {
            this.Evaluator = await TestEvaluatorHelper.GenerateEvaluatorForVirtualFileAsync(
                "tests/draft2020-12/format-relative-json-pointer.json",
                "{\n                \"format\": \"relative-json-pointer\"\n            }",
                "StandaloneEvaluatorTestSuite.Draft202012.FormatRelativeJsonPointer",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuiteValidationOfRelativeJsonPointersRjp
{
    private static Fixture? s_fixture;

    [ClassInitialize]
    public static async Task ClassInit(TestContext _)
    {
        s_fixture = new Fixture();
        await s_fixture.InitializeAsync();
    }

    [ClassCleanup]
    public static void ClassCleanupMethod()
    {
        s_fixture = null;
    }

    [TestMethod]
    public void TestAValidUpwardsRjp()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"1\"");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestAValidDownwardsRjp()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"0/foo/bar\"");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestAValidUpAndThenDownRjpWithArrayIndex()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"2/0/baz/1/zip\"");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestAValidRjpTakingTheMemberOrIndexName()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"0#\"");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestAnInvalidRjpThatIsAValidJsonPointer()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"/foo/bar\"");
        Assert.IsFalse(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestAJsonPointerPartThatDoesNotStartWithASlashIsInvalid()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"1foo\"");
        Assert.IsFalse(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestNegativePrefix()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"-1/foo/bar\"");
        Assert.IsFalse(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestExplicitPositivePrefix()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"+1/foo/bar\"");
        Assert.IsFalse(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestNonAsciiDigitInThePrefixIsNotAllowed()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"١/foo\"");
        Assert.IsFalse(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestIsNotAValidJsonPointer()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"0##\"");
        Assert.IsFalse(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestZeroCannotBeFollowedByOtherDigitsPlusJsonPointer()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"01/a\"");
        Assert.IsFalse(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestZeroCannotBeFollowedByOtherDigitsPlusOctothorpe()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"01#\"");
        Assert.IsFalse(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestEmptyString()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"\"");
        Assert.IsFalse(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestMultiDigitIntegerPrefix()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"120/foo/bar\"");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestMultiDigitPrefixWithAZeroFollowedByAnotherDigit()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"100\"");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestTildeNotFollowedBy0Or1InTheJsonPointerPart()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"0/~2\"");
        Assert.IsFalse(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestUnescapedTildeAtTheEndOfTheJsonPointerPart()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"0/foo/bar~\"");
        Assert.IsFalse(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestOctothorpeFollowedByAJsonPointer()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"1#/foo/bar\"");
        Assert.IsFalse(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestEmptyReferenceTokensInTheJsonPointerPart()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"0//\"");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestValidEscapedSlash1InTheJsonPointerPart()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"0/a~1b\"");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestValidEscapedTilde0InTheJsonPointerPart()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"0/m~0n\"");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestMultipleEscapedCharactersInTheJsonPointerPart()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"0/~1~0~0~1~1\"");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestUsedAsAMemberNameInTheJsonPointerPart()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"1/foo/-\"");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestMultipleUnescapedTildesInTheJsonPointerPart()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"0/~~\"");
        Assert.IsFalse(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestUnicodeCharactersInTheJsonPointerPart()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"0/foo/bar/😎\"");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestControlCharactersInTheJsonPointerPart()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"0/foo\\u0000bar\\n\\tbaz\"");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestPercentSignInTheJsonPointerPart()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"0/c%d\"");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestSpaceAsAReferenceTokenInTheJsonPointerPart()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"0/ \"");
        Assert.IsTrue(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    [TestMethod]
    public void TestTrailingNewlineAfterTheNonNegativeInteger()
    {
        using var doc = ParsedJsonDocument<JsonElement>.Parse("\"1\\n\"");
        Assert.IsFalse(s_fixture!.Evaluator.Evaluate(doc.RootElement));
    }

    public class Fixture
    {
        public CompiledEvaluator Evaluator { get; private set; }

        public async Task InitializeAsync()
        {
            this.Evaluator = await TestEvaluatorHelper.GenerateEvaluatorForVirtualFileAsync(
                "tests/draft2020-12/format-relative-json-pointer.json",
                "{\n                \"format\": \"relative-json-pointer\"\n            }",
                "StandaloneEvaluatorTestSuite.Draft202012.FormatRelativeJsonPointer",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: true,
                Assembly.GetExecutingAssembly());
        }
    }
}

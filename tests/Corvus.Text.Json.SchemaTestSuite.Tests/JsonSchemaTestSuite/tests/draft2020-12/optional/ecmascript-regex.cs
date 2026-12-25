using System.Reflection;
using System.Threading.Tasks;
using TestUtilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex;

[TestCategory("Draft202012")]
[TestClass]
public class SuiteEcma262RegexDoesNotMatchTrailingNewline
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
    public void TestMatchesInPythonButNotInEcma262()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"abc\\n\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestMatches()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"abc\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"type\": \"string\",\n                \"pattern\": \"^abc$\"\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuiteEcma262RegexDoesNotMatchLineTerminators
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
    public void TestAnyOtherCharacterMatches()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"a\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestLineFeedDoesNotMatch()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\n\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestCarriageReturnDoesNotMatch()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\r\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestLineSeparatorDoesNotMatch()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u2028\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestParagraphSeparatorDoesNotMatch()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u2029\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"type\": \"string\",\n                \"pattern\": \"^.$\"\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuiteEcma262RegexConvertsTToHorizontalTab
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
    public void TestDoesNotMatch()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\\\t\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestMatches()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u0009\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"type\": \"string\",\n                \"pattern\": \"^\\\\t$\"\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuiteEcma262RegexEscapesControlCodesWithCAndUpperLetter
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
    public void TestDoesNotMatch()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\\\cC\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestMatches()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u0003\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"type\": \"string\",\n                \"pattern\": \"^\\\\cC$\"\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuiteEcma262RegexEscapesControlCodesWithCAndLowerLetter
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
    public void TestDoesNotMatch()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\\\cc\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestMatches()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u0003\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"type\": \"string\",\n                \"pattern\": \"^\\\\cc$\"\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuiteEcma262DMatchesAsciiDigitsOnly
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
    public void TestAsciiZeroMatches()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"0\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestNkoDigitZeroDoesNotMatchUnlikeEGPython()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"߀\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestNkoDigitZeroAsUEscapeDoesNotMatch()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u07c0\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"type\": \"string\",\n                \"pattern\": \"^\\\\d$\"\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuiteEcma262DMatchesEverythingButAsciiDigits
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
    public void TestAsciiZeroDoesNotMatch()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"0\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestNkoDigitZeroMatchesUnlikeEGPython()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"߀\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestNkoDigitZeroAsUEscapeMatches()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u07c0\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"type\": \"string\",\n                \"pattern\": \"^\\\\D$\"\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuiteEcma262WMatchesAsciiLettersOnly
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
    public void TestAsciiAMatches()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"a\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestLatin1EAcuteDoesNotMatchUnlikeEGPython()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"é\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"type\": \"string\",\n                \"pattern\": \"^\\\\w$\"\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuiteEcma262WMatchesEverythingButAsciiLetters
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
    public void TestAsciiADoesNotMatch()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"a\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestLatin1EAcuteMatchesUnlikeEGPython()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"é\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"type\": \"string\",\n                \"pattern\": \"^\\\\W$\"\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuiteEcma262SMatchesWhitespace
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
    public void TestAsciiSpaceMatches()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\" \"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestCharacterTabulationMatches()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\t\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestLineTabulationMatches()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u000b\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestFormFeedMatches()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u000c\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestLatin1NonBreakingSpaceMatches()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u00a0\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestZeroWidthWhitespaceMatches()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\ufeff\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestLineFeedMatchesLineTerminator()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u000a\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestParagraphSeparatorMatchesLineTerminator()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u2029\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestEmSpaceMatchesSpaceSeparator()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u2003\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestNonWhitespaceControlDoesNotMatch()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u0001\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestNonWhitespaceDoesNotMatch()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u2013\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"type\": \"string\",\n                \"pattern\": \"^\\\\s$\"\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuiteEcma262SMatchesEverythingButWhitespace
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
    public void TestAsciiSpaceDoesNotMatch()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\" \"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestCharacterTabulationDoesNotMatch()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\t\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestLineTabulationDoesNotMatch()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u000b\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestFormFeedDoesNotMatch()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u000c\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestLatin1NonBreakingSpaceDoesNotMatch()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u00a0\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestZeroWidthWhitespaceDoesNotMatch()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\ufeff\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestLineFeedDoesNotMatchLineTerminator()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u000a\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestParagraphSeparatorDoesNotMatchLineTerminator()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u2029\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestEmSpaceDoesNotMatchSpaceSeparator()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u2003\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestNonWhitespaceControlMatches()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u0001\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestNonWhitespaceMatches()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"\\u2013\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"type\": \"string\",\n                \"pattern\": \"^\\\\S$\"\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuitePatternsAlwaysUseUnicodeSemanticsWithPattern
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
    public void TestAsciiCharacterInJsonString()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"Les hivers de mon enfance etaient des saisons longues, longues. Nous vivions en trois lieux: l'ecole, l'eglise et la patinoire; mais la vraie vie etait sur la patinoire.\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestLiteralUnicodeCharacterInJsonString()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"Les hivers de mon enfance étaient des saisons longues, longues. Nous vivions en trois lieux: l'école, l'église et la patinoire; mais la vraie vie était sur la patinoire.\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestUnicodeCharacterInHexFormatInString()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"Les hivers de mon enfance étaient des saisons longues, longues. Nous vivions en trois lieux: l'\\u00e9cole, l'église et la patinoire; mais la vraie vie était sur la patinoire.\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestUnicodeMatchingIsCaseSensitive()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"LES HIVERS DE MON ENFANCE ÉTAIENT DES SAISONS LONGUES, LONGUES. NOUS VIVIONS EN TROIS LIEUX: L'ÉCOLE, L'ÉGLISE ET LA PATINOIRE; MAIS LA VRAIE VIE ÉTAIT SUR LA PATINOIRE.\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"pattern\": \"\\\\p{Letter}cole\"\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuiteWInPatternsMatchesAZaZ09NotUnicodeLetters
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
    public void TestAsciiCharacterInJsonString()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"Les hivers de mon enfance etaient des saisons longues, longues. Nous vivions en trois lieux: l'ecole, l'eglise et la patinoire; mais la vraie vie etait sur la patinoire.\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestLiteralUnicodeCharacterInJsonString()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"Les hivers de mon enfance étaient des saisons longues, longues. Nous vivions en trois lieux: l'école, l'église et la patinoire; mais la vraie vie était sur la patinoire.\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestUnicodeCharacterInHexFormatInString()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"Les hivers de mon enfance étaient des saisons longues, longues. Nous vivions en trois lieux: l'\\u00e9cole, l'église et la patinoire; mais la vraie vie était sur la patinoire.\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestUnicodeMatchingIsCaseSensitive()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"LES HIVERS DE MON ENFANCE ÉTAIENT DES SAISONS LONGUES, LONGUES. NOUS VIVIONS EN TROIS LIEUX: L'ÉCOLE, L'ÉGLISE ET LA PATINOIRE; MAIS LA VRAIE VIE ÉTAIT SUR LA PATINOIRE.\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"pattern\": \"\\\\wcole\"\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuitePatternWithAsciiRanges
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
    public void TestLiteralUnicodeCharacterInJsonString()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"Les hivers de mon enfance étaient des saisons longues, longues. Nous vivions en trois lieux: l'école, l'église et la patinoire; mais la vraie vie était sur la patinoire.\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestUnicodeCharacterInHexFormatInString()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"Les hivers de mon enfance étaient des saisons longues, longues. Nous vivions en trois lieux: l'\\u00e9cole, l'église et la patinoire; mais la vraie vie était sur la patinoire.\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestAsciiCharactersMatch()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"Les hivers de mon enfance etaient des saisons longues, longues. Nous vivions en trois lieux: l'ecole, l'eglise et la patinoire; mais la vraie vie etait sur la patinoire.\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"pattern\": \"[a-z]cole\"\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuiteDInPatternMatches09NotUnicodeDigits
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
    public void TestAsciiDigits()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"42\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestAsciiNonDigits()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"-%#\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestNonAsciiDigitsBengaliDigitFourBengaliDigitTwo()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"৪২\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"pattern\": \"^\\\\d+$\"\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuitePatternWithNonAsciiDigits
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
    public void TestAsciiDigits()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"42\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestAsciiNonDigits()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"-%#\"");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestNonAsciiDigitsBengaliDigitFourBengaliDigitTwo()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("\"৪২\"");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"pattern\": \"^\\\\p{digit}+$\"\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuitePatternsAlwaysUseUnicodeSemanticsWithPatternProperties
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
    public void TestAsciiCharacterInJsonString()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("{ \"l'ecole\": \"pas de vraie vie\" }");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestLiteralUnicodeCharacterInJsonString()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("{ \"l'école\": \"pas de vraie vie\" }");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestUnicodeCharacterInHexFormatInString()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("{ \"l'\\u00e9cole\": \"pas de vraie vie\" }");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestUnicodeMatchingIsCaseSensitive()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("{ \"L'ÉCOLE\": \"PAS DE VRAIE VIE\" }");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"type\": \"object\",\n                \"patternProperties\": {\n                    \"\\\\p{Letter}cole\": {}\n                },\n                \"additionalProperties\": false\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuiteWInPatternPropertiesMatchesAZaZ09NotUnicodeLetters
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
    public void TestAsciiCharacterInJsonString()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("{ \"l'ecole\": \"pas de vraie vie\" }");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestLiteralUnicodeCharacterInJsonString()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("{ \"l'école\": \"pas de vraie vie\" }");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestUnicodeCharacterInHexFormatInString()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("{ \"l'\\u00e9cole\": \"pas de vraie vie\" }");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestUnicodeMatchingIsCaseSensitive()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("{ \"L'ÉCOLE\": \"PAS DE VRAIE VIE\" }");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"type\": \"object\",\n                \"patternProperties\": {\n                    \"\\\\wcole\": {}\n                },\n                \"additionalProperties\": false\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuitePatternPropertiesWithAsciiRanges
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
    public void TestLiteralUnicodeCharacterInJsonString()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("{ \"l'école\": \"pas de vraie vie\" }");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestUnicodeCharacterInHexFormatInString()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("{ \"l'\\u00e9cole\": \"pas de vraie vie\" }");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestAsciiCharactersMatch()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("{ \"l'ecole\": \"pas de vraie vie\" }");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"type\": \"object\",\n                \"patternProperties\": {\n                    \"[a-z]cole\": {}\n                },\n                \"additionalProperties\": false\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuiteDInPatternPropertiesMatches09NotUnicodeDigits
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
    public void TestAsciiDigits()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("{ \"42\": \"life, the universe, and everything\" }");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestAsciiNonDigits()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("{ \"-%#\": \"spending the year dead for tax reasons\" }");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestNonAsciiDigitsBengaliDigitFourBengaliDigitTwo()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("{ \"৪২\": \"khajit has wares if you have coin\" }");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"type\": \"object\",\n                \"patternProperties\": {\n                    \"^\\\\d+$\": {}\n                },\n                \"additionalProperties\": false\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

[TestCategory("Draft202012")]
[TestClass]
public class SuitePatternPropertiesWithNonAsciiDigits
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
    public void TestAsciiDigits()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("{ \"42\": \"life, the universe, and everything\" }");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestAsciiNonDigits()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("{ \"-%#\": \"spending the year dead for tax reasons\" }");
        Assert.IsFalse(dynamicInstance.EvaluateSchema());
    }

    [TestMethod]
    public void TestNonAsciiDigitsBengaliDigitFourBengaliDigitTwo()
    {
        var dynamicInstance = s_fixture!.DynamicJsonType.ParseInstance("{ \"৪২\": \"khajit has wares if you have coin\" }");
        Assert.IsTrue(dynamicInstance.EvaluateSchema());
    }

    public class Fixture
    {
        public DynamicJsonType DynamicJsonType { get; private set; }

        public async Task InitializeAsync()
        {
            this.DynamicJsonType = await TestJsonSchemaCodeGenerator.GenerateTypeForVirtualFile(
                "tests/draft2020-12/optional/ecmascript-regex.json",
                "{\n                \"type\": \"object\",\n                \"patternProperties\": {\n                    \"^\\\\p{digit}+$\": {}\n                },\n                \"additionalProperties\": false\n            }",
                "JsonSchemaTestSuite.Draft202012.Optional.EcmascriptRegex",
                "../../../../../JSON-Schema-Test-Suite/validation/tests",
                "https://json-schema.org/draft/2020-12/schema",
                validateFormat: false,
                optionalAsNullable: false,
                useImplicitOperatorString: false,
                addExplicitUsings: false,
                Assembly.GetExecutingAssembly());
        }
    }
}

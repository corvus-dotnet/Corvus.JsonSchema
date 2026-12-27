// <copyright file="SchemaNode.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
#if !STJ
using Corvus.Text.Json.Internal;
using EcmaRegex = Corvus.Ecma262.RegularExpressions.Regex;
using EcmaRegexEdition = Corvus.Ecma262.RegularExpressions.RegexEdition;
using EcmaRegexFlags = Corvus.Ecma262.RegularExpressions.RegexFlags;
using EcmaRegexUnicodeVersion = Corvus.Ecma262.RegularExpressions.RegexUnicodeVersion;
#else
// The source generator's build reads patterns with Corvus.Regex.Ecma262's own reader, compiled into it from the
// library's source package, so that it accepts and refuses what the library does.
using EcmaRegexEdition = Corvus.Ecma262.RegularExpressions.CodeGeneration.RegexEdition;
using EcmaRegexEmitter = Corvus.Ecma262.RegularExpressions.CodeGeneration.RegexEmitter;
using EcmaRegexFlags = Corvus.Ecma262.RegularExpressions.CodeGeneration.RegexFlags;
using EcmaRegexUnicodeVersion = Corvus.Ecma262.RegularExpressions.CodeGeneration.RegexUnicodeVersion;
#endif

namespace Corvus.Text.Json.RuntimeEvaluator.Compilation;

/// <summary>
/// Bit mask of JSON types accepted by <c>type</c>.
/// </summary>
[Flags]
internal enum TypeMask : byte
{
    None = 0,
    Null = 1,
    Boolean = 2,
    Object = 4,
    Array = 8,
    Number = 16,
    String = 32,
    Integer = 64,
}

/// <summary>
/// Well-known string formats.
/// </summary>
internal enum FormatKind : byte
{
    None,
    Unknown,
    Date,
    DateTime,
    Time,
    Duration,
    Email,
    IdnEmail,
    Hostname,
    IdnHostname,
    Ipv4,
    Ipv6,
    Uri,
    UriReference,
    Iri,
    IriReference,
    Uuid,
    UriTemplate,
    JsonPointer,
    RelativeJsonPointer,
    Regex,

    // Numeric formats (Corvus extensions) follow; see IsNumeric. Keep Byte first.
    Byte,
    UInt16,
    UInt32,
    UInt64,
    UInt128,
    SByte,
    Int16,
    Int32,
    Int64,
    Int128,
    Half,
    Single,
    Double,
    Decimal,
}

/// <summary>Helpers over <see cref="FormatKind"/>.</summary>
internal static class FormatKinds
{
    /// <summary>Gets a value indicating whether the format applies to numbers rather than strings.</summary>
    public static bool IsNumeric(FormatKind kind) => kind >= FormatKind.Byte;
}

/// <summary>
/// Content keyword handling.
/// </summary>
internal enum ContentKind : byte
{
    None,
    Base64,
    Json,
    Base64Json,
}

/// <summary>
/// A normalized decimal number constant.
/// </summary>
internal sealed class NumberValue
{
    public NumberValue(ReadOnlySpan<byte> raw)
    {
#if STJ
        // The generator build only carries the text into the image; the normalized form is rebuilt on load.
        this.Integral = [];
        this.Fractional = [];
#else
        JsonElementHelpers.ParseNumber(raw, out bool isNegative, out ReadOnlySpan<byte> integral, out ReadOnlySpan<byte> fractional, out int exponent);
        this.IsNegative = isNegative;
        this.Integral = integral.ToArray();
        this.Fractional = fractional.ToArray();
        this.Exponent = exponent;
#endif
        this.Text = System.Text.Encoding.UTF8.GetString(raw);
        if (raw.IndexOfAny((byte)'.', (byte)'e', (byte)'E') < 0 && raw.Length <= 18 && long.TryParse(this.Text, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out long l))
        {
            this.AsLong = l;
        }
    }

    public bool IsNegative { get; }

    /// <summary>When the constant is a plain integer that fits in a long, its value; otherwise null.</summary>
    public long? AsLong { get; private set; }

    public byte[] Integral { get; }

    public byte[] Fractional { get; }

    public int Exponent { get; }

    public string Text { get; }

#if !STJ
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int CompareTo(bool isNegative, ReadOnlySpan<byte> integral, ReadOnlySpan<byte> fractional, int exponent)
    {
        // Returns the sign of (instance - this).
        return JsonElementHelpers.CompareNormalizedJsonNumbers(isNegative, integral, fractional, exponent, this.IsNegative, this.Integral, this.Fractional, this.Exponent);
    }
#endif
}

/// <summary>
/// A normalized <c>multipleOf</c> divisor.
/// </summary>
internal sealed class DivisorValue
{
    public DivisorValue(ReadOnlySpan<byte> raw)
    {
        this.Text = System.Text.Encoding.UTF8.GetString(raw);
#if STJ
        // The generator build only carries the text into the image; the normalized form is rebuilt on load.
        return;
#else
        if (raw.IndexOfAny((byte)'.', (byte)'e', (byte)'E') < 0 && raw.Length <= 18 && System.Buffers.Text.Utf8Parser.TryParse(raw, out long l, out int consumed) && consumed == raw.Length && l > 0)
        {
            this.AsLong = l;
        }

        JsonElementHelpers.ParseNumber(raw, out _, out ReadOnlySpan<byte> integral, out ReadOnlySpan<byte> fractional, out int exponent);
        this.Exponent = exponent;
        Span<byte> digits = stackalloc byte[integral.Length + fractional.Length];
        integral.CopyTo(digits);
        fractional.CopyTo(digits[integral.Length..]);
        if (digits.Length == 0)
        {
            this.Small = 0;
            return;
        }

        if (digits.Length <= 19 && ulong.TryParse(System.Text.Encoding.ASCII.GetString(digits), NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong small))
        {
            this.Small = small;
        }
        else
        {
            this.IsBig = true;
            this.Big = BigInteger.Parse(System.Text.Encoding.ASCII.GetString(digits));
        }
#endif
    }

    public bool IsBig { get; }

    /// <summary>When the divisor is a plain positive integer that fits in a long, its value; otherwise null.</summary>
    public long? AsLong { get; }

    public ulong Small { get; }

    public BigInteger Big { get; }

    public int Exponent { get; }

    public string Text { get; }

#if !STJ
    public bool IsMultiple(ReadOnlySpan<byte> integral, ReadOnlySpan<byte> fractional, int exponent)
    {
        return this.IsBig
            ? JsonElementHelpers.IsMultipleOf(integral, fractional, exponent, this.Big, this.Exponent)
            : JsonElementHelpers.IsMultipleOf(integral, fractional, exponent, this.Small, this.Exponent);
    }
#endif
}

/// <summary>
/// A compiled regular expression with fast paths for common shapes.
/// </summary>
internal sealed class PatternMatcher
{
    /// <summary>
    /// The most patterns whose translation and regular expressions are kept for the life of the process: 4,096.
    /// </summary>
    internal const int MaxCachedPatterns = 4096;

    /// <summary>
    /// The most characters, of patterns and of their translations together, that are kept for the life of the
    /// process: 1,048,576. A pattern or a translation longer than
    /// <c>EcmaRegexTranslator.LongestCompiledTranslation</c> is not kept at all, so that one large pattern does not
    /// empty the caches of the small ones.
    /// </summary>
    internal const long MaxCachedCharacters = 1024 * 1024;

    /// <summary>The longest pattern whose compilation is kept for the life of the process: 32,768 characters.</summary>
    private const int LongestKeptPattern = 32_768;

    // The most alternatives for which a matcher of the evaluator's own beats Corvus.Regex.Ecma262, measured pattern by
    // pattern over the jsonschema-benchmark corpora: a sequence of atoms with one or two alternatives is faster as a
    // shape (1.5 and 1.0 times the library's speed, geometric means), with three or more slower (0.8 at three, 0.2 at
    // seven); four literals were faster as a shape, ten slower.
    private const int MostSequences = 2;
    private const int MostLiterals = 4;

#if STJ
    private static readonly bool ForceInterpretedRegex = false;
#else
    private static readonly bool ForceInterpretedRegex = Environment.GetEnvironmentVariable("CORVUS_RT_REGEX_INTERPRETED") == "1";
#endif

    // Regex instances are immutable and thread-safe, so identical patterns are shared process-wide: repeated patterns
    // (metaschemas, many evaluators of similar schemas) compile once.
    //
    // The keys and values of both caches are classes, so the dictionaries run the framework's shared code for
    // reference types, which ReadyToRun has compiled. With a tuple of value types each method of the dictionary is
    // compiled by the JIT when it is first used, which cost some 6 ms when the first schema with a pattern was
    // compiled.
#if STJ
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<RegexKey, Regex> RegexCache = new();
#endif

    // The translation of each pattern seen, or why it is not a valid ECMA-262 pattern, or that it is over a limit of
    // size. A pattern is read once per process, when the first schema that holds it is compiled.
    //
    // Both caches are bounded, as a schema may come from outside and a process may compile schemas for as long as it
    // runs: when they hold more than MaxCachedPatterns patterns or MaxCachedCharacters characters they are emptied,
    // and a pattern met again is read again. What an evaluator holds is its own and is not affected.
#if STJ
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Translation> TranslationCache = new();
#else
    // Each pattern compiled, with the edition, the version of Unicode and the timeout it was compiled with: its
    // regular expression, or why it is not a valid ECMA-262 pattern, or that it is over a limit of size. A pattern is
    // compiled once per process for each of those, when the first schema that holds it is compiled. Bounded as the
    // translation cache was, and for the same reason.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<CompiledKey, CompiledPattern> CompiledCache = new();
#endif
    private static long cachedCharacters;

    // A regular expression of .NET's: one a program generated by an earlier version supplies through
    // JsonSchemaEvaluatorOptions.RegexProvider, used as it was then (and, in the source generator, the translation).
    private readonly Regex? regex;
#if !STJ
    // The ECMA-262 regular expression the pattern is matched with.
    private readonly EcmaRegex? ecmaRegex;
#endif
    private readonly byte[]? prefix;
    private readonly int min;
    private readonly int max;
    private readonly ClassAtom[]? atoms;
    private readonly PatternSequence[]? sequences;
    private readonly byte[][]? literals;
    private readonly LiteralAnchor[]? anchors;
    private readonly Kind kind;

    private PatternMatcher(Kind kind, string source, Regex? regex, byte[]? prefix, int min, int max, ClassAtom[]? atoms = null, byte[][]? literals = null, LiteralAnchor[]? anchors = null, PatternSequence[]? sequences = null)
    {
        this.anchors = anchors;
        this.sequences = sequences;
        this.kind = kind;
        this.Source = source;
        this.regex = regex;
        this.prefix = prefix;
        this.min = min;
        this.max = max;
        this.atoms = atoms;
        this.literals = literals;
    }

#if !STJ
    private PatternMatcher(string source, EcmaRegex ecmaRegex)
        : this(Kind.Regex, source, null, null, 0, 0)
    {
        this.ecmaRegex = ecmaRegex;
    }

#endif
    private enum LiteralAnchor : byte
    {
        None,
        Start,
        End,
        Both,
    }

    private enum Kind : byte
    {
        Noop,
        NonEmpty,
        Prefix,
        Range,
        Sequences,
        ExcludedClassWithWord,
        Literals,
        AnchoredLiterals,
        Regex,
    }

    public string Source { get; }

    /// <summary>Gets a value indicating whether matching uses a <see cref="Regex"/> (as opposed to a prefix, range or trivial test).</summary>
    public bool UsesRegex => this.kind == Kind.Regex;

    /// <summary>Gets a value indicating whether matching uses a <see cref="Regex"/> that .NET compiles.</summary>
    public bool UsesCompiledRegex => this.regex is Regex r && (r.Options & RegexOptions.Compiled) != 0;

#if !STJ
    /// <summary>Gets the ECMA-262 regular expression the pattern is matched with, if it has one.</summary>
    internal EcmaRegex? EcmaExpression => this.ecmaRegex;
#endif

    /// <summary>Gets a value indicating whether every string matches (the test can be skipped).</summary>
    public bool MatchesEverything => this.kind == Kind.Noop;

    /// <summary>Creates a matcher for a pattern of a draft 2020-12 schema.</summary>
    /// <param name="ecmaPattern">The pattern as written in the schema.</param>
    /// <param name="options">The options.</param>
    /// <returns>The matcher.</returns>
    public static PatternMatcher Create(string ecmaPattern, JsonSchemaEvaluatorOptions options) => Create(ecmaPattern, options, JsonSchemaDialect.Draft202012);

    /// <summary>
    /// Creates a matcher for a pattern, consulting <see cref="JsonSchemaEvaluatorOptions.RegexProvider"/> and
    /// <see cref="JsonSchemaEvaluatorOptions.EcmaRegexProvider"/> (with the given pattern-table index) before using a
    /// regular expression it compiles itself, for patterns that need one.
    /// </summary>
    /// <param name="ecmaPattern">The pattern as written in the schema.</param>
    /// <param name="options">The options.</param>
    /// <param name="dialect">The dialect of the schema that holds the pattern, which decides the edition of the
    /// grammar it is read with, unless <see cref="JsonSchemaEvaluatorOptions.RegexEdition"/> does.</param>
    /// <param name="patternIndex">The pattern's position in the program image's pattern table, or -1.</param>
    /// <returns>The matcher.</returns>
    public static PatternMatcher Create(string ecmaPattern, JsonSchemaEvaluatorOptions options, JsonSchemaDialect dialect, int patternIndex = -1)
    {
        switch (ecmaPattern)
        {
            // An unanchored .* matches the empty string anywhere, but ECMA-262's '.' excludes line terminators, so the
            // anchored forms are line-length ranges and an unanchored .+ needs one character that is not a terminator.
            case ".*":
            case "(.*)":
            case "[\\s\\S]*":
            case "^[\\s\\S]*$":
                return new PatternMatcher(Kind.Noop, ecmaPattern, null, null, 0, 0);
            case "^.*$":
            case "^(.*)$":
                return new PatternMatcher(Kind.Range, ecmaPattern, null, null, 0, int.MaxValue);
            case ".+":
            case "(.+)":
            case ".":
                return new PatternMatcher(Kind.NonEmpty, ecmaPattern, null, null, 0, 0);
            case "^.+$":
            case "^(.+)$":
                return new PatternMatcher(Kind.Range, ecmaPattern, null, null, 1, int.MaxValue);
        }

        // A pattern that is not a valid ECMA-262 regular expression is refused here, when the schema is compiled,
        // whichever matcher would have taken it. So is a pattern over a limit of size, with its own message: it is
        // too large, and it is not reported as a pattern that is not valid.
#if STJ
        // Valid as the library reads it: with the u flag, or failing that with none, in the edition and version of
        // Unicode the runtime evaluator reads it with.
        EcmaRegexEdition edition = EditionFor(options, dialect);
        EcmaRegexUnicodeVersion version = options.RegexUnicodeVersion ?? EcmaRegexUnicodeVersion.Default;
        bool unicode = EcmaRegexEmitter.TryValidate(ecmaPattern, EcmaRegexFlags.Unicode, edition, version, out string? error, out bool tooLarge);
        if (!unicode && (tooLarge || !EcmaRegexEmitter.TryValidate(ecmaPattern, EcmaRegexFlags.None, edition, version, out error, out tooLarge)))
        {
            throw new JsonSchemaCompilationException(tooLarge
                ? $"The pattern '{(ecmaPattern.Length > 64 ? ecmaPattern.Substring(0, 64) + "..." : ecmaPattern)}' is too large. {error}"
                : $"The pattern '{ecmaPattern}' is not a valid ECMA-262 regular expression. {error}");
        }

        // The .NET expression this build matches with (it compiles programs, and matches only in its tests), or null
        // for a pattern the translation does not express.
        string? translation = Translated(ecmaPattern).Translated;

        // A pattern that only the grammar with no u flag accepts is matched by UTF-16 code unit, and the matchers here
        // match by code point. They give the same answers unless the pattern can tell a character beyond the Basic
        // Multilingual Plane from two characters (see EcmaRegexCodeUnits.CanChangeTheAnswer).
        if (!unicode && EcmaRegexCodeUnits.CanChangeTheAnswer(ecmaPattern))
        {
            return CreateRegex(ecmaPattern, translation, options, patternIndex);
        }
#else
        CompiledPattern compiled = Compiled(ecmaPattern, EditionFor(options, dialect), options.RegexUnicodeVersion ?? EcmaRegexUnicodeVersion.Default, options.RegexMatchTimeout);
        if (compiled.Regex is not EcmaRegex translation)
        {
            throw new JsonSchemaCompilationException(compiled.Error!);
        }

        // A pattern that only the grammar with no u flag accepts is matched by UTF-16 code unit, and the matchers here
        // match by code point. They give the same answers unless the pattern can tell a character beyond the Basic
        // Multilingual Plane from two characters (see EcmaRegexCodeUnits.CanChangeTheAnswer).
        if ((translation.Flags & EcmaRegexFlags.Unicode) == 0 && EcmaRegexCodeUnits.CanChangeTheAnswer(ecmaPattern))
        {
            return CreateRegex(ecmaPattern, translation, options, patternIndex);
        }
#endif

        if (TryParsePrefix(ecmaPattern, out string? prefix))
        {
            return new PatternMatcher(Kind.Prefix, ecmaPattern, null, System.Text.Encoding.UTF8.GetBytes(prefix!), 0, 0);
        }

        if (TryParseRange(ecmaPattern, out int min, out int max))
        {
            return new PatternMatcher(Kind.Range, ecmaPattern, null, null, min, max);
        }

        if (TryParseLiterals(ecmaPattern, out byte[][]? literals) && KeepsShape(literals!.Length, MostLiterals))
        {
            return new PatternMatcher(Kind.Literals, ecmaPattern, null, null, 0, 0, literals: literals);
        }

        if (TryParseAnchoredLiterals(ecmaPattern, out literals, out LiteralAnchor[]? anchors))
        {
            return new PatternMatcher(Kind.AnchoredLiterals, ecmaPattern, null, null, 0, 0, literals: literals, anchors: anchors);
        }

        if (TryParseExcludedClassWithWord(ecmaPattern, out ClassAtom[]? excluded))
        {
            return new PatternMatcher(Kind.ExcludedClassWithWord, ecmaPattern, null, null, 0, 0, atoms: excluded);
        }

        // A separated list is matched faster by Corvus.Regex.Ecma262 (seven of the nine in the jsonschema-benchmark
        // corpora, by 5 to 36%), so it is left to the library. The source generator's build decides as the library's
        // does, so that the patterns it finds need a regular expression are the ones the runtime evaluator compiles
        // (see JsonSchemaEvaluator.GetProgramRegularExpressions).
        if (TryParseSeparatedList(ecmaPattern, out _))
        {
            return CreateRegex(ecmaPattern, translation, options, patternIndex);
        }

        if (TryParseSequences(ecmaPattern, out PatternSequence[]? sequences) && KeepsShape(sequences.Length, MostSequences))
        {
            return new PatternMatcher(Kind.Sequences, ecmaPattern, null, null, 0, 0, sequences: sequences);
        }

        return CreateRegex(ecmaPattern, translation, options, patternIndex);
    }

    /// <summary>
    /// Whether a matcher of the evaluator's own that tries <paramref name="alternatives"/> alternatives one after
    /// another is kept rather than the pattern being matched by Corvus.Regex.Ecma262, whose automaton costs much the
    /// same however many alternatives there are.
    /// </summary>
    /// <param name="alternatives">The number of alternatives.</param>
    /// <param name="most">The most alternatives for which the shape is faster.</param>
    /// <returns><see langword="true"/> when the shape is kept.</returns>
    private static bool KeepsShape(int alternatives, int most) => alternatives <= most;

    /// <summary>
    /// The edition of the grammar a pattern of a dialect is read with: <see cref="JsonSchemaEvaluatorOptions.RegexEdition"/>,
    /// or by default ECMAScript 2020 for draft 2019-09 and draft 2020-12, which cite it, and today's for the others.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <param name="dialect">The dialect.</param>
    /// <returns>The edition.</returns>
    internal static EcmaRegexEdition EditionFor(JsonSchemaEvaluatorOptions options, JsonSchemaDialect dialect)
    {
        return options.RegexEdition
            ?? (dialect is JsonSchemaDialect.Draft201909 or JsonSchemaDialect.Draft202012 ? EcmaRegexEdition.Es2020 : EcmaRegexEdition.Current);
    }

#if STJ
    /// <summary>Gets the number of patterns whose translation is kept, for the tests of the bound on it.</summary>
    internal static int CachedPatternCount => TranslationCache.Count;
#else
    /// <summary>Gets the number of patterns whose compilation is kept, for the tests of the bound on it.</summary>
    internal static int CachedPatternCount => CompiledCache.Count;

    /// <summary>
    /// A pattern compiled, from <see cref="CompiledCache"/> when it has been compiled with the same edition, version
    /// of Unicode and timeout. A pattern that is not valid or is too large is kept too, with its error, as it is as
    /// likely to be met again.
    /// </summary>
    private static CompiledPattern Compiled(string ecmaPattern, EcmaRegexEdition edition, EcmaRegexUnicodeVersion unicodeVersion, TimeSpan timeout)
    {
        var key = new CompiledKey(ecmaPattern, edition, unicodeVersion, timeout);
        if (CompiledCache.TryGetValue(key, out CompiledPattern? known))
        {
            return known;
        }

        CompiledPattern compiled = Compile(ecmaPattern, edition, unicodeVersion, timeout);
        if (ecmaPattern.Length <= LongestKeptPattern && CompiledCache.TryAdd(key, compiled))
        {
            NoteKept(ecmaPattern.Length);
        }

        return compiled;
    }

    /// <summary>
    /// Compiles a pattern with the grammar of the <c>u</c> flag, or failing that with the grammar of no flag (Annex B),
    /// as JavaScript's <c>RegExp</c> would be constructed without it. A pattern over a limit of size in either is too
    /// large, and is not reported as not valid.
    /// </summary>
    private static CompiledPattern Compile(string ecmaPattern, EcmaRegexEdition edition, EcmaRegexUnicodeVersion unicodeVersion, TimeSpan timeout)
    {
        try
        {
            return new CompiledPattern(new EcmaRegex(ecmaPattern, EcmaRegexFlags.Unicode, timeout, edition, unicodeVersion), null);
        }
        catch (Corvus.Ecma262.RegularExpressions.RegexPatternTooLargeException tooLarge)
        {
            return new CompiledPattern(null, TooLargeMessage(ecmaPattern, tooLarge.Message));
        }
        catch (Corvus.Ecma262.RegularExpressions.RegexParseException notUnicode)
        {
            try
            {
                return new CompiledPattern(new EcmaRegex(ecmaPattern, EcmaRegexFlags.None, timeout, edition, unicodeVersion), null);
            }
            catch (Corvus.Ecma262.RegularExpressions.RegexPatternTooLargeException tooLarge)
            {
                return new CompiledPattern(null, TooLargeMessage(ecmaPattern, tooLarge.Message));
            }
            catch (Corvus.Ecma262.RegularExpressions.RegexParseException)
            {
                string reason = notUnicode.Message.EndsWith(".", StringComparison.Ordinal) ? notUnicode.Message : notUnicode.Message + ".";
                return new CompiledPattern(null, $"The pattern '{ecmaPattern}' is not a valid ECMA-262 regular expression. {reason}");
            }
        }
    }

    /// <summary>The message of a pattern over a limit of size, with the start of a pattern that may be megabytes long.</summary>
    private static string TooLargeMessage(string ecmaPattern, string limit)
    {
        const int Shown = 120;
        string shown = ecmaPattern.Length <= Shown
            ? "'" + ecmaPattern + "'"
            : "'" + ecmaPattern.Substring(0, Shown) + "...' (" + ecmaPattern.Length.ToString("N0", CultureInfo.InvariantCulture) + " characters)";
        return "The pattern " + shown + " is too large to compile as an ECMA-262 regular expression. " + limit;
    }
#endif

#if STJ
    /// <summary>
    /// The translation of a pattern, from <see cref="TranslationCache"/> when the pattern has been seen. A pattern
    /// that is not valid or is too large is kept too, with its error, as it is as likely to be met again.
    /// </summary>
    private static Translation Translated(string ecmaPattern)
    {
        if (TranslationCache.TryGetValue(ecmaPattern, out Translation? known))
        {
            return known;
        }

        Translation translated = Translate(ecmaPattern);
        if (IsKept(ecmaPattern, translated.Translated) && TranslationCache.TryAdd(ecmaPattern, translated))
        {
            NoteKept(ecmaPattern.Length + (translated.Translated?.Length ?? 0));
        }

        return translated;
    }

    /// <summary>Whether a pattern and its translation are small enough to be kept for the life of the process.</summary>
    private static bool IsKept(string ecmaPattern, string? translated)
    {
        return ecmaPattern.Length <= Corvus.Text.Json.CodeGeneration.EcmaRegexTranslator.LongestCompiledTranslation
            && (translated is null || translated.Length <= Corvus.Text.Json.CodeGeneration.EcmaRegexTranslator.LongestCompiledTranslation);
    }

    /// <summary>Counts what has been added to the caches, and empties them when they are over their bounds.</summary>
    private static void NoteKept(int characters)
    {
        // A pattern has an expression for each set of options and each timeout it is compiled with.
        if (System.Threading.Interlocked.Add(ref cachedCharacters, characters) > MaxCachedCharacters
            || TranslationCache.Count > MaxCachedPatterns
            || RegexCache.Count > 4 * MaxCachedPatterns)
        {
            TranslationCache.Clear();
            RegexCache.Clear();
            System.Threading.Interlocked.Exchange(ref cachedCharacters, 0);
        }
    }
#else
    /// <summary>Counts what has been added to the cache, and empties it when it is over its bounds.</summary>
    private static void NoteKept(int characters)
    {
        if (System.Threading.Interlocked.Add(ref cachedCharacters, characters) > MaxCachedCharacters
            || CompiledCache.Count > MaxCachedPatterns)
        {
            CompiledCache.Clear();
            System.Threading.Interlocked.Exchange(ref cachedCharacters, 0);
        }
    }
#endif

#if STJ
    /// <summary>
    /// Translates a pattern for <see cref="TranslationCache"/>: its translation, or why it is not valid, or the
    /// message of the limit of size it is over (see <c>EcmaRegexLimits</c>).
    /// </summary>
    private static Translation Translate(string ecmaPattern)
    {
        try
        {
            return Corvus.Text.Json.CodeGeneration.EcmaRegexTranslator.TryTranslate(ecmaPattern, out string? translated, out bool unicode, out string? error)
                ? new Translation(translated, unicode, null, false)
                : new Translation(null, unicode, error, false);
        }
        catch (Corvus.Text.Json.CodeGeneration.EcmaRegexPatternTooLargeException tooLarge)
        {
            return new Translation(null, false, tooLarge.Message, true);
        }
    }
#endif

#if STJ
    private static PatternMatcher CreateRegex(string ecmaPattern, string? translated, JsonSchemaEvaluatorOptions options, int patternIndex)
    {
        if (options.RegexProvider is JsonSchemaRegexProvider provider && provider(patternIndex, ecmaPattern) is Regex provided)
        {
            return new PatternMatcher(Kind.Regex, ecmaPattern, provided, null, 0, 0);
        }

        if (translated is null)
        {
            // Valid for the library but beyond the translation (an ECMAScript 2020 or later construct .NET has no
            // form of): the program records the pattern, and the runtime evaluator matches it with the library.
            return new PatternMatcher(Kind.Regex, ecmaPattern, null, null, 0, 0);
        }

        // A translation that is too long to be worth compiling, or that .NET's compiled engine does not always return
        // from, is interpreted (see EcmaRegexTranslator.IsForCompiledEngine).
        RegexOptions regexOptions = RegexOptions.CultureInvariant;
        if (options.CompileRegularExpressions && !ForceInterpretedRegex
            && Corvus.Text.Json.CodeGeneration.EcmaRegexTranslator.IsForCompiledEngine(translated))
        {
            regexOptions |= RegexOptions.Compiled;
        }

        // A pattern proved to match in time proportional to the text has no timeout: the timeout makes .NET's
        // engines check the clock as they match, which costs such a pattern up to half its time again, and bounds
        // nothing a linear match does not bound (see EcmaRegexLinearity.IsLinear).
        TimeSpan timeout = options.RegexMatchTimeout != Regex.InfiniteMatchTimeout
            && Corvus.Text.Json.CodeGeneration.EcmaRegexLinearity.IsLinear(ecmaPattern)
            ? Regex.InfiniteMatchTimeout
            : options.RegexMatchTimeout;

        // An expression that is kept is shared by every evaluator of the pattern with these options (see RegexCache).
        var key = new RegexKey(ecmaPattern, regexOptions, timeout);
        if (!RegexCache.TryGetValue(key, out Regex? regex))
        {
            regex = new Regex(translated, regexOptions, timeout);
            if (IsKept(ecmaPattern, translated))
            {
                regex = RegexCache.GetOrAdd(key, regex);
                NoteKept(0);
            }
        }

        return new PatternMatcher(Kind.Regex, ecmaPattern, regex, null, 0, 0);
    }
#else
    private static PatternMatcher CreateRegex(string ecmaPattern, EcmaRegex compiled, JsonSchemaEvaluatorOptions options, int patternIndex)
    {
        // A regular expression of .NET's from a program generated by an earlier version is used as it was then.
        if (options.RegexProvider is JsonSchemaRegexProvider provider && provider(patternIndex, ecmaPattern) is Regex provided)
        {
            return new PatternMatcher(Kind.Regex, ecmaPattern, provided, null, 0, 0);
        }

        // One generated ahead of time is used when it is the pattern compiled as the evaluator compiled it: the same
        // flags (so the same grammar), edition and version of Unicode. Its timeout is its own.
        if (options.EcmaRegexProvider is JsonSchemaEcmaRegexProvider ecmaProvider
            && ecmaProvider(patternIndex, ecmaPattern) is EcmaRegex generated
            && string.Equals(generated.Pattern, ecmaPattern, StringComparison.Ordinal)
            && generated.Flags == compiled.Flags
            && generated.Edition == compiled.Edition
            && generated.UnicodeVersion == compiled.UnicodeVersion)
        {
            return new PatternMatcher(ecmaPattern, generated);
        }

        return new PatternMatcher(ecmaPattern, compiled);
    }
#endif

    /// <summary>Whether text matches the pattern.</summary>
    /// <param name="utf8Value">The text.</param>
    /// <param name="knownUtf8">Whether the text is known to be UTF-8: the parser found it all ASCII, or it has been checked.</param>
    /// <returns><see langword="true"/> when the text matches.</returns>
    /// <remarks>
    /// Text that is not UTF-8 matches no pattern (https://github.com/corvus-dotnet/Corvus.JsonSchema/issues/1021). It
    /// is checked here, unless it is known to be UTF-8.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool IsMatch(ReadOnlySpan<byte> utf8Value, bool knownUtf8)
    {
#if !STJ
        if (!knownUtf8 && !Evaluation.Evaluator.IsUtf8(utf8Value))
        {
            return false;
        }
#endif

        return this.kind switch
        {
            Kind.Noop => true,
            Kind.NonEmpty => HasNonLineTerminator(utf8Value),
            Kind.Prefix => utf8Value.StartsWith(this.prefix),
            Kind.Literals => MatchesLiterals(this.literals!, utf8Value),
            Kind.AnchoredLiterals => MatchesAnchoredLiterals(this.literals!, this.anchors!, utf8Value),
            Kind.Sequences => MatchesSequences(this.sequences!, utf8Value),
            Kind.ExcludedClassWithWord => MatchesExcludedClassWithWord(this.atoms!, utf8Value),
#if STJ
            Kind.Range => !ContainsLineTerminator(utf8Value) && RuneCount(utf8Value) >= this.min && RuneCount(utf8Value) <= this.max,
            _ => this.regex!.IsMatch(System.Text.Encoding.UTF8.GetString(utf8Value)),
#else
            Kind.Range => JsonSchemaEvaluation.MatchRangeRegularExpression(utf8Value, this.min, this.max),
            _ => this.ecmaRegex is EcmaRegex ecmaRegex
                ? JsonSchemaEvaluation.MatchRegularExpression(utf8Value, ecmaRegex)
                : JsonSchemaEvaluation.MatchRegularExpression(utf8Value, this.regex!),
#endif
        };
    }

#if STJ
    private static int RuneCount(ReadOnlySpan<byte> utf8)
    {
        int count = 0;
        foreach (byte b in utf8)
        {
            if ((b & 0xC0) != 0x80)
            {
                count++;
            }
        }

        return count;
    }
#endif

    private static bool TryParsePrefix(string pattern, out string? prefix)
    {
        // ^literal or ^literal.*  where literal is [A-Za-z0-9_/@-]+
        prefix = null;
        if (pattern.Length < 2 || pattern[0] != '^')
        {
            return false;
        }

        int end = pattern.Length;
        if (pattern.EndsWith(".*", StringComparison.Ordinal))
        {
            end -= 2;
        }

        if (end <= 1)
        {
            return false;
        }

        for (int i = 1; i < end; i++)
        {
            char c = pattern[i];
            if (!(AsciiChar.IsLetterOrDigit(c) || c == '_' || c == '/' || c == '@' || c == '-'))
            {
                return false;
            }
        }

        prefix = pattern[1..end];
        return true;
    }

    /// <summary>The non-ASCII characters a class admits, in the three parts ECMA-262's classes distinguish: the line separators U+2028 and U+2029, the other non-ASCII members of <c>\s</c>, and everything else.</summary>
    [Flags]
    internal enum NonAscii : byte
    {
        None = 0,
        LineSeparators = 1,
        Spaces = 2,
        Others = 4,
        All = 7,
    }

    /// <summary>
    /// One class (or literal, or <c>.</c>) with its quantifier: an ASCII bitset plus which non-ASCII characters it
    /// admits. ECMA-262 classes are ASCII (<c>\w</c> is <c>[a-zA-Z0-9_]</c>), so a non-ASCII character can only be
    /// admitted wholesale by a negated class, by <c>\W</c>, <c>\D</c> or <c>\S</c>, as one of the <c>\s</c> spaces,
    /// or by <c>.</c>.
    /// </summary>
    internal readonly struct ClassAtom : IEquatable<ClassAtom>
    {
        public ClassAtom(ulong bits0, ulong bits1, int min, int max, NonAscii extra = NonAscii.None, byte[]? rune = null)
        {
            this.Bits0 = bits0;
            this.Bits1 = bits1;
            this.Min = min;
            this.Max = max;
            this.Extra = extra;
            this.Rune = rune;
        }

        /// <summary>A single non-ASCII character the atom admits (its UTF-8 bytes), for a literal outside ASCII.</summary>
        public byte[]? Rune { get; }

        public ulong Bits0 { get; }

        public ulong Bits1 { get; }

        public int Min { get; }

        /// <summary>The maximum count, or -1 for unbounded.</summary>
        public int Max { get; }

        public NonAscii Extra { get; }

        /// <summary>Whether the atom consumes a fixed number of characters.</summary>
        public bool Fixed => this.Min == this.Max;

        /// <summary>The atom for <c>.</c>: everything but the line terminators.</summary>
        public static ClassAtom Dot(int min, int max) => new(~((1UL << '\n') | (1UL << '\r')), ulong.MaxValue, min, max, NonAscii.Spaces | NonAscii.Others);

        /// <summary>Classifies a non-ASCII character (its UTF-8 bytes) into the parts of <see cref="NonAscii"/>.</summary>
        public static NonAscii Classify(ReadOnlySpan<byte> rune)
        {
            // U+2028/U+2029 are E2 80 A8/A9. The other ECMA-262 \s members: U+00A0 (C2 A0), U+1680 (E1 9A 80),
            // U+2000-U+200A (E2 80 80-8A), U+202F (E2 80 AF), U+205F (E2 81 9F), U+3000 (E3 80 80), U+FEFF (EF BB BF).
            if (rune.Length == 2)
            {
                return rune[0] == 0xC2 && rune[1] == 0xA0 ? NonAscii.Spaces : NonAscii.Others;
            }

            if (rune.Length == 3)
            {
                byte b0 = rune[0];
                byte b1 = rune[1];
                byte b2 = rune[2];
                if (b0 == 0xE2 && b1 == 0x80)
                {
                    if (b2 == 0xA8 || b2 == 0xA9)
                    {
                        return NonAscii.LineSeparators;
                    }

                    return (b2 >= 0x80 && b2 <= 0x8A) || b2 == 0xAF ? NonAscii.Spaces : NonAscii.Others;
                }

                if ((b0 == 0xE1 && b1 == 0x9A && b2 == 0x80) || (b0 == 0xE2 && b1 == 0x81 && b2 == 0x9F) || (b0 == 0xE3 && b1 == 0x80 && b2 == 0x80) || (b0 == 0xEF && b1 == 0xBB && b2 == 0xBF))
                {
                    return NonAscii.Spaces;
                }
            }

            return NonAscii.Others;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(byte b)
        {
            return b < 64 ? (this.Bits0 & (1UL << b)) != 0 : b < 128 && (this.Bits1 & (1UL << (b - 64))) != 0;
        }

        /// <summary>Whether no character is in both atoms.</summary>
        public bool Disjoint(in ClassAtom other)
        {
            if ((this.Bits0 & other.Bits0) != 0 || (this.Bits1 & other.Bits1) != 0 || (this.Extra & other.Extra) != 0)
            {
                return false;
            }

            return (this.Rune is null || !other.Admits(this.Rune)) && (other.Rune is null || !this.Admits(other.Rune));
        }

        /// <summary>Whether two atoms admit the same characters, whatever their counts.</summary>
        public bool SameClass(in ClassAtom other)
        {
            return this.Bits0 == other.Bits0 && this.Bits1 == other.Bits1 && this.Extra == other.Extra
                && (this.Rune is null ? other.Rune is null : other.Rune is not null && this.Rune.AsSpan().SequenceEqual(other.Rune));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryConsume(ReadOnlySpan<byte> value, ref int pos)
        {
            if (pos >= value.Length)
            {
                return false;
            }

            byte b = value[pos];
            if (b < 0x80)
            {
                if (!this.Contains(b))
                {
                    return false;
                }

                pos++;
                return true;
            }

            return this.TryConsumeNonAscii(value, ref pos, b);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool TryConsumeNonAscii(ReadOnlySpan<byte> value, ref int pos, byte lead)
        {
            // The text is valid UTF-8, so the lead byte gives the length.
            int length = lead >= 0xF0 ? 4 : lead >= 0xE0 ? 3 : 2;
            if (pos + length > value.Length || !this.Admits(value.Slice(pos, length)))
            {
                return false;
            }

            pos += length;
            return true;
        }

        /// <summary>Consumes one character ending at <paramref name="end"/> (exclusive), moving it back.</summary>
        public bool TryConsumeBackward(ReadOnlySpan<byte> value, ref int end)
        {
            if (end <= 0)
            {
                return false;
            }

            int start = end - 1;
            byte b = value[start];
            if (b < 0x80)
            {
                if (!this.Contains(b))
                {
                    return false;
                }

                end = start;
                return true;
            }

            while (start > 0 && (value[start] & 0xC0) == 0x80)
            {
                start--;
            }

            if (!this.Admits(value.Slice(start, end - start)))
            {
                return false;
            }

            end = start;
            return true;
        }

        public bool Equals(ClassAtom other)
        {
            return this.SameClass(other) && this.Min == other.Min && this.Max == other.Max;
        }

        public override bool Equals(object? obj) => obj is ClassAtom other && this.Equals(other);

        public override int GetHashCode() => HashCode.Combine(this.Bits0, this.Bits1, this.Min, this.Max, this.Extra);

        private bool Admits(ReadOnlySpan<byte> rune)
        {
            if (this.Rune is byte[] exact && rune.SequenceEqual(exact))
            {
                return true;
            }

            NonAscii extra = this.Extra;
            if (extra == NonAscii.All)
            {
                return true;
            }

            return extra != NonAscii.None && (extra & Classify(rune)) != 0;
        }
    }

    /// <summary>Where a sequence is anchored: the alternatives of <c>^a|b|c$</c> anchor only the first at the start and the last at the end.</summary>
    internal enum SequenceAnchor : byte
    {
        None,
        Start,
        End,
        Both,
    }

    /// <summary>
    /// A sequence of atoms with an anchoring. Every variable atom but the last is followed by a fixed atom disjoint
    /// from it, so consuming it greedily is exact; the atoms after the last variable one are fixed and are matched
    /// from the end. No backtracking is ever needed.
    /// </summary>
    internal sealed class PatternSequence
    {
        public PatternSequence(ClassAtom[] atoms, SequenceAnchor anchor)
        {
            this.Atoms = atoms;
            this.Anchor = anchor;
            this.LastVariable = -1;
            this.AsciiMembers = new byte[atoms.Length][];
            int minimum = 0;
            for (int i = 0; i < atoms.Length; i++)
            {
                // A byte's membership of the atom's class as one load: nonzero for an ASCII member, zero for any
                // other byte (an ASCII byte outside the class, or part of a longer character).
                byte[] members = new byte[256];
                for (int b = 0; b < 128; b++)
                {
                    members[b] = atoms[i].Contains((byte)b) ? (byte)1 : (byte)0;
                }

                this.AsciiMembers[i] = members;

                if (!atoms[i].Fixed)
                {
                    this.LastVariable = i;
                }

                minimum += atoms[i].Min;
            }

            this.MinimumLength = minimum;
            if (atoms.Length > 0 && atoms[0].Min >= 1 && atoms[0].Extra == NonAscii.None && atoms[0].Rune is null)
            {
                var bytes = new List<byte>(4);
                for (int b = 0; b < 128 && bytes.Count <= 3; b++)
                {
                    if (atoms[0].Contains((byte)b))
                    {
                        bytes.Add((byte)b);
                    }
                }

                if (bytes.Count <= 3)
                {
                    this.StartBytes = [.. bytes];
                }
            }
        }

        /// <summary>The first atom's characters when they are at most three ASCII bytes, for a vectorised search.</summary>
        public byte[]? StartBytes { get; }

        public ClassAtom[] Atoms { get; }

        /// <summary>For each atom, a table of 256 entries: nonzero at the ASCII bytes in its class.</summary>
        public byte[][] AsciiMembers { get; }

        public SequenceAnchor Anchor { get; }

        /// <summary>The index of the last variable atom, or -1.</summary>
        public int LastVariable { get; }

        /// <summary>The fewest characters (so at least as many bytes) a match takes.</summary>
        public int MinimumLength { get; }

        /// <summary>Whether a match could start at <paramref name="start"/>: the first atom admits the character there (or needs none).</summary>
        public bool CanStartAt(ReadOnlySpan<byte> value, int start)
        {
            if (this.Atoms.Length == 0 || this.Atoms[0].Min == 0)
            {
                return true;
            }

            if (start >= value.Length)
            {
                return false;
            }

            ref readonly ClassAtom first = ref this.Atoms[0];
            byte b = value[start];
            return b < 0x80 ? first.Contains(b) : first.Extra != NonAscii.None || first.Rune is not null;
        }
    }

    /// <summary>
    /// <c>^item(separator item)*$</c> (or <c>+</c>, or <c>^(item separator)*item$</c>): the item's last atom may be
    /// variable, the separator is fixed and starts with a character the item's variable atom does not admit, so the
    /// list splits exactly where the greedy item stops.
    /// </summary>
    internal sealed class SeparatedList
    {
        public SeparatedList(ClassAtom[]? first, ClassAtom[] repeated, ClassAtom[]? final, ClassAtom[] separator, int minRepeats)
        {
            this.First = first;
            this.Repeated = repeated;
            this.Final = final is null ? null : new PatternSequence(final, SequenceAnchor.Both);
            this.Separator = separator;
            this.MinRepeats = minRepeats;
        }

        /// <summary>The first item when it differs from the repeated one (<c>^first(separator item)*$</c>).</summary>
        public ClassAtom[]? First { get; }

        public ClassAtom[] Repeated { get; }

        /// <summary>The last item when it differs from the repeated one (<c>^(item separator)*final$</c>), matched over the remainder.</summary>
        public PatternSequence? Final { get; }

        public ClassAtom[] Separator { get; }

        public int MinRepeats { get; }
    }

    /// <summary>ECMA-262 <c>.</c> excludes the line terminators U+000A, U+000D, U+2028 and U+2029.</summary>
    private static bool MatchesSequences(PatternSequence[] sequences, ReadOnlySpan<byte> value)
    {
        if (sequences.Length == 1 && sequences[0].Anchor == SequenceAnchor.Both)
        {
            return MatchWhole(sequences[0], value);
        }

        for (int i = 0; i < sequences.Length; i++)
        {
            if (MatchesSequence(sequences[i], value))
            {
                return true;
            }
        }

        return false;
    }

    private static bool MatchesSequence(PatternSequence sequence, ReadOnlySpan<byte> value)
    {
        switch (sequence.Anchor)
        {
            case SequenceAnchor.Both:
                return MatchWhole(sequence, value);
            case SequenceAnchor.Start:
                return MatchPrefix(sequence, value);
            case SequenceAnchor.End:
                return Search(sequence, value, whole: true);
            default:
                return Search(sequence, value, whole: false);
        }
    }

    /// <summary>A match starting at any character boundary: positions the first atom rejects, or too near the end, are skipped without an attempt.</summary>
    private static bool Search(PatternSequence sequence, ReadOnlySpan<byte> value, bool whole)
    {
        int minimum = sequence.MinimumLength;
        int start = 0;
        if (sequence.StartBytes is byte[] sb)
        {
            while (value.Length - start >= minimum)
            {
                ReadOnlySpan<byte> rest = value[start..];
                int at = sb.Length == 1 ? rest.IndexOf(sb[0]) : sb.Length == 2 ? rest.IndexOfAny(sb[0], sb[1]) : sb.Length == 3 ? rest.IndexOfAny(sb[0], sb[1], sb[2]) : -1;
                if (at < 0)
                {
                    return false;
                }

                start += at;
                if (value.Length - start < minimum)
                {
                    return false;
                }

                if (whole ? MatchWhole(sequence, value[start..]) : MatchPrefix(sequence, value[start..]))
                {
                    return true;
                }

                start++;
            }

            return false;
        }

        while (value.Length - start >= minimum)
        {
            if (sequence.CanStartAt(value, start) && (whole ? MatchWhole(sequence, value[start..]) : MatchPrefix(sequence, value[start..])))
            {
                return true;
            }

            if (start >= value.Length)
            {
                return false;
            }

            start++;
            while (start < value.Length && (value[start] & 0xC0) == 0x80)
            {
                start++;
            }
        }

        return false;
    }

    /// <summary>Consumes the atoms before the last variable one: fixed atoms their count, variable ones greedily.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool ConsumeHead(ClassAtom[] atoms, int upTo, ReadOnlySpan<byte> value, ref int pos)
    {
        for (int a = 0; a < upTo; a++)
        {
            ref readonly ClassAtom atom = ref atoms[a];
            if (atom.Fixed)
            {
                for (int n = 0; n < atom.Min; n++)
                {
                    if (!atom.TryConsume(value, ref pos))
                    {
                        return false;
                    }
                }
            }
            else
            {
                int count = 0;
                while ((atom.Max < 0 || count < atom.Max) && atom.TryConsume(value, ref pos))
                {
                    count++;
                }

                if (count < atom.Min)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>The whole value, anchored at both ends.</summary>
    private static bool MatchWhole(PatternSequence sequence, ReadOnlySpan<byte> value)
    {
        // The positions passed by reference to the atoms' methods live in memory. The run of the variable atom, where
        // the time goes, keeps its own position and count in registers, and decides an ASCII member by one load.
        ClassAtom[] atoms = sequence.Atoms;
        int last = sequence.LastVariable;
        int head = 0;
        if (!ConsumeHead(atoms, last < 0 ? atoms.Length : last, value, ref head))
        {
            return false;
        }

        if (last < 0)
        {
            return head == value.Length;
        }

        int tail = value.Length;
        for (int a = atoms.Length - 1; a > last; a--)
        {
            ref readonly ClassAtom atom = ref atoms[a];
            for (int n = 0; n < atom.Min; n++)
            {
                if (!atom.TryConsumeBackward(value, ref tail))
                {
                    return false;
                }
            }
        }

        int pos = head;
        int end = tail;
        if (end < pos)
        {
            return false;
        }

        ref readonly ClassAtom variable = ref atoms[last];
        int count = 0;
        ref byte members = ref System.Runtime.InteropServices.MemoryMarshal.GetReference((ReadOnlySpan<byte>)sequence.AsciiMembers[last]);
        ref byte text = ref System.Runtime.InteropServices.MemoryMarshal.GetReference(value);
        while (pos < end)
        {
            byte b = Unsafe.Add(ref text, pos);
            if (Unsafe.Add(ref members, b) != 0)
            {
                pos++;
            }
            else
            {
                if (b < 0x80)
                {
                    return false;
                }

                int at = pos;
                if (!variable.TryConsume(value, ref at))
                {
                    return false;
                }

                pos = at;
            }

            count++;
        }

        return count >= variable.Min && (variable.Max < 0 || count <= variable.Max);
    }

    /// <summary>Anchored at the start only: the rest of the value is free after the last atom.</summary>
    private static bool MatchPrefix(PatternSequence sequence, ReadOnlySpan<byte> value)
    {
        ClassAtom[] atoms = sequence.Atoms;
        int last = sequence.LastVariable;
        int pos = 0;
        if (!ConsumeHead(atoms, last < 0 ? atoms.Length : last, value, ref pos))
        {
            return false;
        }

        if (last < 0)
        {
            return true;
        }

        ref readonly ClassAtom variable = ref atoms[last];
        int count = 0;
        int p = pos;
        while ((variable.Max < 0 || count < variable.Max) && variable.TryConsume(value, ref p))
        {
            count++;
        }

        if (count < variable.Min)
        {
            return false;
        }

        if (last == atoms.Length - 1)
        {
            return true;
        }

        // The fixed tail may need the variable atom to give characters back; try each extent from the greedy one down.
        while (true)
        {
            if (TailMatchesAt(atoms, last + 1, value, p))
            {
                return true;
            }

            if (count == variable.Min)
            {
                return false;
            }

            p--;
            while (p > pos && (value[p] & 0xC0) == 0x80)
            {
                p--;
            }

            count--;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool TailMatchesAt(ClassAtom[] atoms, int from, ReadOnlySpan<byte> value, int pos)
    {
        for (int a = from; a < atoms.Length; a++)
        {
            ref readonly ClassAtom atom = ref atoms[a];
            for (int n = 0; n < atom.Min; n++)
            {
                if (!atom.TryConsume(value, ref pos))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Splits a pattern on its top-level <c>|</c> (outside classes, groups and escapes).
    /// </summary>
    private static List<string>? SplitTopLevel(string pattern)
    {
        var parts = new List<string>();
        int depth = 0;
        bool inClass = false;
        int start = 0;
        for (int i = 0; i < pattern.Length; i++)
        {
            char c = pattern[i];
            if (c == '\\')
            {
                i++;
                continue;
            }

            if (inClass)
            {
                if (c == ']')
                {
                    inClass = false;
                }

                continue;
            }

            if (c == '[')
            {
                inClass = true;
            }
            else if (c == '(')
            {
                depth++;
            }
            else if (c == ')')
            {
                depth--;
                if (depth < 0)
                {
                    return null;
                }
            }
            else if (c == '|' && depth == 0)
            {
                parts.Add(pattern.Substring(start, i - start));
                start = i + 1;
            }
        }

        if (depth != 0 || inClass)
        {
            return null;
        }

        parts.Add(pattern.Substring(start));
        return parts;
    }

    /// <summary>Removes a plain or non-capturing group that encloses the whole text, repeatedly.</summary>
    private static string StripEnclosingGroup(string text)
    {
        while (text.Length >= 2 && text[0] == '(' && text[text.Length - 1] != '\\' && MatchingParen(text, 0) == text.Length - 1)
        {
            if (text.Length >= 3 && text[1] == '?')
            {
                if (text.Length >= 4 && text[2] == ':')
                {
                    text = text.Substring(3, text.Length - 4);
                    continue;
                }

                return text;
            }

            text = text.Substring(1, text.Length - 2);
        }

        return text;
    }

    /// <summary>The index of the parenthesis closing the one at <paramref name="open"/>, or -1.</summary>
    private static int MatchingParen(string text, int open)
    {
        int depth = 0;
        bool inClass = false;
        for (int i = open; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\\')
            {
                i++;
            }
            else if (inClass)
            {
                inClass = c != ']';
            }
            else if (c == '[')
            {
                inClass = true;
            }
            else if (c == '(')
            {
                depth++;
            }
            else if (c == ')')
            {
                depth--;
                if (depth == 0)
                {
                    return i;
                }
            }
        }

        return -1;
    }

    private static bool EndsWithUnescapedDollar(string text)
    {
        if (text.Length == 0 || text[text.Length - 1] != '$')
        {
            return false;
        }

        int backslashes = 0;
        for (int i = text.Length - 2; i >= 0 && text[i] == '\\'; i--)
        {
            backslashes++;
        }

        return backslashes % 2 == 0;
    }

    /// <summary>Whether the text has an unescaped <c>^</c> or <c>$</c> outside a class (which the sequence form cannot express).</summary>
    private static bool HasInnerAnchor(string text)
    {
        bool inClass = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\\')
            {
                i++;
            }
            else if (inClass)
            {
                inClass = c != ']';
            }
            else if (c == '[')
            {
                inClass = true;
            }
            else if (c == '^' || c == '$')
            {
                return true;
            }
        }

        return false;
    }

    private static string StripFreeDotStar(string inner, bool start, bool end)
    {
        // A leading .* without a start anchor, or a trailing one without an end anchor, changes nothing.
        if (!end)
        {
            foreach (string tail in new[] { "(?:.*)", "(.*)", ".*" })
            {
                if (inner.EndsWith(tail, StringComparison.Ordinal))
                {
                    inner = inner.Substring(0, inner.Length - tail.Length);
                    break;
                }
            }
        }

        if (!start)
        {
            foreach (string head in new[] { "(?:.*)", "(.*)", ".*" })
            {
                if (inner.StartsWith(head, StringComparison.Ordinal))
                {
                    inner = inner.Substring(head.Length);
                    break;
                }
            }
        }

        return inner;
    }

    /// <summary>
    /// Parses a pattern as alternatives of sequences, each anchored where its own <c>^</c> and <c>$</c> say (so in
    /// <c>^a|b|c$</c> only the first is anchored at the start and the last at the end), with groups of alternatives
    /// and optional groups flattened into whole alternatives. A sequence qualifies when every variable atom but the
    /// last is followed by a fixed atom disjoint from it.
    /// </summary>
    private static bool TryParseSequences(string pattern, [NotNullWhen(true)] out PatternSequence[]? sequences)
    {
        sequences = null;
        List<string>? parts = SplitTopLevel(pattern);
        if (parts is null)
        {
            return false;
        }

        var result = new List<PatternSequence>();
        for (int index = 0; index < parts.Count; index++)
        {
            string part = StripEnclosingGroup(parts[index]);
            if (part.Length != parts[index].Length)
            {
                // A group that enclosed the whole alternative may hold alternatives of its own, and (a|b$) is a|b$:
                // each of them is a whole alternative with its own anchors. Reading the "$" here would give it to
                // them all.
                List<string>? nested = SplitTopLevel(part);
                if (nested is null)
                {
                    return false;
                }

                if (nested.Count > 1)
                {
                    parts.RemoveAt(index);
                    parts.InsertRange(index, nested);
                    if (parts.Count > MaxAlternatives)
                    {
                        return false;
                    }

                    index--;
                    continue;
                }
            }

            bool start = part.Length > 0 && part[0] == '^';
            bool end = EndsWithUnescapedDollar(part) && !(start && part.Length == 1);
            string inner = part.Substring(start ? 1 : 0, part.Length - (start ? 1 : 0) - (end ? 1 : 0));
            inner = StripFreeDotStar(inner, start, end);
            if (HasInnerAnchor(inner))
            {
                return false;
            }

            SequenceAnchor anchor = start && end ? SequenceAnchor.Both : start ? SequenceAnchor.Start : end ? SequenceAnchor.End : SequenceAnchor.None;
            if (inner.Length == 0)
            {
                result.Add(new PatternSequence([], anchor));
                continue;
            }

            int i = 0;
            if (!TryParseAlternation(inner, ref i, inner.Length, depth: 1, out List<List<ClassAtom>>? alternatives) || i != inner.Length)
            {
                return false;
            }

            foreach (List<ClassAtom> atoms in alternatives)
            {
                var sequence = new PatternSequence([.. atoms], anchor);
                if (!IsDeterministic(sequence.Atoms, sequence.LastVariable))
                {
                    return false;
                }

                result.Add(sequence);
                if (result.Count > MaxAlternatives)
                {
                    return false;
                }
            }
        }

        sequences = [.. result];
        return true;
    }

    /// <summary>
    /// Every variable atom before the last one is followed by atoms that admit none of its characters, up to and
    /// including the first that must consume something, so its greedy run ends exactly where the regex's would.
    /// </summary>
    private static bool IsDeterministic(ClassAtom[] atoms, int lastVariable)
    {
        for (int a = 0; a < lastVariable; a++)
        {
            if (atoms[a].Fixed)
            {
                continue;
            }

            for (int j = a + 1; j < atoms.Length; j++)
            {
                if (!atoms[j].Disjoint(atoms[a]))
                {
                    return false;
                }

                if (atoms[j].Min >= 1)
                {
                    break;
                }
            }
        }

        return true;
    }

    /// <summary>Parses <c>^item(separator item)*$</c>, <c>^item(separator item)+$</c> or <c>^(item separator)*item$</c>; see <see cref="SeparatedList"/>.</summary>
    private static bool TryParseSeparatedList(string pattern, [NotNullWhen(true)] out SeparatedList? list)
    {
        list = null;
        if (pattern.Length < 4 || pattern[0] != '^' || !EndsWithUnescapedDollar(pattern))
        {
            return false;
        }

        string body = pattern.Substring(1, pattern.Length - 2);
        int groupStart = -1;
        int groupEnd = -1;
        int depth = 0;
        bool inClass = false;
        for (int i = 0; i < body.Length; i++)
        {
            char c = body[i];
            if (c == '\\')
            {
                i++;
            }
            else if (inClass)
            {
                inClass = c != ']';
            }
            else if (c == '[')
            {
                inClass = true;
            }
            else if (c == '(')
            {
                if (depth == 0)
                {
                    groupStart = i;
                }

                depth++;
            }
            else if (c == ')')
            {
                depth--;
                if (depth == 0 && i + 1 < body.Length && (body[i + 1] == '*' || body[i + 1] == '+'))
                {
                    if (groupEnd >= 0)
                    {
                        return false;
                    }

                    groupEnd = i;
                }
            }
        }

        if (groupEnd < 0)
        {
            return false;
        }

        // The quantified group is the one that ends at groupEnd; find its opening parenthesis.
        depth = 0;
        inClass = false;
        for (int i = groupEnd; i >= 0; i--)
        {
            char c = body[i];
            if (i > 0 && body[i - 1] == '\\')
            {
                continue;
            }

            if (c == ')')
            {
                depth++;
            }
            else if (c == '(')
            {
                depth--;
                if (depth == 0)
                {
                    groupStart = i;
                    break;
                }
            }
        }

        int minRepeats = body[groupEnd + 1] == '+' ? 1 : 0;
        string before = body.Substring(0, groupStart);
        string after = body.Substring(groupEnd + 2);
        string group = body.Substring(groupStart + 1, groupEnd - groupStart - 1);
        if (group.StartsWith("?:", StringComparison.Ordinal))
        {
            group = group.Substring(2);
        }
        else if (group.StartsWith("?", StringComparison.Ordinal))
        {
            return false;
        }

        if ((before.Length > 0) == (after.Length > 0))
        {
            return false;
        }

        bool itemFirst = before.Length > 0;
        string itemText = itemFirst ? before : after;
        if (itemText.Length >= 2 && itemText[0] == '(' && itemText[itemText.Length - 1] == ')' && SplitTopLevel(itemText.Substring(1, itemText.Length - 2)) is { Count: 1 })
        {
            itemText = itemText.Substring(1, itemText.Length - 2);
            if (itemText.StartsWith("?:", StringComparison.Ordinal))
            {
                itemText = itemText.Substring(2);
            }
            else if (itemText.StartsWith("?", StringComparison.Ordinal))
            {
                return false;
            }
        }

        if (!TryParseSingleSequence(itemText, out ClassAtom[]? item) || !TryParseSingleSequence(group, out ClassAtom[]? groupAtoms) || groupAtoms.Length <= item.Length)
        {
            return false;
        }

        // The group is separator + repeated item (item first) or repeated item + separator (final item last). The
        // repeated item is the part of the group with the same classes as the outer item, else the part from its
        // first (or up to its last) variable atom.
        ClassAtom[] separator;
        ClassAtom[] repeated;
        if (itemFirst)
        {
            int split = SameClasses(groupAtoms, groupAtoms.Length - item.Length, item) ? groupAtoms.Length - item.Length : Array.FindIndex(groupAtoms, a => !a.Fixed);
            if (split <= 0)
            {
                return false;
            }

            separator = groupAtoms.AsSpan(0, split).ToArray();
            repeated = groupAtoms.AsSpan(split).ToArray();
        }
        else
        {
            int split = SameClasses(groupAtoms, 0, item) ? item.Length : Array.FindLastIndex(groupAtoms, a => !a.Fixed) + 1;
            if (split <= 0 || split >= groupAtoms.Length)
            {
                return false;
            }

            repeated = groupAtoms.AsSpan(0, split).ToArray();
            separator = groupAtoms.AsSpan(split).ToArray();
        }

        foreach (ClassAtom atom in separator)
        {
            if (!atom.Fixed || atom.Min < 1)
            {
                return false;
            }
        }

        foreach (ClassAtom[] segment in new[] { item, repeated })
        {
            for (int k = 0; k < segment.Length; k++)
            {
                if (!segment[k].Fixed && (k != segment.Length - 1 || !separator[0].Disjoint(segment[k])))
                {
                    return false;
                }
            }
        }

        bool same = item.Length == repeated.Length && SameClasses(repeated, 0, item);
        for (int k = 0; same && k < item.Length; k++)
        {
            same = item[k].Equals(repeated[k]);
        }

        if (!itemFirst && !same)
        {
            // A final item that differs from the repeated one is matched over the remainder once no separator follows
            // an item. That is exact only when the final item cannot hold the separator's first character: otherwise
            // its own text can be read as an item and a separator, as the "," of ^(a*,)+,$ is in "a,,".
            foreach (ClassAtom atom in item)
            {
                if (!separator[0].Disjoint(atom))
                {
                    return false;
                }
            }
        }

        list = itemFirst
            ? new SeparatedList(same ? null : item, repeated, null, separator, minRepeats)
            : new SeparatedList(null, repeated, same ? null : item, separator, minRepeats);
        return true;
    }

    private static bool SameClasses(ClassAtom[] atoms, int from, ClassAtom[] reference)
    {
        if (from < 0 || from + reference.Length > atoms.Length)
        {
            return false;
        }

        for (int k = 0; k < reference.Length; k++)
        {
            if (!atoms[from + k].SameClass(reference[k]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryParseSingleSequence(string text, [NotNullWhen(true)] out ClassAtom[]? atoms)
    {
        atoms = null;
        if (text.Length == 0 || HasInnerAnchor(text))
        {
            return false;
        }

        int i = 0;
        if (!TryParseAlternation(text, ref i, text.Length, depth: 1, out List<List<ClassAtom>>? alternatives) || i != text.Length || alternatives.Count != 1)
        {
            return false;
        }

        atoms = [.. alternatives[0]];
        return true;
    }

    /// <summary>Whether the value has a character other than a line terminator (what an unanchored <c>.</c> needs).</summary>
    private static bool HasNonLineTerminator(ReadOnlySpan<byte> value)
    {
        int i = 0;
        while (i < value.Length)
        {
            byte b = value[i];
            if (b == (byte)'\n' || b == (byte)'\r')
            {
                i++;
            }
            else if (b == 0xE2 && i + 2 < value.Length && value[i + 1] == 0x80 && (value[i + 2] == 0xA8 || value[i + 2] == 0xA9))
            {
                i += 3;
            }
            else
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsLineTerminator(ReadOnlySpan<byte> value)
    {
        if (value.IndexOfAny((byte)'\n', (byte)'\r') >= 0)
        {
            return true;
        }

        int i = value.IndexOf((byte)0xE2);
        while (i >= 0 && i + 2 < value.Length)
        {
            if (value[i + 1] == 0x80 && (value[i + 2] == 0xA8 || value[i + 2] == 0xA9))
            {
                return true;
            }

            int next = value[(i + 1)..].IndexOf((byte)0xE2);
            i = next < 0 ? -1 : i + 1 + next;
        }

        return false;
    }

    private static bool MatchesLiterals(byte[][] literals, ReadOnlySpan<byte> value)
    {
        for (int i = 0; i < literals.Length; i++)
        {
            if (value.SequenceEqual(literals[i]))
            {
                return true;
            }
        }

        return false;
    }

    private static bool MatchesAnchoredLiterals(byte[][] literals, LiteralAnchor[] anchors, ReadOnlySpan<byte> value)
    {
        for (int i = 0; i < literals.Length; i++)
        {
            byte[] literal = literals[i];
            bool matched = anchors[i] switch
            {
                LiteralAnchor.Both => value.SequenceEqual(literal),
                LiteralAnchor.Start => value.StartsWith(literal),
                LiteralAnchor.End => value.EndsWith(literal),
                _ => value.IndexOf(literal) >= 0,
            };

            if (matched)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// <c>^(?=[^SET]+$)(?=(.*\w)).+$</c>, optionally <c>^(?=!+[^SET]+$)...</c>: after any leading <c>!</c>s (when the
    /// form allows them) no byte may be in SET, the value must be non-empty, and some ASCII word character must
    /// occur. Non-ASCII characters are outside any ASCII SET and are never word characters.
    /// </summary>
    private static bool MatchesExcludedClassWithWord(ClassAtom[] atoms, ReadOnlySpan<byte> value)
    {
        // atoms[0]: the excluded set; atoms[0].Min == 1 when leading '!'s are required, 0 otherwise.
        ClassAtom excluded = atoms[0];
        int pos = 0;
        if (excluded.Min == 1)
        {
            while (pos < value.Length && value[pos] == (byte)'!')
            {
                pos++;
            }

            if (pos == 0)
            {
                return false;
            }
        }

        if (pos >= value.Length)
        {
            return false;
        }

        // The trailing .+ excludes line terminators whatever the set says.
        bool word = false;
        for (int i = pos; i < value.Length; i++)
        {
            byte b = value[i];
            if (b < 128)
            {
                if (excluded.Contains(b) || b == (byte)'\n' || b == (byte)'\r')
                {
                    return false;
                }

                word |= (b >= (byte)'0' && b <= (byte)'9') || (b >= (byte)'a' && b <= (byte)'z') || (b >= (byte)'A' && b <= (byte)'Z') || b == (byte)'_';
            }
            else if (b == 0xE2 && i + 2 < value.Length && value[i + 1] == 0x80 && (value[i + 2] == 0xA8 || value[i + 2] == 0xA9))
            {
                return false;
            }
        }

        return word;
    }

    /// <summary>Parses <c>^(a|b|c)$</c>-style anchored alternations of plain literals.</summary>
    private static bool TryParseLiterals(string pattern, out byte[][]? literals)
    {
        literals = null;
        if (pattern.Length < 3 || pattern[0] != '^' || pattern[pattern.Length - 1] != '$')
        {
            return false;
        }

        string body = pattern.Substring(1, pattern.Length - 2);
        if (body.StartsWith("(?:", StringComparison.Ordinal) && body.EndsWith(")", StringComparison.Ordinal))
        {
            body = body.Substring(3, body.Length - 4);
        }
        else if (body.StartsWith("(", StringComparison.Ordinal) && body.EndsWith(")", StringComparison.Ordinal))
        {
            body = body.Substring(1, body.Length - 2);
        }
        else if (body.IndexOf('|') >= 0)
        {
            // ^a|b$ anchors only its first and last alternatives.
            return false;
        }

        if (body.Length == 0 || body.IndexOf('(') >= 0)
        {
            return false;
        }

        string[] parts = body.Split('|');
        var result = new byte[parts.Length][];
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i];
            if (part.Length == 0)
            {
                return false;
            }

            foreach (char c in part)
            {
                if (c >= 128 || !(char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == ':' || c == '/' || c == '@' || c == '#' || c == ',' || c == '=' || c == '%' || c == '!' || c == '~' || c == ' '))
                {
                    return false;
                }
            }

            result[i] = System.Text.Encoding.UTF8.GetBytes(part);
        }

        literals = result;
        return true;
    }

    /// <summary>
    /// Parses <c>^a|b|c$</c>: an ungrouped alternation of plain literals where the anchors bind only to the first and
    /// last alternatives, so <c>^ES5|ES6|ES7$</c> is "starts with ES5, or contains ES6, or ends with ES7".
    /// </summary>
    private static bool TryParseAnchoredLiterals(string pattern, out byte[][]? literals, out LiteralAnchor[]? anchors)
    {
        literals = null;
        anchors = null;
        if (pattern.Length < 2 || pattern.IndexOf('|') < 0 || pattern.IndexOf('(') >= 0 || pattern.IndexOf(')') >= 0)
        {
            return false;
        }

        bool startAnchored = pattern[0] == '^';
        bool endAnchored = pattern[pattern.Length - 1] == '$';
        string body = pattern.Substring(startAnchored ? 1 : 0, pattern.Length - (startAnchored ? 1 : 0) - (endAnchored ? 1 : 0));
        if (body.Length == 0 || body.IndexOf('^') >= 0 || body.IndexOf('$') >= 0)
        {
            return false;
        }

        string[] parts = body.Split('|');
        var result = new byte[parts.Length][];
        var resultAnchors = new LiteralAnchor[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i];
            if (part.Length == 0)
            {
                return false;
            }

            foreach (char c in part)
            {
                if (c >= 128 || !(char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == ':' || c == '/' || c == '@' || c == '#' || c == ',' || c == '=' || c == '%' || c == '!' || c == '~' || c == ' '))
                {
                    return false;
                }
            }

            result[i] = System.Text.Encoding.UTF8.GetBytes(part);
            bool start = startAnchored && i == 0;
            bool end = endAnchored && i == parts.Length - 1;
            resultAnchors[i] = start && end ? LiteralAnchor.Both : start ? LiteralAnchor.Start : end ? LiteralAnchor.End : LiteralAnchor.None;
        }

        literals = result;
        anchors = resultAnchors;
        return true;
    }

    /// <summary>Recognises exactly <c>^(?=[^SET]+$)(?=(.*\w)).+$</c> and <c>^(?=!+[^SET]+$)(?=(.*\w)).+$</c> with an ASCII SET.</summary>
    private static bool TryParseExcludedClassWithWord(string pattern, [NotNullWhen(true)] out ClassAtom[]? atoms)
    {
        atoms = null;
        const string Tail = "]+$)(?=(.*\\w)).+$";
        if (!pattern.EndsWith(Tail, StringComparison.Ordinal))
        {
            return false;
        }

        int bangs;
        if (pattern.StartsWith("^(?=[^", StringComparison.Ordinal))
        {
            bangs = 0;
        }
        else if (pattern.StartsWith("^(?=!+[^", StringComparison.Ordinal))
        {
            bangs = 1;
        }
        else
        {
            return false;
        }

        int start = bangs == 0 ? 6 : 8;
        int end = pattern.Length - Tail.Length;
        if (end <= start)
        {
            return false;
        }

        ulong bits0 = 0;
        ulong bits1 = 0;
        if (!TryParseClass(pattern.AsSpan(start, end - start), ref bits0, ref bits1))
        {
            return false;
        }

        atoms = [new ClassAtom(bits0, bits1, bangs, bangs)];
        return true;
    }

    private const int MaxAlternatives = 64;

    /// <summary>
    /// Parses <c>sequence ('|' sequence)*</c> up to <paramref name="end"/> or an unmatched <c>)</c>. At the top level
    /// an alternation is refused: in <c>^a|b$</c> only the first alternative is anchored at the start.
    /// </summary>
    private static bool TryParseAlternation(string pattern, ref int i, int end, int depth, [NotNullWhen(true)] out List<List<ClassAtom>>? alternatives)
    {
        alternatives = null;
        var all = new List<List<ClassAtom>>();
        while (true)
        {
            if (!TryParseSequence(pattern, ref i, end, depth, out List<List<ClassAtom>>? sequence))
            {
                return false;
            }

            all.AddRange(sequence);
            if (all.Count > MaxAlternatives)
            {
                return false;
            }

            if (i < end && pattern[i] == '|')
            {
                if (depth == 0)
                {
                    return false;
                }

                i++;
                continue;
            }

            break;
        }

        alternatives = all;
        return true;
    }

    /// <summary>Parses atoms and groups up to <paramref name="end"/>, <c>|</c> or <c>)</c>; a group multiplies the alternatives so far.</summary>
    private static bool TryParseSequence(string pattern, ref int i, int end, int depth, [NotNullWhen(true)] out List<List<ClassAtom>>? alternatives)
    {
        alternatives = null;
        var current = new List<List<ClassAtom>> { new() };
        while (i < end && pattern[i] != '|' && pattern[i] != ')')
        {
            if (pattern[i] == '(')
            {
                i++;
                if (i + 1 < end && pattern[i] == '?' && pattern[i + 1] == ':')
                {
                    i += 2;
                }
                else if (i < end && pattern[i] == '?')
                {
                    // Lookarounds and named groups stay with the regex.
                    return false;
                }

                if (!TryParseAlternation(pattern, ref i, end, depth + 1, out List<List<ClassAtom>>? group) || i >= end || pattern[i] != ')')
                {
                    return false;
                }

                i++;
                if (i < end && pattern[i] == '?')
                {
                    group.Add([]);
                    i++;
                }
                else if (i < end && pattern[i] == '{')
                {
                    // (…){n} for a small fixed n repeats the group's alternatives n times.
                    int close = pattern.IndexOf('}', i);
                    if (close < 0 || close >= end || !int.TryParse(pattern.Substring(i + 1, close - i - 1), NumberStyles.None, CultureInfo.InvariantCulture, out int times) || times > 8)
                    {
                        return false;
                    }

                    List<List<ClassAtom>> once = group;
                    group = [[]];
                    for (int t = 0; t < times; t++)
                    {
                        if (group.Count * once.Count > MaxAlternatives)
                        {
                            return false;
                        }

                        var repeated = new List<List<ClassAtom>>(group.Count * once.Count);
                        foreach (List<ClassAtom> head in group)
                        {
                            foreach (List<ClassAtom> tail in once)
                            {
                                var combined = new List<ClassAtom>(head.Count + tail.Count);
                                combined.AddRange(head);
                                combined.AddRange(tail);
                                repeated.Add(combined);
                            }
                        }

                        group = repeated;
                    }

                    i = close + 1;
                }

                if (i < end && (pattern[i] == '*' || pattern[i] == '+' || pattern[i] == '{' || pattern[i] == '?'))
                {
                    return false;
                }

                if (current.Count * group.Count > MaxAlternatives)
                {
                    return false;
                }

                var product = new List<List<ClassAtom>>(current.Count * group.Count);
                foreach (List<ClassAtom> head in current)
                {
                    foreach (List<ClassAtom> tail in group)
                    {
                        var combined = new List<ClassAtom>(head.Count + tail.Count);
                        combined.AddRange(head);
                        combined.AddRange(tail);
                        product.Add(combined);
                    }
                }

                current = product;
                continue;
            }

            if (!TryParseAtom(pattern, ref i, end, out ClassAtom atom))
            {
                return false;
            }

            foreach (List<ClassAtom> alternative in current)
            {
                alternative.Add(atom);
            }
        }

        alternatives = current;
        return true;
    }

    /// <summary>Parses one class, escape, literal or <c>.</c> with its quantifier.</summary>
    private static bool TryParseAtom(string pattern, ref int i, int end, out ClassAtom atom)
    {
        atom = default;
        ulong bits0 = 0;
        ulong bits1 = 0;
        NonAscii extra = NonAscii.None;
        byte[]? rune = null;
        char c = pattern[i];
        if (c == '[')
        {
            int close = FindClassEnd(pattern, i + 1);
            if (close < 0 || close > end - 1)
            {
                return false;
            }

            bool negated = i + 1 < close && pattern[i + 1] == '^';
            if (!TryParseClass(pattern.AsSpan(i + (negated ? 2 : 1), close - i - (negated ? 2 : 1)), ref bits0, ref bits1, ref extra))
            {
                return false;
            }

            if (negated)
            {
                bits0 = ~bits0;
                bits1 = ~bits1;
                extra = NonAscii.All & ~extra;
            }

            i = close + 1;
        }
        else if (c == '\\')
        {
            if (i + 1 >= end)
            {
                return false;
            }

            char e = pattern[i + 1];
            if (!TryAddEscape(e, ref bits0, ref bits1, ref extra))
            {
                return false;
            }

            i += 2;
        }
        else if (c == '.')
        {
            ClassAtom dot = ClassAtom.Dot(1, 1);
            bits0 = dot.Bits0;
            bits1 = dot.Bits1;
            extra = dot.Extra;
            i++;
        }
        else if (c >= 32 && c < 127 && c != '^' && c != '$' && c != '|' && c != '?' && c != '*' && c != '+' && c != '(' && c != ')' && c != '[' && c != ']' && c != '{' && c != '}')
        {
            Set(c, ref bits0, ref bits1);
            i++;
        }
        else if (c >= 128)
        {
            // A literal outside ASCII: exactly that character.
            int codePoint;
            if (char.IsHighSurrogate(c) && i + 1 < end && char.IsLowSurrogate(pattern[i + 1]))
            {
                codePoint = char.ConvertToUtf32(c, pattern[i + 1]);
                i += 2;
            }
            else if (char.IsSurrogate(c))
            {
                return false;
            }
            else
            {
                codePoint = c;
                i++;
            }

            rune = System.Text.Encoding.UTF8.GetBytes(char.ConvertFromUtf32(codePoint));
        }
        else
        {
            return false;
        }

        int min = 1;
        int max = 1;
        if (i < end)
        {
            char q = pattern[i];
            if (q == '*')
            {
                min = 0;
                max = -1;
                i++;
            }
            else if (q == '+')
            {
                min = 1;
                max = -1;
                i++;
            }
            else if (q == '?')
            {
                min = 0;
                max = 1;
                i++;
            }
            else if (q == '{')
            {
                int close = pattern.IndexOf('}', i);
                if (close < 0 || close >= end)
                {
                    return false;
                }

                string inner = pattern.Substring(i + 1, close - i - 1);
                int comma = inner.IndexOf(',');
                if (comma < 0)
                {
                    if (!int.TryParse(inner, NumberStyles.None, CultureInfo.InvariantCulture, out min))
                    {
                        return false;
                    }

                    max = min;
                }
                else
                {
                    if (!int.TryParse(inner.Substring(0, comma), NumberStyles.None, CultureInfo.InvariantCulture, out min))
                    {
                        return false;
                    }

                    string upper = inner.Substring(comma + 1);
                    if (upper.Length == 0)
                    {
                        max = -1;
                    }
                    else if (!int.TryParse(upper, NumberStyles.None, CultureInfo.InvariantCulture, out max) || max < min)
                    {
                        return false;
                    }
                }

                i = close + 1;
            }

            // A lazy or possessive suffix changes nothing for an anchored match but is left to the regex.
            if (i < end && (pattern[i] == '?' || pattern[i] == '+'))
            {
                return false;
            }
        }

        atom = new ClassAtom(bits0, bits1, min, max, extra, rune);
        return true;
    }

    /// <summary>
    /// The index of the <c>]</c> closing a class whose body starts at <paramref name="from"/>, skipping escapes. In
    /// ECMA-262 a <c>]</c> closes the class wherever it stands, so <c>[]</c> is a class with no member and
    /// <c>[^]</c> is every character.
    /// </summary>
    private static int FindClassEnd(string pattern, int from)
    {
        int i = from;
        for (; i < pattern.Length; i++)
        {
            if (pattern[i] == '\\')
            {
                i++;
            }
            else if (pattern[i] == ']')
            {
                return i;
            }
        }

        return -1;
    }

    private static bool TryParseClass(ReadOnlySpan<char> body, ref ulong bits0, ref ulong bits1)
    {
        NonAscii extra = NonAscii.None;
        return TryParseClass(body, ref bits0, ref bits1, ref extra) && extra == NonAscii.None;
    }

    private static bool TryParseClass(ReadOnlySpan<char> body, ref ulong bits0, ref ulong bits1, ref NonAscii extra)
    {
        if (body.Length == 0)
        {
            return false;
        }

        int i = 0;
        while (i < body.Length)
        {
            char c = body[i];
            char low;
            if (c == '\\')
            {
                if (i + 1 >= body.Length)
                {
                    return false;
                }

                char e = body[i + 1];
                char control = e switch
                {
                    't' => '\t',
                    'n' => '\n',
                    'v' => '\v',
                    'f' => '\f',
                    'r' => '\r',
                    _ => '\0',
                };
                if (control != '\0')
                {
                    // A control escape is one character, and a range can start with it: [\t-\r], [\f-z].
                    low = control;
                    i += 2;
                }
                else if (char.IsLetter(e))
                {
                    if (!TryAddEscape(e, ref bits0, ref bits1, ref extra))
                    {
                        return false;
                    }

                    i += 2;
                    continue;
                }
                else
                {
                    // An escaped digit is not that digit: \0 is U+0000, and the others are octal escapes.
                    if (e >= 128 || (e >= '0' && e <= '9'))
                    {
                        return false;
                    }

                    low = e;
                    i += 2;
                }
            }
            else if (c >= 128)
            {
                return false;
            }
            else
            {
                // A bare '[' inside a class is a literal in ECMA-262.
                low = c;
                i++;
            }

            if (i + 1 < body.Length && body[i] == '-')
            {
                char high = body[i + 1];
                if (high == '\\' || high >= 128 || high < low)
                {
                    return false;
                }

                for (char r = low; r <= high; r++)
                {
                    Set(r, ref bits0, ref bits1);
                }

                i += 2;
            }
            else
            {
                Set(low, ref bits0, ref bits1);
            }
        }

        return true;
    }

    /// <summary>Adds an escape's characters: the ECMA-262 classes (<c>\d \w \s</c> and their negations, ASCII except for the <c>\s</c> spaces), the control escapes, or a literal.</summary>
    private static bool TryAddEscape(char e, ref ulong bits0, ref ulong bits1, ref NonAscii extra)
    {
        ulong d0 = 0;
        ulong d1 = 0;
        switch (e)
        {
            case 'd':
            case 'D':
                for (char r = '0'; r <= '9'; r++)
                {
                    Set(r, ref d0, ref d1);
                }

                break;
            case 'w':
            case 'W':
                for (char r = '0'; r <= '9'; r++)
                {
                    Set(r, ref d0, ref d1);
                }

                for (char r = 'a'; r <= 'z'; r++)
                {
                    Set(r, ref d0, ref d1);
                }

                for (char r = 'A'; r <= 'Z'; r++)
                {
                    Set(r, ref d0, ref d1);
                }

                Set('_', ref d0, ref d1);
                break;
            case 's':
            case 'S':
                Set('\t', ref d0, ref d1);
                Set('\n', ref d0, ref d1);
                Set('\v', ref d0, ref d1);
                Set('\f', ref d0, ref d1);
                Set('\r', ref d0, ref d1);
                Set(' ', ref d0, ref d1);
                break;
            case 'n':
                Set('\n', ref bits0, ref bits1);
                return true;
            case 'r':
                Set('\r', ref bits0, ref bits1);
                return true;
            case 't':
                Set('\t', ref bits0, ref bits1);
                return true;
            case 'v':
                Set('\v', ref bits0, ref bits1);
                return true;
            case 'f':
                Set('\f', ref bits0, ref bits1);
                return true;
            default:
                if (e < 128 && !char.IsLetterOrDigit(e))
                {
                    Set(e, ref bits0, ref bits1);
                    return true;
                }

                return false;
        }

        if (char.IsLower(e))
        {
            bits0 |= d0;
            bits1 |= d1;
            if (e == 's')
            {
                extra |= NonAscii.Spaces | NonAscii.LineSeparators;
            }
        }
        else
        {
            bits0 |= ~d0;
            bits1 |= ~d1;
            extra |= e == 'S' ? NonAscii.Others : NonAscii.All;
        }

        return true;
    }

    private static void Set(char c, ref ulong bits0, ref ulong bits1)
    {
        if (c < 64)
        {
            bits0 |= 1UL << c;
        }
        else
        {
            bits1 |= 1UL << (c - 64);
        }
    }

    private static bool TryParseRange(string pattern, out int min, out int max)
    {
        // ^.{m,n}$
        min = 0;
        max = 0;
        if (!pattern.StartsWith("^.{", StringComparison.Ordinal) || !pattern.EndsWith("}$", StringComparison.Ordinal))
        {
            return false;
        }

        string inner = pattern[3..^2];
        int comma = inner.IndexOf(',');
        if (comma < 0)
        {
            return false;
        }

        return int.TryParse(inner.Substring(0, comma), NumberStyles.Integer, CultureInfo.InvariantCulture, out min) && int.TryParse(inner.Substring(comma + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out max);
    }

#if STJ
    /// <summary>
    /// The translation of a pattern, or why it is not a valid ECMA-262 pattern, or that it is over a limit of size
    /// (see <see cref="TranslationCache"/>).
    /// </summary>
    private sealed class Translation(string? translated, bool unicode, string? error, bool tooLarge)
    {
        public string? Translated { get; } = translated;

        public bool Unicode { get; } = unicode;

        public string? Error { get; } = error;

        public bool TooLarge { get; } = tooLarge;
    }

    /// <summary>The key of <see cref="RegexCache"/>: a pattern, the options and the timeout it is constructed with.</summary>
    private sealed class RegexKey(string pattern, RegexOptions options, TimeSpan timeout) : IEquatable<RegexKey>
    {
        private readonly string pattern = pattern;
        private readonly RegexOptions options = options;
        private readonly TimeSpan timeout = timeout;

        public bool Equals(RegexKey? other)
        {
            return other is not null
                && this.options == other.options
                && this.timeout == other.timeout
                && string.Equals(this.pattern, other.pattern, StringComparison.Ordinal);
        }

        public override bool Equals(object? obj) => this.Equals(obj as RegexKey);

        public override int GetHashCode()
        {
            // No generic helper, so nothing is compiled by the JIT for it (see RegexCache).
            return unchecked((StringComparer.Ordinal.GetHashCode(this.pattern) * 31) + ((int)this.options * 17) + this.timeout.Ticks.GetHashCode());
        }
    }
#else
    /// <summary>A pattern compiled: its regular expression, or the message of why it has none.</summary>
    private sealed class CompiledPattern(EcmaRegex? regex, string? error)
    {
        public EcmaRegex? Regex { get; } = regex;

        public string? Error { get; } = error;
    }

    /// <summary>
    /// The key of <see cref="CompiledCache"/>: a pattern, and the edition, version of Unicode and timeout it is
    /// compiled with.
    /// </summary>
    private sealed class CompiledKey(string pattern, EcmaRegexEdition edition, EcmaRegexUnicodeVersion unicodeVersion, TimeSpan timeout) : IEquatable<CompiledKey>
    {
        private readonly string pattern = pattern;
        private readonly EcmaRegexEdition edition = edition;
        private readonly EcmaRegexUnicodeVersion unicodeVersion = unicodeVersion;
        private readonly TimeSpan timeout = timeout;

        public bool Equals(CompiledKey? other)
        {
            return other is not null
                && this.edition == other.edition
                && this.unicodeVersion == other.unicodeVersion
                && this.timeout == other.timeout
                && string.Equals(this.pattern, other.pattern, StringComparison.Ordinal);
        }

        public override bool Equals(object? obj) => this.Equals(obj as CompiledKey);

        public override int GetHashCode()
        {
            // No generic helper, so nothing is compiled by the JIT for it (see CompiledCache).
            return unchecked((StringComparer.Ordinal.GetHashCode(this.pattern) * 31) + ((int)this.edition * 17) + ((int)this.unicodeVersion * 7) + this.timeout.Ticks.GetHashCode());
        }
    }
#endif
}

/// <summary>
/// A reference to a child schema node together with its evaluation-path segment.
/// </summary>
internal struct ChildRef
{
    public static readonly ChildRef None = new(-1, null);

    public ChildRef(int node, byte[]? path)
    {
        this.Node = node;
        this.Path = path;
        this.FastNode = node;
    }

    public int Node;

    /// <summary>
    /// The evaluation path segment to report in collecting mode when the child is reached through elided pure
    /// <c>$ref</c> hops (<see cref="Path"/> followed by one <c>$ref</c> per hop), or <see langword="null"/> when
    /// <see cref="Path"/> applies.
    /// </summary>
    public byte[]? CollectingPath;

    /// <summary>The evaluation path segment (without leading slash), e.g. "properties/foo".</summary>
    public byte[]? Path;

    /// <summary>
    /// The node to evaluate in flag mode: pure <c>$ref</c> nodes are elided so evaluation jumps straight to the target.
    /// </summary>
    public int FastNode;

    public readonly bool IsPresent => this.Node >= 0;
}

/// <summary>
/// An entry in the compiled properties map.
/// </summary>
internal sealed class PropertyEntry
{
    public byte[] Name = [];

    public ChildRef Schema = ChildRef.None;

    /// <summary>The index of the bit set when the property is seen, or -1.</summary>
    public int SeenBit = -1;

    /// <summary>Whether the property is listed in <c>required</c>.</summary>
    public bool IsRequired;

    /// <summary>
    /// When the child is a type-only leaf, its type mask, so the object loops test the token type in place of a call;
    /// <see cref="TypeMask.None"/> otherwise. Derived from the graph (see <c>SchemaCompiler.ComputeObjectDetails</c>).
    /// </summary>
    public TypeMask InlineType;

    /// <summary>Whether <see cref="InlineType"/> uses draft 4's lexical integer test.</summary>
    public bool InlineLexical;

    /// <summary>Whether the child is the schema <c>true</c> (nothing to evaluate). Derived from the graph.</summary>
    public bool InlineTrue;

    /// <summary>When the child is a leaf whose only assertion is an <c>enum</c> of strings (with at most <c>type: string</c>), that set. Derived from the graph.</summary>
    public Utf8NameMap<object>? InlineEnum;

    /// <summary>The child's string when it is a string-const leaf, compared in place of a call.</summary>
    public byte[]? InlineConst;
}

/// <summary>
/// What the strict object loop does with one known property, as a value: the seen bit, a type mask to test in place,
/// a string set or string const to test in place, or a child node to dispatch on (-1 for none).
/// </summary>
internal readonly struct StrictEntry(int seenBit, TypeMask mask, bool lexical, Utf8NameMap<object>? set, int child, bool nestedObject = false, byte[]? constBytes = null, int minLength = -1, int maxLength = -1, TypeMask lengthMask = TypeMask.None, ushort childDecided = 0, ushort childAccepts = 0, bool undeclared = false)
{
    /// <summary>
    /// Whether the name is in the property map only so that it is seen (it is named by <c>required</c> or a
    /// dependency) and <c>properties</c> does not declare it. The entry then tests nothing itself, and the value
    /// takes what an unknown name takes: the pattern properties, and <c>additionalProperties</c> when none match.
    /// </summary>
    public readonly bool Undeclared = undeclared;

    /// <summary>
    /// For a <see cref="Child"/>, the token types whose result its type alone decides (no keyword applies to that
    /// kind of value): the loop decides those in place, by <see cref="ChildAccepts"/>, without entering the child.
    /// </summary>
    public readonly ushort ChildDecided = childDecided;

    /// <summary>Of <see cref="ChildDecided"/>, the token types the child accepts.</summary>
    public readonly ushort ChildAccepts = childAccepts;

    /// <summary>The child's <c>minLength</c> when it is a string-length leaf (tested in place of a call), else -1.</summary>
    public readonly int MinLength = minLength;

    /// <summary>The child's <c>maxLength</c> when it is a string-length leaf (tested in place of a call), else -1.</summary>
    public readonly int MaxLength = maxLength;

    /// <summary>
    /// Whether the entry is a string-length leaf. It has no <see cref="TokenBits"/> and no <see cref="Child"/>, so
    /// the loops reach it only after the branches the other kinds take, and its type is <see cref="LengthTokenBits"/>.
    /// </summary>
    public readonly bool LengthBounded = minLength >= 0 || maxLength >= 0;

    /// <summary>A string-length leaf's type as token bits (0 for no type).</summary>
    public readonly ushort LengthTokenBits = TokenBitsOf(lengthMask);

    /// <summary>Whether a string-length leaf's type admits a number token only when it is an integer.</summary>
    public readonly bool LengthIntegerOnly = (lengthMask & TypeMask.Integer) != 0 && (lengthMask & TypeMask.Number) == 0;

    /// <summary>The child's string when it is a string-const leaf (compared in place of a call).</summary>
    public readonly byte[]? ConstBytes = constBytes;

    /// <summary>Whether <see cref="Child"/> is a strict object the loop enters without its prologue when the value is an object.</summary>
    public readonly bool NestedObject = nestedObject;

    /// <summary>The entry without <see cref="NestedObject"/>: its child is then entered through its plan.</summary>
    /// <returns>The entry.</returns>
    public StrictEntry WithoutNestedObject()
    {
        StrictEntry copy = this;
        System.Runtime.CompilerServices.Unsafe.AsRef(in copy.NestedObject) = false;
        return copy;
    }

    public readonly int SeenBit = seenBit;
    public readonly TypeMask Mask = mask;
    public readonly bool Lexical = lexical;
    public readonly Utf8NameMap<object>? Set = set;
    public readonly int Child = child;

    /// <summary>The token types <see cref="Mask"/> accepts, one bit per <see cref="JsonTokenType"/> value; 0 when there is no type to test.</summary>
    public readonly ushort TokenBits = TokenBitsOf(mask);

    /// <summary>Whether a number token must also be an integer (the mask has integer but not number).</summary>
    public readonly bool IntegerOnly = (mask & TypeMask.Integer) != 0 && (mask & TypeMask.Number) == 0;

    /// <summary>The token bits a type mask accepts: a number token for number or integer, both booleans for boolean.</summary>
    public static ushort TokenBitsOf(TypeMask mask)
    {
        int bits = 0;
        if ((mask & TypeMask.String) != 0)
        {
            bits |= 1 << (int)JsonTokenType.String;
        }

        if ((mask & TypeMask.Object) != 0)
        {
            bits |= 1 << (int)JsonTokenType.StartObject;
        }

        if ((mask & TypeMask.Array) != 0)
        {
            bits |= 1 << (int)JsonTokenType.StartArray;
        }

        if ((mask & (TypeMask.Number | TypeMask.Integer)) != 0)
        {
            bits |= 1 << (int)JsonTokenType.Number;
        }

        if ((mask & TypeMask.Boolean) != 0)
        {
            bits |= (1 << (int)JsonTokenType.True) | (1 << (int)JsonTokenType.False);
        }

        if ((mask & TypeMask.Null) != 0)
        {
            bits |= 1 << (int)JsonTokenType.Null;
        }

        return (ushort)bits;
    }
}

/// <summary>
/// A <c>patternProperties</c> entry.
/// </summary>
internal sealed class PatternPropertyEntry
{
    public PatternMatcher Matcher = null!;

    public ChildRef Schema;

    public byte[] Name = [];
}

/// <summary>
/// A <c>dependencies</c>/<c>dependentRequired</c>/<c>dependentSchemas</c> entry.
/// </summary>
internal sealed class DependencyEntry
{
    public byte[] Name = [];

    /// <summary>The dependency property name as text, for messages.</summary>
    public string NameText = string.Empty;

    public int SeenBit;

    public int[] RequiredSeenBits = [];

    public byte[][] RequiredNames = [];

    public ChildRef Schema = ChildRef.None;

    /// <summary>The keyword that declared the dependency: <c>dependencies</c>, <c>dependentRequired</c> or <c>dependentSchemas</c>.</summary>
    public DependencyKeyword Keyword;

    /// <summary>The keyword's name, for result paths.</summary>
    public ReadOnlySpan<byte> KeywordName => this.Keyword switch
    {
        DependencyKeyword.DependentRequired => "dependentRequired"u8,
        DependencyKeyword.DependentSchemas => "dependentSchemas"u8,
        _ => "dependencies"u8,
    };
}

/// <summary>
/// The keyword that declared a <see cref="DependencyEntry"/>.
/// </summary>
internal enum DependencyKeyword : byte
{
    Dependencies,
    DependentRequired,
    DependentSchemas,
}

/// <summary>
/// A dynamic reference resolved against the dynamic scope at evaluation time.
/// </summary>
internal sealed class DynamicRefTarget
{
    public string Anchor = string.Empty;

    /// <summary>The node used when no resource in the dynamic scope has the anchor.</summary>
    public int FallbackNode = -1;

    /// <summary>Resource id to node id. Indexed by resource id; -1 where the resource has no such anchor.</summary>
    public int[] NodeByResource = [];

    /// <summary>
    /// When every entry point that can reach the reference starts in a resource that defines the anchor, the
    /// outermost scope decides on every path and the target is a function of the entry resource alone: this table,
    /// indexed by entry resource id, gives it, and the evaluator keeps no dynamic scope for the reference.
    /// </summary>
    public int[]? NodeByEntryResource;

    /// <summary>Gets a value indicating whether the reference needs the dynamic scope at evaluation time.</summary>
    public bool NeedsScope => this.NodeByEntryResource is null;

    public byte[] PathSegment = [];

    public bool IsRecursive;
}

/// <summary>
/// Pre-computed branch selection for oneOf/anyOf keyed on a string-valued property of the instance.
/// </summary>
internal sealed class Discriminator
{
    /// <summary>The property name (unescaped UTF-8).</summary>
    public byte[] PropertyName = [];

    /// <summary>Branch indices to evaluate for each known discriminator value.</summary>
    public Utf8NameMap<int[]> KnownValues = null!;

    /// <summary>Branch indices to evaluate for a string value not in any set.</summary>
    public int[] UnknownString = [];

    /// <summary>Branch indices to evaluate when the property has a value of a kind no branch keys on (object, array, null).</summary>
    public int[] NonString = [];

    /// <summary>Every branch: the choice when the value is a number whose text is not canonical, since it may equal any keyed number.</summary>
    public int[] AllBranches = [];

    /// <summary>Whether every branch requires the property, so its absence fails all branches.</summary>
    public bool AllRequire;

    /// <summary>Key tag for a string value; keys are the tag byte followed by the value's UTF-8.</summary>
    public const byte StringTag = (byte)'s';

    /// <summary>Key tag for a canonical integer value (the digits with an optional sign).</summary>
    public const byte NumberTag = (byte)'n';

    /// <summary>Key tag for a boolean value (<c>true</c> or <c>false</c>).</summary>
    public const byte BooleanTag = (byte)'b';

    /// <summary>Key tag for <c>null</c>; the value bytes are <c>null</c>.</summary>
    public const byte NullTag = (byte)'z';
}

/// <summary>
/// An annotation-only keyword whose raw JSON value is reported when collecting results.
/// </summary>
internal sealed class AnnotationEntry
{
    public byte[] Keyword = [];

    public byte[] RawJson = [];

    /// <summary>When set, the annotation is only produced for string instances.</summary>
    public bool StringsOnly;
}

/// <summary>
/// A constant or enum value element.
/// </summary>
internal readonly struct ConstantValue
{
    public ConstantValue(IJsonDocument document, int index, JsonTokenType tokenType)
    {
        this.Document = document;
        this.Index = index;
        this.TokenType = tokenType;
    }

    public IJsonDocument Document { get; }

    public int Index { get; }

    public JsonTokenType TokenType { get; }
}

/// <summary>
/// A compiled subschema.
/// </summary>
/// <summary>
/// Keyword-presence and structural flags of a node packed into one word so that node entry tests a single field.
/// Computed by the compiler's final pass from the individual fields, which remain the source of truth.
/// </summary>
[Flags]
internal enum NodeFlags : uint
{
    None = 0,
    AlwaysTrue = 1u << 0,
    AlwaysFalse = 1u << 1,
    HasType = 1u << 2,
    HasConst = 1u << 3,
    HasEnum = 1u << 4,
    HasNumberKeywords = 1u << 5,
    HasStringKeywords = 1u << 6,
    HasObjectKeywords = 1u << 7,
    HasArrayKeywords = 1u << 8,
    HasInPlaceApplicators = 1u << 9,
    HasUnevaluatedProperties = 1u << 10,
    HasUnevaluatedItems = 1u << 11,
    HasAnnotations = 1u << 12,
    TracksProperties = 1u << 13,
    TracksItems = 1u << 14,

    /// <summary>The node lies on a cycle of in-place applicators, so entering it needs the runaway guard.</summary>
    InPlaceCycle = 1u << 15,
    Draft4 = 1u << 16,

    AlwaysBoolean = AlwaysTrue | AlwaysFalse,
    ValueKeywords = HasType | HasConst | HasEnum,
}

/// <summary>
/// The fused flag-mode evaluation routine selected for a node at compile time. Child entry sites dispatch on this
/// once instead of testing keyword flags on every entry (the runtime analogue of Blaze's instruction selection).
/// Collecting mode and in-place entry with a live evaluated bitset always use the general path.
/// </summary>
internal enum NodePlan : byte
{
    /// <summary>The general keyword-by-keyword path (<c>Evaluator.Eval</c>).</summary>
    General = 0,

    /// <summary>The boolean schema <c>true</c>.</summary>
    AlwaysTrue,

    /// <summary>The boolean schema <c>false</c>.</summary>
    AlwaysFalse,

    /// <summary>Only local keywords (type/const/enum/number/string).</summary>
    Leaf,

    /// <summary><c>type: array</c> with leaf items and length bounds only.</summary>
    SimpleArray,

    /// <summary>Optional <c>type</c> plus <c>items</c> and length bounds only; items may be any plan.</summary>
    ArrayItems,

    /// <summary>Optional <c>type</c> plus properties/required/additionalProperties/property-count bounds only.</summary>
    Object,

    /// <summary>
    /// An <see cref="Object"/> without pattern properties or dependencies and with at most 64 seen bits: one loop that
    /// looks each name up (or, for an object with only <c>additionalProperties</c>, skips the lookup) and tests the
    /// value's token type where the child is a type-only leaf, dispatching on the child's plan otherwise, then one
    /// mask test for <c>required</c>.
    /// </summary>
    StrictObject,

    /// <summary>A bare <c>$dynamicRef</c>: resolved against the dynamic scope at the entry site and dispatched directly.</summary>
    DynamicRef,

    /// <summary>A node whose only assertion is one in-place child (a lone <c>allOf</c> branch or <c>$ref</c>): flag mode goes straight to <see cref="SchemaNode.ForwardNode"/>.</summary>
    Forward,

    /// <summary>A node whose only keyword is an <c>anyOf</c>/<c>oneOf</c> of type-only branches: one mask test (<see cref="SchemaNode.InPlaceUnionMask"/>).</summary>
    TypeUnion,

    /// <summary>A node whose only keyword is an <c>anyOf</c>/<c>oneOf</c> with disjoint branch types: the token type selects the branch (<see cref="SchemaNode.InPlaceDispatch"/>).</summary>
    TypeDispatch,

    /// <summary>One pass over an object for a schema whose object semantics are spread over in-place applicators; see <see cref="FusedObject"/>.</summary>
    FusedObject,

    /// <summary>
    /// Type and object keywords through their plan (<see cref="SchemaNode.ConditionalOwnPlan"/>), then <c>if</c> and the
    /// branch it selects as children: the shape of a decision tree too large to fuse, without the general path's bookkeeping.
    /// </summary>
    Conditional,

    /// <summary>
    /// The node's own type, value, object or array keywords through their plan (<see cref="SchemaNode.ConditionalOwnPlan"/>),
    /// then its in-place applicators as fast-mode children, instead of the general keyword-by-keyword path.
    /// </summary>
    Composite,

    /// <summary>
    /// The node has a generated method (<see cref="SchemaNode.Generated"/>), which flag mode calls. Only the node
    /// copies of a schema that runtime codegen has compiled carry it: never a compiled program's own nodes, nor an image.
    /// </summary>
    Generated,
}

internal sealed class SchemaNode
{
    /// <summary>The number of 64-bit words of seen/evaluated bits the evaluator keeps on the stack before renting (256 properties or items).</summary>
    public const int InlineBitWords = 4;

    public int Id;
    public int ResourceId;
    public JsonSchemaDialect Dialect;

#if NET && !STJ
    /// <summary>The node's generated method, under <see cref="NodePlan.Generated"/>.</summary>
    public CodeGeneration.NodeValidator? Generated;

    /// <summary>A copy of the node that shares its tables: what runtime codegen changes in place of the program's node.</summary>
    /// <returns>The copy.</returns>
    public SchemaNode ShallowClone() => (SchemaNode)this.MemberwiseClone();
#endif

    public bool AlwaysTrue;
    public bool AlwaysFalse;

    /// <summary>The node consists solely of a <c>type</c> keyword (plus annotations), so flag-mode evaluation is a token-type test.</summary>
    public bool IsTypeOnly;

    /// <summary>
    /// The node has only local keywords (type, const, enum, number and string constraints): no applicators, no
    /// object/array keywords, no references. Flag mode evaluates it without the node-entry bookkeeping.
    /// </summary>
    public bool IsLeaf;

    /// <summary>
    /// The node is an array of leaf items with optional size bounds (and nothing else), so flag mode can run
    /// a fused loop without per-item node entry (Blaze's LoopItemsTypeStrict family).
    /// </summary>
    public bool IsSimpleArray;

    public bool TracksProperties;
    public bool TracksItems;

    /// <summary>The node (or an in-place descendant) can mark object properties as evaluated.</summary>
    public bool MarksProperties;

    /// <summary>The node (or an in-place descendant) can mark array items as evaluated.</summary>
    public bool MarksItems;

    public byte[] SchemaLocation = [];

    // Summary flags
    public bool HasNumberKeywords;
    public bool HasStringKeywords;
    public bool HasObjectKeywords;
    public bool HasArrayKeywords;
    public bool HasInPlaceApplicators;

    /// <summary>Set when the node is part of a cycle of in-place applicators (see <see cref="NodeFlags.InPlaceCycle"/>).</summary>
    public bool InPlaceCycle;

    /// <summary>The packed flags; see <see cref="NodeFlags"/>.</summary>
    public NodeFlags Flags;

    /// <summary>The fused flag-mode routine for this node; see <see cref="NodePlan"/>.</summary>
    public NodePlan Plan;

    /// <summary>The fused object plan (flag mode), when the node's object semantics fuse into one pass.</summary>
    public FusedObject? Fused;
    public bool HasSeenBits;

    // type
    public bool HasType;
    public TypeMask Type;

#if !STJ
    /// <summary>The message reported for the <c>type</c> keyword (match or mismatch), mirroring generated models.</summary>
    public JsonSchemaMessageProvider? TypeMessage;
#endif

    // const / enum
    public bool HasConst;
    public ConstantValue Const;
    public byte[]? ConstString;

    /// <summary>The <c>const</c> value as message text: the JSON literal for numbers, the string for strings.</summary>
    public string? ConstText;
    public NumberValue? ConstNumber;
    public ConstantValue[]? Enum;
    public Utf8NameMap<object>? EnumStrings;
    public bool EnumAllStrings;

    // number
    public NumberValue? Minimum;
    public NumberValue? Maximum;
    public NumberValue? ExclusiveMinimum;
    public NumberValue? ExclusiveMaximum;
    public DivisorValue? MultipleOf;

    // string
    public int MinLength = -1;
    public int MaxLength = -1;
    public PatternMatcher? Pattern;
    public FormatKind Format;
    public bool AssertFormat;

    /// <summary>When set with <see cref="AssertFormat"/>, a non-conforming value is reported as a warning rather than a failure.</summary>
    public bool WarnFormat;

    /// <summary>
    /// For a node that is nothing but a <c>$ref</c>, the node its chain of pure references ends at (or -1): results
    /// are reported against that node, as generated models do for reduced types.
    /// </summary>
    public int ElidedTarget = -1;
    public ContentKind Content;
    public bool AssertContent;

    // object
    public Utf8NameMap<PropertyEntry>? Properties;

    /// <summary>When set, flag-mode evaluation looks each entry up by name instead of enumerating the instance.</summary>
    public PropertyEntry[]? UnrolledProperties;
    public int SeenBitCount;
    public int[]? RequiredSeenBits;

    /// <summary>The required seen bits as one word when there are at most 64 of them. Derived from the graph.</summary>
    public ulong RequiredMask;

    /// <summary>Whether <c>additionalProperties</c> is <c>false</c>: an unknown name fails the object. Derived from the graph.</summary>
    public bool AdditionalRejects;

    /// <summary>The <c>additionalProperties</c> schema's type mask when it is a type-only leaf, else <see cref="TypeMask.None"/>. Derived from the graph.</summary>
    public TypeMask AdditionalInlineType;

    public bool AdditionalInlineLexical;

    /// <summary>The node to evaluate unknown names' values against when <c>additionalProperties</c> is a schema that is neither <c>true</c>, <c>false</c> nor a type-only leaf; -1 otherwise. Derived from the graph.</summary>
    public int AdditionalFastNode = -1;

    /// <summary>The strict loop's per-property resolutions, parallel to <see cref="Properties"/>' values. Derived from the graph.</summary>
    public StrictEntry[]? StrictEntries;

    /// <summary>For an object whose only name test is one pattern property: that pattern's in-place resolution, one element.</summary>
    public StrictEntry[]? PatternMap;

    /// <summary>For an array with prefix items: each position's in-place resolution, then the rest's as the last element.</summary>
    public StrictEntry[]? PrefixEntries;

    /// <summary>The additional-properties resolution in the same form, for unknown names. Derived from the graph.</summary>
    public StrictEntry AdditionalEntry;
    public byte[][]? RequiredNames;
    public PatternPropertyEntry[]? PatternProperties;
    public ChildRef AdditionalProperties = ChildRef.None;
    public ChildRef PropertyNames = ChildRef.None;
    public ChildRef UnevaluatedProperties = ChildRef.None;
    public int MinProperties = -1;
    public int MaxProperties = -1;
    public DependencyEntry[]? Dependencies;

    // array
    public ChildRef[]? PrefixItems;
    public ChildRef Items = ChildRef.None;
    public ChildRef Contains = ChildRef.None;
    public int MinContains = 1;
    public int MaxContains = -1;
    public bool UniqueItems;
    public int MinItems = -1;
    public int MaxItems = -1;
    public ChildRef UnevaluatedItems = ChildRef.None;
    public bool ContainsMarksEvaluated;

    // in-place applicators
    public ChildRef Ref = ChildRef.None;
    public DynamicRefTarget? DynamicRef;
    public ChildRef[]? AllOf;
    public ChildRef[]? AnyOf;
    public ChildRef[]? OneOf;
    public Discriminator? AnyOfDiscriminator;
    public Discriminator? OneOfDiscriminator;

    /// <summary>
    /// For an <c>anyOf</c> whose branches assert disjoint types: the branch index for each <see cref="JsonTokenType"/>
    /// value, or -1 where no branch accepts the type. Derived from the graph (not stored in images).
    /// </summary>
    public int[]? AnyOfTypeDispatch;

    /// <summary>The <c>oneOf</c> counterpart of <see cref="AnyOfTypeDispatch"/>.</summary>
    public int[]? OneOfTypeDispatch;

    /// <summary>The node flag mode forwards to under <see cref="NodePlan.Forward"/>, or -1. Derived from the graph.</summary>
    public int ForwardNode = -1;

    /// <summary>For a node whose only keyword is one <c>anyOf</c>/<c>oneOf</c>: that keyword's type union, dispatch table and branches. Derived from the graph.</summary>
    public TypeMask InPlaceUnionMask;

    /// <summary>The node flag-mode evaluation enters for this root: the elided target with its forward hop taken. Derived with the forwards.</summary>
    public int FlagEntry;

    /// <summary>Whether <c>items</c> is a strict object the array loop enters without its prologue when the element is an object.</summary>
    /// <summary>
    /// By token type, the <c>oneOf</c> branches that can accept a value of that kind (the others certainly fail), with
    /// null for a kind every branch can accept; null when that does not narrow any kind. See
    /// <see cref="SchemaCompiler.AdmittedTokens"/>.
    /// </summary>
    public int[]?[]? OneOfByKind;

    /// <summary>By token type, the <c>anyOf</c> branches that can accept a value of that kind; as <see cref="OneOfByKind"/>.</summary>
    public int[]?[]? AnyOfByKind;

    public bool ItemsNestedObject;

    /// <summary>The token types whose result the items schema's type alone decides (see <see cref="StrictEntry.ChildDecided"/>).</summary>
    public ushort ItemsDecided;

    /// <summary>Of <see cref="ItemsDecided"/>, the token types the items schema accepts.</summary>
    public ushort ItemsAccepts;

    /// <summary>Under <see cref="NodePlan.Conditional"/>, the plan for the node's own keywords: strict object, object, leaf (type only) or always-true (none).</summary>
    public NodePlan ConditionalOwnPlan;

    public int[]? InPlaceDispatch;

    public ChildRef[]? InPlaceBranches;

    /// <summary>When every anyOf branch is a type-only schema, the union of their types; otherwise None.</summary>
    public TypeMask AnyOfTypeUnion;

    /// <summary>When every oneOf branch is a type-only schema with disjoint types, the union of their types; otherwise None.</summary>
    public TypeMask OneOfTypeUnion;
    public ChildRef Not = ChildRef.None;
    public ChildRef If = ChildRef.None;
    public ChildRef Then = ChildRef.None;
    public ChildRef Else = ChildRef.None;

    // annotations
    public AnnotationEntry[]? Annotations;

    /// <summary>
    /// Adds every child node to a list: the in-place applicators (with every candidate of a dynamic reference),
    /// the property, item and dependency schemas, and the remaining single-schema keywords.
    /// </summary>
    public void CollectChildren(List<int> into)
    {
        into.AddRange(this.InPlaceChildren(includeNot: true));

        if (this.Properties is not null)
        {
            foreach (PropertyEntry e in this.Properties.Values)
            {
                Add(into, e.Schema);
            }
        }

        if (this.PatternProperties is not null)
        {
            foreach (PatternPropertyEntry e in this.PatternProperties)
            {
                Add(into, e.Schema);
            }
        }

        if (this.Dependencies is not null)
        {
            foreach (DependencyEntry e in this.Dependencies)
            {
                Add(into, e.Schema);
            }
        }

        if (this.PrefixItems is not null)
        {
            foreach (ChildRef c in this.PrefixItems)
            {
                Add(into, c);
            }
        }

        Add(into, this.AdditionalProperties);
        Add(into, this.PropertyNames);
        Add(into, this.UnevaluatedProperties);
        Add(into, this.Items);
        Add(into, this.Contains);
        Add(into, this.UnevaluatedItems);

        static void Add(List<int> into, in ChildRef c)
        {
            if (c.IsPresent)
            {
                into.Add(c.Node);
            }
        }
    }

    /// <summary>
    /// Enumerates the in-place applicator children (those applied to the same instance).
    /// </summary>
    public IEnumerable<int> InPlaceChildren(bool includeNot)
    {
        if (this.Ref.IsPresent)
        {
            yield return this.Ref.Node;
        }

        if (this.DynamicRef is not null)
        {
            if (this.DynamicRef.FallbackNode >= 0)
            {
                yield return this.DynamicRef.FallbackNode;
            }

            foreach (int n in this.DynamicRef.NodeByResource)
            {
                if (n >= 0)
                {
                    yield return n;
                }
            }
        }

        if (this.AllOf is not null)
        {
            foreach (ChildRef c in this.AllOf)
            {
                yield return c.Node;
            }
        }

        if (this.AnyOf is not null)
        {
            foreach (ChildRef c in this.AnyOf)
            {
                yield return c.Node;
            }
        }

        if (this.OneOf is not null)
        {
            foreach (ChildRef c in this.OneOf)
            {
                yield return c.Node;
            }
        }

        if (includeNot && this.Not.IsPresent)
        {
            yield return this.Not.Node;
        }

        if (this.If.IsPresent)
        {
            yield return this.If.Node;
        }

        if (this.Then.IsPresent)
        {
            yield return this.Then.Node;
        }

        if (this.Else.IsPresent)
        {
            yield return this.Else.Node;
        }

        if (this.Dependencies is not null)
        {
            foreach (DependencyEntry d in this.Dependencies)
            {
                if (d.Schema.IsPresent)
                {
                    yield return d.Schema.Node;
                }
            }
        }
    }
}
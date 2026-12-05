// <copyright file="RegexNode.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

using System.Text.RegularExpressions;

namespace Corvus.Text.Json.Jsonata.Ast;

/// <summary>
/// A regular expression literal: <c>/pattern/flags</c>.
/// </summary>
internal sealed class RegexNode : JsonataNode
{
    /// <inheritdoc/>
    public override NodeType Type => NodeType.Regex;

    /// <summary>Gets or sets the regex pattern (without delimiters).</summary>
    public string Pattern { get; set; } = string.Empty;

    /// <summary>Gets or sets the regex flags (e.g. <c>"im"</c>).</summary>
    public string Flags { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the pattern compiled with the options for <see cref="Flags"/>. The parser sets it.
    /// </summary>
    public Regex Regex { get; set; } = null!;

    /// <summary>
    /// Gets the <see cref="RegexOptions"/> for JSONata regex flags.
    /// </summary>
    /// <param name="flags">The flags (e.g. <c>"im"</c>).</param>
    /// <returns>The options.</returns>
    public static RegexOptions OptionsFor(string flags)
    {
        RegexOptions options = RegexOptions.None;
        foreach (char flag in flags)
        {
            switch (flag)
            {
                case 'i':
                    options |= RegexOptions.IgnoreCase;
                    break;
                case 'm':
                    options |= RegexOptions.Multiline;
                    break;
            }
        }

        return options;
    }
}
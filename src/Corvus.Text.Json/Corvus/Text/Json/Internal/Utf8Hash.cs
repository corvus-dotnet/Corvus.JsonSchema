// <copyright file="Utf8Hash.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

#if STJ && TOON
namespace Corvus.Toon.Internal;
#elif STJ
namespace Corvus.Yaml.Internal;
#else
namespace Corvus.Text.Json.Internal;
#endif

/// <summary>
/// Provides a fast hash function for short UTF-8 byte spans.
/// </summary>
/// <remarks>
/// <para>
/// For keys of 7 bytes or fewer, the hash encodes the entire key value,
/// making it a perfect hash (no collisions possible among keys of that length).
/// </para>
/// <para>
/// For longer keys, the hash is Marvin (the hash .NET uses for strings) with the process's random seed, in the low
/// 32 bits, and a non-zero marker derived from it in the top byte, which no short key's hash has. The keys of a
/// table built from input (the property map of a document, or a key set) come from whoever sent the input, and a
/// hash of a fixed sample of their bytes would let them send any number of keys that collide, so that each lookup,
/// and an equality check of two objects, would take time in proportion to the number of keys. The hash of a long
/// key is therefore different in each process, and must not be stored or compared across processes.
/// </para>
/// </remarks>
#if !(STJ && TOON)
[CLSCompliant(false)]
#endif
#if STJ
internal static class Utf8Hash
#else
public static class Utf8Hash
#endif
{
    /// <summary>
    /// The number of bytes that are fully encoded in the hash. Keys shorter than
    /// or equal to this length produce perfect (collision-free) hashes.
    /// </summary>
    public const int PerfectHashLength = 7;

    /// <summary>
    /// A mask whose upper bits are set when the key is longer than <see cref="PerfectHashLength"/>.
    /// When <c>(hash &amp; HashMask) == 0</c>, the key was short enough to be perfectly encoded.
    /// </summary>
    public const ulong HashMask = 0xFF00_0000_0000_0000UL;

    /// <summary>
    /// Calculates a hash code for the specified UTF-8 byte span.
    /// </summary>
    /// <param name="key">The UTF-8 key to hash.</param>
    /// <returns>The calculated hash code.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong GetHashCode(in ReadOnlySpan<byte> key)
    {
        int length = key.Length;

        return length switch
        {
            7 => MemoryMarshal.Read<uint>(key.Slice(0, 4))
                    + ((ulong)key[4] << 32)
                    + ((ulong)key[5] << 40)
                    + ((ulong)key[6] << 48),
            6 => MemoryMarshal.Read<uint>(key.Slice(0, 4))
                    + ((ulong)key[4] << 32)
                    + ((ulong)key[5] << 40),
            5 => MemoryMarshal.Read<uint>(key.Slice(0, 4))
                    + ((ulong)key[4] << 32),
            4 => MemoryMarshal.Read<uint>(key.Slice(0, 4)),
            3 => ((ulong)key[2] << 16)
                    + ((ulong)key[1] << 8)
                    + key[0],
            2 => ((ulong)key[1] << 8)
                    + key[0],
            1 => key[0],
            0 => 0,

            _ => GetLongKeyHashCode(key),
        };
    }

    /// <summary>
    /// Calculates the hash code of a key longer than <see cref="PerfectHashLength"/>.
    /// </summary>
    /// <param name="key">The UTF-8 key to hash.</param>
    /// <returns>The hash code, whose top byte (<see cref="HashMask"/>) is not zero.</returns>
    private static ulong GetLongKeyHashCode(ReadOnlySpan<byte> key)
    {
        uint hash = (uint)Marvin.ComputeHash32(key, Marvin.DefaultSeed);
        return ((ulong)((hash % 255) + 1) << 56) | hash;
    }
}
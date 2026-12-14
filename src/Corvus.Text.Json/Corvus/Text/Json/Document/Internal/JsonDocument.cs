// <copyright file="JsonDocument.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>
// <licensing>
// Derived from code licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licensed this code under the MIT license.
// https://github.com/dotnet/runtime/blob/388a7c4814cb0d6e344621d017507b357902043a/LICENSE.TXT
// </licensing>
using System.Buffers;
using System.Buffers.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using Corvus.Numerics;
using NodaTime;

#if NET

using System.Globalization;

#endif

using System.Threading;

namespace Corvus.Text.Json.Internal;

/// <summary>
/// Base class for JSON document implementations providing common functionality
/// for parsing and accessing JSON data.
/// </summary>
public abstract partial class JsonDocument
{
    /// <summary>
    /// Mask used for extracting hash values from stored metadata.
    /// </summary>
    [CLSCompliant(false)]
    protected const ulong HashMask = Utf8Hash.HashMask;

    /// <summary>
    /// Length in bytes of hash values stored in metadata.
    /// Keys shorter than this threshold are perfectly encoded in the hash.
    /// </summary>
    protected const int HashLength = Utf8Hash.PerfectHashLength + 1;

    /// <summary>
    /// Backing array for the property map data.
    /// </summary>
    [CLSCompliant(false)]
    protected byte[]? _propertyMapBacking;

    /// <summary>
    /// Backing array for the hash buckets used in property lookups.
    /// </summary>
    [CLSCompliant(false)]
    protected int[]? _bucketsBacking;

    /// <summary>
    /// Backing array for the hash table entries used in property lookups.
    /// </summary>
    [CLSCompliant(false)]
    protected byte[]? _entriesBacking;

    /// <summary>
    /// Backing array for storing dynamic values created during document manipulation.
    /// </summary>
    [CLSCompliant(false)]
    protected byte[]? _valueBacking;

    /// <summary>
    /// Current offset into the property map backing array.
    /// </summary>
    [CLSCompliant(false)]
    protected int _propertyMapOffset;

    /// <summary>
    /// Current offset into the buckets backing array.
    /// </summary>
    [CLSCompliant(false)]
    protected int _bucketOffset;

    /// <summary>
    /// Current offset into the entries backing array.
    /// </summary>
    [CLSCompliant(false)]
    protected int _entryOffset;

    /// <summary>
    /// Current offset into the value backing array.
    /// </summary>
    [CLSCompliant(false)]
    protected int _valueOffset;

    /// <summary>
    /// The metadata database containing all parsed JSON structure information.
    /// </summary>
    [CLSCompliant(false)]
    protected MetadataDb _parsedData;

    /// <summary>
    /// Gets what the row of a number says of its text: 1 for an integer literal, 2 for a fraction or an exponent, 0
    /// when the row does not say (see <see cref="DbRow.NumberShapeShift"/>).
    /// </summary>
    /// <param name="index">The row's index.</param>
    /// <returns>The shape.</returns>
    internal int GetNumberShape(int index) => _parsedData.Get(index).NumberShape;

    /// <summary>Gets a value indicating whether the row of a string or property name says its text is all ASCII.</summary>
    /// <param name="index">The row's index.</param>
    /// <returns>Whether it does.</returns>
    internal bool IsAsciiText(int index) => _parsedData.Get(index).IsAsciiText;

    /// <summary>
    /// Tries to get direct access to the document's rows and UTF-8 text for documents whose rows are all local.
    /// </summary>
    /// <param name="access">The accessor, valid until the document is disposed or mutated.</param>
    /// <returns><see langword="true"/> if direct access is available for this document type.</returns>
    [CLSCompliant(false)]
    public virtual bool TryGetRawAccess(out RawDocumentAccess access)
    {
        access = default;
        return false;
    }

    /// <summary>
    /// Tries to get direct access to the document's rows and UTF-8 text as spans, for documents whose rows are all
    /// local: the spans an evaluation reads, built without going through <see cref="ReadOnlyMemory{T}"/>, and the
    /// text as memory for the values it hands on. Valid until the document is disposed or mutated.
    /// </summary>
    /// <param name="utf8Memory">The UTF-8 text as memory.</param>
    /// <param name="rows">The metadata rows.</param>
    /// <param name="utf8">The UTF-8 text the rows index into.</param>
    /// <returns><see langword="true"/> if direct access is available for this document type.</returns>
    [CLSCompliant(false)]
    public virtual bool TryGetRawSpans(out ReadOnlyMemory<byte> utf8Memory, out ReadOnlySpan<byte> rows, out ReadOnlySpan<byte> utf8)
    {
        utf8Memory = default;
        rows = default;
        utf8 = default;
        return false;
    }

    /// <summary>
    /// What a reader of a document's rows and text needs to reach them, kept together: one small block of the
    /// document, where the fields it is gathered from lie in different parts of the object and behind
    /// <see cref="ReadOnlyMemory{T}"/>. A document whose rows are all local and whose text is in an array fills it when
    /// it is made and clears it when it is disposed. Empty for any other document, and after disposal: the reader
    /// then asks the document itself.
    /// </summary>
    private protected RawView _raw;

    /// <summary>The arrays and the range behind a document's rows and text (see <see cref="_raw"/>).</summary>
    private protected struct RawView
    {
        /// <summary>The array of metadata rows, or null.</summary>
        public byte[]? Rows;

        /// <summary>The array holding the UTF-8 text, or null.</summary>
        public byte[]? Utf8;

        /// <summary>Where the text starts in <see cref="Utf8"/>.</summary>
        public int Utf8Start;

        /// <summary>The text's length in bytes.</summary>
        public int Utf8Length;
    }

    /// <summary>
    /// The document's rows and text for an evaluation, from <see cref="_raw"/> when the document filled it (no call
    /// through the document's type, no memory to unwrap, and no test of the text's range, which was established when
    /// the document was made), and otherwise from <see cref="TryGetRawSpans(out ReadOnlySpan{byte}, out ReadOnlySpan{byte})"/>.
    /// </summary>
    /// <param name="rows">The metadata rows.</param>
    /// <param name="utf8">The UTF-8 text the rows index into.</param>
    /// <returns><see langword="true"/> if direct access is available for this document.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool TryGetRawSpansDirect(out ReadOnlySpan<byte> rows, out ReadOnlySpan<byte> utf8)
    {
        byte[]? rawRows = _raw.Rows;
        byte[]? rawUtf8 = _raw.Utf8;
        if (rawRows is not null && rawUtf8 is not null)
        {
            rows = rawRows;
#if NET
            utf8 = System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpan(ref Unsafe.Add(ref System.Runtime.InteropServices.MemoryMarshal.GetArrayDataReference(rawUtf8), (nint)(uint)_raw.Utf8Start), _raw.Utf8Length);
#else
            utf8 = new ReadOnlySpan<byte>(rawUtf8, _raw.Utf8Start, _raw.Utf8Length);
#endif
            return true;
        }

        return this.TryGetRawSpans(out rows, out utf8);
    }

    /// <summary>
    /// <see cref="TryGetRawSpans(out ReadOnlyMemory{byte}, out ReadOnlySpan{byte}, out ReadOnlySpan{byte})"/> without
    /// the text as memory: what an evaluation takes on every document (the memory is an object reference written
    /// through a write barrier, and few evaluations need it).
    /// </summary>
    /// <param name="rows">The metadata rows.</param>
    /// <param name="utf8">The UTF-8 text the rows index into.</param>
    /// <returns><see langword="true"/> if direct access is available for this document type.</returns>
    internal virtual bool TryGetRawSpans(out ReadOnlySpan<byte> rows, out ReadOnlySpan<byte> utf8)
    {
        rows = default;
        utf8 = default;
        return false;
    }

    /// <summary>
    /// Indicates whether this document instance is immutable and cannot be modified.
    /// </summary>
    [CLSCompliant(false)]
    protected bool _isImmutable;

    // These are the indices of the one-and-only instances of the "null", "true", and "false" text in this document.
    private int _nullIndex = -1;

    private int _trueIndex = -1;

    private int _falseIndex = -1;

    /// <summary>
    /// Gets a value indicating whether the document is immutable.
    /// </summary>
    public bool IsImmutable
    {
        get => _isImmutable;
    }

    /// <summary>
    /// Makes the document immutable.
    /// </summary>
    /// <remarks>
    /// <para>
    /// You can only create a new document from this document once it is frozen.
    /// </para>
    /// <para>
    /// Immutable documents (like <see cref="ParsedJsonDocument{T}"/> are frozen once they
    /// are created, and there is no need to call freeze on them.
    /// </para>
    /// <para>
    /// Mutable documents (like <see cref="JsonDocumentBuilder{T}"/> must be frozen before
    /// you can create a child document from one of its elements. Once a mutable document is
    /// frozen, any methods that would modify the document will throw.
    /// </para>
    /// </remarks>
    public void Freeze()
    {
        _isImmutable = true;
    }

    /// <summary>
    /// Gets the raw simple value as a memory span for the specified index.
    /// </summary>
    /// <param name="index">The index of the element.</param>
    /// <param name="includeQuotes">Whether to include quotes in the result.</param>
    /// <returns>The raw value as a memory span.</returns>
    protected abstract ReadOnlyMemory<byte> GetRawSimpleValueUnsafe(int index, bool includeQuotes);

    /// <summary>
    /// Gets the raw simple value as a memory span for the specified index using external metadata.
    /// </summary>
    /// <param name="parsedData">The parsed data metadata database.</param>
    /// <param name="index">The index of the element.</param>
    /// <param name="includeQuotes">Whether to include quotes in the result.</param>
    /// <returns>The raw value as a memory span.</returns>
    protected abstract ReadOnlyMemory<byte> GetRawSimpleValueUnsafe(ref MetadataDb parsedData, int index, bool includeQuotes);

    /// <summary>
    /// Gets the raw simple value as a memory span for the specified index.
    /// </summary>
    /// <param name="index">The index of the element.</param>
    /// <returns>The raw value as a memory span.</returns>
    protected abstract ReadOnlyMemory<byte> GetRawSimpleValueUnsafe(int index);

    /// <summary>
    /// Gets the raw simple value as a memory span for the specified index using external metadata.
    /// </summary>
    /// <param name="parsedData">The parsed data metadata database.</param>
    /// <param name="index">The index of the element.</param>
    /// <param name="includeQuotes">Whether to include quotes in the result.</param>
    /// <returns>The raw value as a memory span.</returns>
    protected abstract ReadOnlyMemory<byte> GetRawSimpleValueUnsafe(ref MetadataDb parsedData, int index);

    /// <summary>
    /// Gets the raw simple value as a memory span directly from the specified database row,
    /// avoiding a redundant row lookup when the caller has already read the row.
    /// </summary>
    /// <param name="row">The already-read database row for the element.</param>
    /// <returns>The raw value as a memory span (without quotes).</returns>
    private protected abstract ReadOnlyMemory<byte> GetRawSimpleValueFromRowUnsafe(in DbRow row);

    /// <summary>
    /// Scans the flat metadata DB forward from <paramref name="scanIndex"/> within the
    /// subtree rooted at <paramref name="elementIndex"/>, returning the first property
    /// whose unescaped name equals <paramref name="utf8PropertyName"/>.
    /// </summary>
    /// <param name="elementIndex">The root element index (used to compute the end boundary).</param>
    /// <param name="scanIndex">
    /// Current scan cursor; advanced past the matched value on success or to the end boundary
    /// on exhaustion.
    /// </param>
    /// <param name="utf8PropertyName">The unescaped UTF-8 property name to match.</param>
    /// <param name="valueIndex">
    /// Set to the metadata-DB index of the matched property's value on success, or <c>-1</c>
    /// when no more matches exist.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when a match was found; <see langword="false"/> when the
    /// subtree is exhausted.
    /// </returns>
    protected virtual bool TryFindNextDescendantPropertyValueUnsafe(
        int elementIndex,
        ref int scanIndex,
        ReadOnlySpan<byte> utf8PropertyName,
        out int valueIndex)
    {
        int endIndex = elementIndex + GetDbSizeUnsafe(elementIndex, includeEndElement: false);
        int idx = scanIndex;

        while (idx < endIndex)
        {
            DbRow row = _parsedData.Get(idx);

            if (row.TokenType == JsonTokenType.PropertyName)
            {
                ReadOnlySpan<byte> propName = GetRawSimpleValueFromRowUnsafe(in row).Span;

                bool matches;
                if (row.HasComplexChildren)
                {
                    // Escaped property name — unescape-and-compare.
                    matches = CompareEscapedPropertyName(propName, utf8PropertyName);
                }
                else
                {
                    matches = propName.SequenceEqual(utf8PropertyName);
                }

                if (matches)
                {
                    int valIdx = idx + DbRow.Size;
                    valueIndex = valIdx;
                    scanIndex = valIdx;
                    return true;
                }
            }

            idx += DbRow.Size;
        }

        scanIndex = endIndex;
        valueIndex = -1;
        return false;
    }

    /// <summary>
    /// Compares an escaped raw property name against an unescaped target.
    /// </summary>
    private static bool CompareEscapedPropertyName(
        ReadOnlySpan<byte> escapedRaw,
        ReadOnlySpan<byte> unescapedTarget)
    {
        // An escaped form is always longer than the unescaped form.
        if ((uint)unescapedTarget.Length > (uint)escapedRaw.Length)
        {
            return false;
        }

        // A \uXXXX sequence in the escaped form can expand to at most
        // MaxExpansionFactorWhileEscaping bytes when unescaped. If the target
        // is shorter than the minimum unescaped length, it can't match.
        if ((uint)unescapedTarget.Length < (uint)(escapedRaw.Length / JsonConstants.MaxExpansionFactorWhileEscaping))
        {
            return false;
        }

        int bsIdx = escapedRaw.IndexOf(JsonConstants.BackSlash);
        Debug.Assert(bsIdx >= 0);

        if (!escapedRaw.Slice(0, bsIdx).SequenceEqual(unescapedTarget.Slice(0, bsIdx)))
        {
            return false;
        }

        return JsonReaderHelper.UnescapeAndCompare(escapedRaw.Slice(bsIdx), unescapedTarget.Slice(bsIdx));
    }

    /// <summary>
    /// Checks that the actual token type matches the expected token type, throwing an exception if not.
    /// </summary>
    /// <param name="expected">The expected token type.</param>
    /// <param name="actual">The actual token type.</param>
    /// <exception cref="JsonException">Thrown when the types don't match.</exception>
    protected static void CheckExpectedType(JsonTokenType expected, JsonTokenType actual)
    {
        if (expected != actual)
        {
            ThrowHelper.ThrowJsonElementWrongTypeException(expected, actual);
        }
    }

    /// <summary>
    /// Gets the database size for the specified index, optionally including the end element.
    /// </summary>
    /// <param name="index">The index of the element.</param>
    /// <param name="includeEndElement">Whether to include the end element in the size calculation.</param>
    /// <returns>The database size in bytes.</returns>
    protected virtual int GetDbSizeUnsafe(int index, bool includeEndElement)
    {
        DbRow row = _parsedData.Get(index);

        if (row.IsSimpleValue)
        {
            return DbRow.Size;
        }

        int endIndex = DbRow.Size * row.NumberOfRows;

        if (includeEndElement)
        {
            endIndex += DbRow.Size;
        }

        return endIndex;
    }

    /// <summary>
    /// Gets the start index for the specified end index.
    /// </summary>
    /// <param name="endIndex">The end index of the element.</param>
    /// <returns>The start index of the element.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    protected int GetStartIndexUnsafe(int endIndex)
    {
        DbRow row = _parsedData.Get(endIndex);

        if (row.TokenType is JsonTokenType.EndObject or JsonTokenType.EndArray)
        {
            return endIndex - (DbRow.Size * row.NumberOfRows);
        }
        else
        {
            return endIndex;
        }
    }

    /// <summary>
    /// Compares the text at the specified index with the provided character span for equality.
    /// </summary>
    /// <param name="index">The index of the element to compare.</param>
    /// <param name="otherText">The text to compare against.</param>
    /// <param name="isPropertyName">Whether the element is a property name.</param>
    /// <returns><see langword="true"/> if the texts are equal; otherwise, <see langword="false"/>.</returns>
    protected bool TextEqualsUnsafe(int index, ReadOnlySpan<char> otherText, bool isPropertyName)
    {
        byte[]? otherUtf8TextArray = null;

        int length = checked(otherText.Length * JsonConstants.MaxExpansionFactorWhileTranscoding);

        // Use unsigned comparison for efficient stackalloc threshold check
        Span<byte> otherUtf8Text = (uint)length <= (uint)JsonConstants.StackallocByteThreshold ?
            stackalloc byte[JsonConstants.StackallocByteThreshold] :
            (otherUtf8TextArray = ArrayPool<byte>.Shared.Rent(length));

        OperationStatus status = JsonWriterHelper.ToUtf8(otherText, otherUtf8Text, out int written);
        Debug.Assert(status != OperationStatus.DestinationTooSmall);
        bool result;
        if (status == OperationStatus.InvalidData)
        {
            result = false;
        }
        else
        {
            Debug.Assert(status == OperationStatus.Done);
            result = TextEqualsUnsafe(index, otherUtf8Text.Slice(0, written), isPropertyName, shouldUnescape: true);
        }

        if (otherUtf8TextArray != null)
        {
            otherUtf8Text.Slice(0, written).Clear();
            ArrayPool<byte>.Shared.Return(otherUtf8TextArray);
        }

        return result;
    }

    /// <summary>
    /// Compares the text at the specified index with the provided UTF-8 byte span for equality.
    /// </summary>
    /// <param name="index">The index of the element to compare.</param>
    /// <param name="otherUtf8Text">The UTF-8 encoded text to compare against.</param>
    /// <param name="isPropertyName">Whether the element is a property name.</param>
    /// <param name="shouldUnescape">Whether to unescape the text during comparison.</param>
    /// <returns><see langword="true"/> if the texts are equal; otherwise, <see langword="false"/>.</returns>
    protected bool TextEqualsUnsafe(int index, ReadOnlySpan<byte> otherUtf8Text, bool isPropertyName, bool shouldUnescape)
    {
        int matchIndex = isPropertyName ? index - DbRow.Size : index;

        DbRow row = _parsedData.Get(matchIndex);

        CheckExpectedType(
            isPropertyName ? JsonTokenType.PropertyName : JsonTokenType.String,
            row.TokenType);

        ReadOnlySpan<byte> segment = GetRawSimpleValueUnsafe(matchIndex, includeQuotes: false).Span;

        // Use unsigned comparison to optimize length checks
        if ((uint)otherUtf8Text.Length > (uint)segment.Length || (!shouldUnescape && otherUtf8Text.Length != segment.Length))
        {
            return false;
        }

        if (row.HasComplexChildren && shouldUnescape)
        {
            // Use unsigned comparison for length validation
            if ((uint)otherUtf8Text.Length < (uint)(segment.Length / JsonConstants.MaxExpansionFactorWhileEscaping))
            {
                return false;
            }

            int idx = segment.IndexOf(JsonConstants.BackSlash);
            Debug.Assert(idx != -1);

            if (!otherUtf8Text.StartsWith(segment.Slice(0, idx)))
            {
                return false;
            }

            return JsonReaderHelper.UnescapeAndCompare(segment.Slice(idx), otherUtf8Text.Slice(idx));
        }

        return segment.SequenceEqual(otherUtf8Text);
    }

    /// <summary>
    /// Gets the index of the element at the specified array index within an array element.
    /// </summary>
    /// <param name="currentIndex">The index of the array element.</param>
    /// <param name="arrayIndex">The index within the array to find.</param>
    /// <returns>The index of the element at the specified array position.</returns>
    /// <exception cref="IndexOutOfRangeException">Thrown when the array index is out of range.</exception>
    protected int GetArrayIndexElementUnsafe(int currentIndex, int arrayIndex)
    {
        DbRow row = _parsedData.Get(currentIndex);

        CheckExpectedType(JsonTokenType.StartArray, row.TokenType);

        int arrayLength = row.SizeOrLengthOrPropertyMapIndex;

        if ((uint)arrayIndex >= (uint)arrayLength)
        {
            throw new IndexOutOfRangeException();
        }

        if (!row.HasComplexChildren)
        {
            // Since we wouldn't be here without having completed the document parse, and we
            // already vetted the index against the length, this new index will always be
            // within the table.
            return currentIndex + ((arrayIndex + 1) * DbRow.Size);
        }

        int elementCount = 0;
        int objectOffset = currentIndex + DbRow.Size;

        // Use inlined unsigned comparison for optimized bounds checking
        while ((uint)objectOffset < (uint)_parsedData.Length)
        {
            if (arrayIndex == elementCount)
            {
                return objectOffset;
            }

            row = _parsedData.Get(objectOffset);

            if (!row.IsSimpleValue)
            {
                objectOffset += GetDbSizeUnsafe(objectOffset, includeEndElement: false);
            }

            elementCount++;
            objectOffset += DbRow.Size;
        }

        Debug.Fail(
            $"Ran out of database searching for array index {arrayIndex} from {currentIndex} when length was {arrayLength}");
        throw new IndexOutOfRangeException();
    }

    /// <summary>
    /// Determines whether the value at the specified index is escaped and requires unescaping.
    /// </summary>
    /// <param name="index">The index of the element to check.</param>
    /// <param name="isPropertyName">Whether the element is a property name.</param>
    /// <returns><see langword="true"/> if the value is escaped; otherwise, <see langword="false"/>.</returns>
    protected bool ValueIsEscapedUnsafe(int index, bool isPropertyName)
    {
        int matchIndex = isPropertyName ? index - DbRow.Size : index;
        DbRow row = _parsedData.Get(matchIndex);
        Debug.Assert(!isPropertyName || row.TokenType is JsonTokenType.PropertyName);

        return row.HasComplexChildren;
    }

    /// <summary>
    /// Enlarges a byte array to accommodate the specified minimum size, using array pool rental.
    /// </summary>
    /// <param name="v">The minimum size required.</param>
    /// <param name="byteArray">The byte array to enlarge (passed by reference).</param>
    protected static void Enlarge(int v, [NotNull] ref byte[]? byteArray)
    {
        if (byteArray is null)
        {
            byteArray = ArrayPool<byte>.Shared.Rent(Math.Max(16384, v));
            return;
        }

        // Use unsigned comparison to optimize length check
        if ((uint)byteArray.Length > (uint)v)
        {
            return;
        }

        byte[] toReturn = byteArray;

        // Allow the data to grow up to maximum possible capacity (~2G bytes) before encountering overflow.
        // Note: Array.MaxLength exists only on .NET 6 or greater,
        // so for the other versions value is hardcoded
        const int MaxArrayLength = 0x7FFFFFC7;
#if NET
        Debug.Assert(MaxArrayLength == Array.MaxLength);
#endif

        int newCapacity = Math.Max(toReturn.Length * 2, v + 1);

        // Note that this check works even when newCapacity overflowed thanks to the (uint) cast
        if ((uint)newCapacity > MaxArrayLength) newCapacity = MaxArrayLength;

        // If the maximum capacity has already been reached,
        // then set the new capacity to be larger than what is possible
        // so that ArrayPool.Rent throws an OutOfMemoryException for us.
        if (newCapacity == toReturn.Length) newCapacity = int.MaxValue;

        byteArray = ArrayPool<byte>.Shared.Rent(newCapacity);
        Buffer.BlockCopy(toReturn, 0, byteArray, 0, toReturn.Length);

        // The data in this rented buffer only conveys the positions and
        // lengths of tokens in a document, but no content; so it does not
        // need to be cleared.
        ArrayPool<byte>.Shared.Return(toReturn);
    }

    /// <summary>
    /// Enlarges an integer array to accommodate the specified minimum size, using array pool rental.
    /// </summary>
    /// <param name="v">The minimum size required.</param>
    /// <param name="intArray">The integer array to enlarge (passed by reference).</param>
    protected static void Enlarge(int v, ref int[] intArray)
    {
        // Use unsigned comparison to optimize length check
        if ((uint)intArray.Length > (uint)v)
        {
            return;
        }

        int[] toReturn = intArray;

        // Allow the data to grow up to maximum possible capacity (~2G bytes) before encountering overflow.
        // Note: Array.MaxLength exists only on .NET 6 or greater,
        // so for the other versions value is hardcoded
        const int MaxArrayLength = 0x7FFFFFC7;
#if NET
        Debug.Assert(MaxArrayLength == Array.MaxLength);
#endif

        // Doubling alone is not enough when the request outruns it (a property map for an object with more
        // entries than the buffer holds, after small ones): the new capacity must cover v itself.
        int newCapacity = Math.Max(toReturn.Length * 2, v + 1);

        // Note that this check works even when newCapacity overflowed thanks to the (uint) cast
        if ((uint)newCapacity > MaxArrayLength) newCapacity = MaxArrayLength;

        // If the maximum capacity has already been reached,
        // then set the new capacity to be larger than what is possible
        // so that ArrayPool.Rent throws an OutOfMemoryException for us.
        if (newCapacity == toReturn.Length) newCapacity = int.MaxValue;

        intArray = ArrayPool<int>.Shared.Rent(newCapacity);
        Buffer.BlockCopy(toReturn, 0, intArray, 0, toReturn.Length * sizeof(int));

        // The data in this rented buffer only conveys the positions and
        // lengths of tokens in a document, but no content; so it does not
        // need to be cleared.
        ArrayPool<int>.Shared.Return(toReturn);
    }

    /// <summary>
    /// Stores a boolean value in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The boolean value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreBooleanValue(bool value)
    {
        ref int valueIndex = ref _falseIndex;

        if (value)
        {
            valueIndex = ref _trueIndex;
        }

        if (valueIndex >= 0)
        {
            return valueIndex;
        }

        ReadOnlySpan<byte> valueUtf8 = value ? JsonConstants.TrueValue : JsonConstants.FalseValue;
        int offset = _valueOffset;
        int length = valueUtf8.Length;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.Boolean);

        valueIndex = offset;

        offset += 4;
        valueUtf8.CopyTo(_valueBacking.AsSpan(offset));
        _valueOffset = offset + length;
        return valueIndex;
    }

    /// <summary>
    /// Stores a null value in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <returns>The offset of the stored null value in the value buffer.</returns>
    protected int StoreNullValue()
    {
        if (_nullIndex >= 0)
        {
            return _nullIndex;
        }

        int offset = _valueOffset;
        int length = JsonConstants.NullValue.Length;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.Null);

        _nullIndex = offset;

        offset += 4;
        JsonConstants.NullValue.CopyTo(_valueBacking.AsSpan(offset));
        _valueOffset = offset + length;
        return _nullIndex;
    }

    /// <summary>
    /// Stores a GUID value as a quoted string in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The GUID value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreValue(Guid value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatGuidLength + 2;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        _valueBacking[offset++] = JsonConstants.Quote;

        bool success = Utf8Formatter.TryFormat(value, _valueBacking.AsSpan(offset), out length);
        Debug.Assert(success);
        offset += length;

        _valueBacking[offset++] = JsonConstants.Quote;

        length += 2;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.QuotedUtf8String);

        _valueOffset = offset;
        return result;
    }

    /// <summary>
    /// Stores a DateTime value as a quoted ISO 8601 string in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The DateTime value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreValue(in DateTime value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatGuidLength + 2;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        _valueBacking[offset++] = JsonConstants.Quote;

        JsonWriterHelper.WriteDateTimeTrimmed(_valueBacking.AsSpan(offset), value, out length);
        offset += length;

        _valueBacking[offset++] = JsonConstants.Quote;

        length += 2;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.QuotedUtf8String);

        _valueOffset = offset;
        return result;
    }

    /// <summary>
    /// Stores a DateTimeOffset value as a quoted ISO 8601 string in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The DateTimeOffset value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreValue(in DateTimeOffset value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatGuidLength + 2;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        _valueBacking[offset++] = JsonConstants.Quote;

        JsonWriterHelper.WriteDateTimeOffsetTrimmed(_valueBacking.AsSpan(offset), value, out length);
        offset += length;

        _valueBacking[offset++] = JsonConstants.Quote;

        length += 2;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.QuotedUtf8String);

        _valueOffset = offset;
        return result;
    }

    /// <summary>
    /// Stores an OffsetDateTime value as a quoted ISO 8601 string in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The OffsetDateTime value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreValue(in OffsetDateTime value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatDateTimeOffsetLength + 2;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        _valueBacking[offset++] = JsonConstants.Quote;

        bool success = JsonElementHelpers.TryFormatOffsetDateTime(value, _valueBacking.AsSpan(offset), out length);
        Debug.Assert(success);

        offset += length;

        _valueBacking[offset++] = JsonConstants.Quote;

        length += 2;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.QuotedUtf8String);

        _valueOffset = offset;
        return result;
    }

    /// <summary>
    /// Stores an OffsetDate value as a quoted ISO 8601 date string in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The OffsetDate value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreValue(in OffsetDate value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatOffsetDateLength + 2;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        _valueBacking[offset++] = JsonConstants.Quote;

        bool success = JsonElementHelpers.TryFormatOffsetDate(value, _valueBacking.AsSpan(offset), out length);
        Debug.Assert(success);

        offset += length;

        _valueBacking[offset++] = JsonConstants.Quote;

        length += 2;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.QuotedUtf8String);

        _valueOffset = offset;
        return result;
    }

    /// <summary>
    /// Stores an OffsetTime value as a quoted ISO 8601 time string in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The OffsetTime value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreValue(in OffsetTime value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatOffsetTimeLength + 2;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        _valueBacking[offset++] = JsonConstants.Quote;

        bool success = JsonElementHelpers.TryFormatOffsetTime(value, _valueBacking.AsSpan(offset), out length);
        Debug.Assert(success);

        offset += length;

        _valueBacking[offset++] = JsonConstants.Quote;

        length += 2;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.QuotedUtf8String);

        _valueOffset = offset;
        return result;
    }

    /// <summary>
    /// Stores a LocalDate value as a quoted ISO 8601 date string in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The LocalDate value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreValue(in LocalDate value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatOffsetTimeLength + 2;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        _valueBacking[offset++] = JsonConstants.Quote;

        bool success = JsonElementHelpers.TryFormatLocalDate(value, _valueBacking.AsSpan(offset), out length);
        Debug.Assert(success);

        offset += length;

        _valueBacking[offset++] = JsonConstants.Quote;

        length += 2;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.QuotedUtf8String);

        _valueOffset = offset;
        return result;
    }

    /// <summary>
    /// Stores a Period value as a quoted string in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The Period value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreValue(in Period value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatOffsetTimeLength + 2;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        _valueBacking[offset++] = JsonConstants.Quote;

        bool success = JsonElementHelpers.TryFormatPeriod(value, _valueBacking.AsSpan(offset), out length);
        Debug.Assert(success);

        offset += length;

        _valueBacking[offset++] = JsonConstants.Quote;

        length += 2;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.QuotedUtf8String);

        _valueOffset = offset;
        return result;
    }

    /// <summary>
    /// Stores a signed byte value as a number in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The signed byte value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    [CLSCompliant(false)]
    protected int StoreValue(sbyte value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatInt64Length;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        bool success = Utf8Formatter.TryFormat(value, _valueBacking.AsSpan(offset), out length);
        Debug.Assert(success);
        offset += length;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.Number);

        _valueOffset = offset;
        return result | (int)DbRow.NumberIntegerLiteral;
    }

    /// <summary>
    /// Stores a byte value as a number in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The byte value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreValue(byte value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatUInt64Length;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        bool success = Utf8Formatter.TryFormat(value, _valueBacking.AsSpan(offset), out length);
        Debug.Assert(success);
        offset += length;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.Number);

        _valueOffset = offset;
        return result | (int)DbRow.NumberIntegerLiteral;
    }

    /// <summary>
    /// Stores an integer value as a number in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The integer value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreValue(int value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatInt64Length;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        bool success = Utf8Formatter.TryFormat(value, _valueBacking.AsSpan(offset), out length);
        Debug.Assert(success);
        offset += length;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.Number);

        _valueOffset = offset;
        return result | (int)DbRow.NumberIntegerLiteral;
    }

    /// <summary>
    /// Stores an unsigned integer value as a number in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The unsigned integer value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    [CLSCompliant(false)]
    protected int StoreValue(uint value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatUInt64Length;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        bool success = Utf8Formatter.TryFormat(value, _valueBacking.AsSpan(offset), out length);
        Debug.Assert(success);
        offset += length;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.Number);

        _valueOffset = offset;
        return result | (int)DbRow.NumberIntegerLiteral;
    }

    /// <summary>
    /// Stores a long integer value as a number in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The long value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreValue(long value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatInt64Length;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        bool success = Utf8Formatter.TryFormat(value, _valueBacking.AsSpan(offset), out length);
        Debug.Assert(success);
        offset += length;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.Number);

        _valueOffset = offset;
        return result | (int)DbRow.NumberIntegerLiteral;
    }

    /// <summary>
    /// Stores an unsigned long integer value as a number in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The unsigned long value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    [CLSCompliant(false)]
    protected int StoreValue(ulong value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatUInt64Length;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        bool success = Utf8Formatter.TryFormat(value, _valueBacking.AsSpan(offset), out length);
        Debug.Assert(success);
        offset += length;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.Number);

        _valueOffset = offset;
        return result | (int)DbRow.NumberIntegerLiteral;
    }

    /// <summary>
    /// Stores a short integer value as a number in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The short value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreValue(short value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatInt64Length;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        bool success = Utf8Formatter.TryFormat(value, _valueBacking.AsSpan(offset), out length);
        Debug.Assert(success);
        offset += length;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.Number);

        _valueOffset = offset;
        return result | (int)DbRow.NumberIntegerLiteral;
    }

    /// <summary>
    /// Stores an unsigned short integer value as a number in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The unsigned short value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    [CLSCompliant(false)]
    protected int StoreValue(ushort value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatUInt64Length;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        bool success = Utf8Formatter.TryFormat(value, _valueBacking.AsSpan(offset), out length);
        Debug.Assert(success);
        offset += length;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.Number);

        _valueOffset = offset;
        return result | (int)DbRow.NumberIntegerLiteral;
    }

    /// <summary>
    /// Stores a single precision float value as a quoted string in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The float value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreValue(float value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatSingleLength;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        bool success = RoundTripNumberFormatter.TryFormat(value, _valueBacking.AsSpan(offset), out length);
        Debug.Assert(success);
        offset += length;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.Number);

        _valueOffset = offset;
        return result | NumberFacts(_valueBacking.AsSpan(result + 4, length));
    }

    /// <summary>
    /// Stores a double value as a quoted string in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The double value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreValue(double value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatDoubleLength;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        bool success = RoundTripNumberFormatter.TryFormat(value, _valueBacking.AsSpan(offset), out length);
        Debug.Assert(success);
        offset += length;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.Number);

        _valueOffset = offset;
        return result | NumberFacts(_valueBacking.AsSpan(result + 4, length));
    }

    /// <summary>
    /// Stores a decimal value as a quoted string in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The decimal value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreValue(decimal value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatDecimalLength;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        bool success = Utf8Formatter.TryFormat(value, _valueBacking.AsSpan(offset), out length);
        Debug.Assert(success);
        offset += length;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.Number);

        _valueOffset = offset;
        return result | NumberFacts(_valueBacking.AsSpan(result + 4, length));
    }

    /// <summary>
    /// Stores a BigInteger value as a number in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The BigInteger value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreValue(in BigInteger value)
    {
        int offset = _valueOffset;
        int result = offset;

        offset += 4;

        int length;
#if NET
        if (!value.TryGetMinimumFormatBufferLength(out int enlarge))
        {
            ThrowHelper.ThrowOutOfMemoryException((uint)enlarge);
        }

        Enlarge(enlarge, ref _valueBacking);
        bool formatted = value.TryFormat(_valueBacking.AsSpan(offset), out length);
        Debug.Assert(formatted);
#else
        Enlarge(JsonConstants.InitialFormatBigIntegerLength, ref _valueBacking);

        while (!value.TryFormat(_valueBacking.AsSpan(offset), out length))
        {
            Enlarge(JsonConstants.InitialFormatBigIntegerLength, ref _valueBacking);
        }
#endif

        offset += length;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.Number);

        _valueOffset = offset;
        return result | (int)DbRow.NumberIntegerLiteral;
    }

    /// <summary>
    /// Stores a BigNumber value as a number in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The BigNumber value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    [CLSCompliant(false)]
    protected int StoreValue(in BigNumber value)
    {
        int offset = _valueOffset;
        int result = offset;

        offset += 4;

        int length;
#if NET
        if (!value.TryGetMinimumFormatBufferLength(out int enlarge))
        {
            ThrowHelper.ThrowOutOfMemoryException((uint)enlarge);
        }

        Enlarge(enlarge, ref _valueBacking);
        bool formatted = value.TryFormat(_valueBacking.AsSpan(offset), out length);
        Debug.Assert(formatted);
#else
        Enlarge(JsonConstants.InitialFormatBigNumberLength, ref _valueBacking);

        while (!value.Normalize().TryFormat(_valueBacking.AsSpan(offset), out length))
        {
            Enlarge(JsonConstants.InitialFormatBigIntegerLength, ref _valueBacking);
        }
#endif
        offset += length;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.Number);

        _valueOffset = offset;
        return result | NumberFacts(_valueBacking.AsSpan(result + 4, length));
    }

#if NET

    /// <summary>
    /// Stores a 128-bit signed integer value as a number in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The Int128 value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreValue(Int128 value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatInt128Length;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        bool success = value.TryFormat(_valueBacking.AsSpan(offset), out length, provider: CultureInfo.InvariantCulture);
        Debug.Assert(success);
        offset += length;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.Number);

        _valueOffset = offset;
        return result | (int)DbRow.NumberIntegerLiteral;
    }

    /// <summary>
    /// Stores a 128-bit unsigned integer value as a number in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The UInt128 value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    [CLSCompliant(false)]
    protected int StoreValue(UInt128 value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatUInt128Length;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        bool success = value.TryFormat(_valueBacking.AsSpan(offset), out length, provider: CultureInfo.InvariantCulture);
        Debug.Assert(success);
        offset += length;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.Number);

        _valueOffset = offset;
        return result | (int)DbRow.NumberIntegerLiteral;
    }

    /// <summary>
    /// Stores a half-precision floating point value as a number in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="value">The Half value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreValue(Half value)
    {
        int offset = _valueOffset;
        int result = offset;
        int length = JsonConstants.MaximumFormatHalfLength;
        Enlarge(_valueOffset + 4 + length, ref _valueBacking);

        offset += 4;

        bool success = value.TryFormat(_valueBacking.AsSpan(offset), out length, provider: CultureInfo.InvariantCulture);
        Debug.Assert(success);
        offset += length;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(_valueOffset), (uint)(length << 4) | (uint)DynamicValueType.Number);

        _valueOffset = offset;
        return result | NumberFacts(_valueBacking.AsSpan(result + 4, length));
    }

#endif

    /// <summary>
    /// Unescapes an escaped string value and stores the unescaped result in the dynamic value buffer.
    /// </summary>
    /// <param name="escapedPropertyName">The escaped string to unescape and store.</param>
    /// <param name="dynamicValueOffset">The offset of the stored unescaped value in the value buffer.</param>
    /// <returns>A span containing the unescaped string data.</returns>
    protected ReadOnlySpan<byte> UnescapeAndStoreUnescapedStringValue(ReadOnlySpan<byte> escapedPropertyName, out int dynamicValueOffset)
    {
        int index = escapedPropertyName.IndexOf(JsonConstants.BackSlash);
        Debug.Assert(index >= 0);
        int maxRequiredLength = escapedPropertyName.Length + 4;
        Enlarge(maxRequiredLength, ref _valueBacking);

        int offset = _valueOffset;
        int length = index;
        int valueOffset = offset + 4;
        if (index > 0)
        {
            // Copy the unescaped portion
            escapedPropertyName.CopyTo(_valueBacking.AsSpan(valueOffset));
        }

        // Unescape the rest into the destination
        JsonReaderHelper.Unescape(escapedPropertyName.Slice(index), _valueBacking.AsSpan(valueOffset + index), 0, out int written);
        length += written;

        if (length > 0x0FFFFFFF)
        {
            ThrowHelper.ThrowArgumentException_ValueTooLarge(length);
        }

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(), (uint)(length << 4) | (uint)DynamicValueType.UnescapedUtf8String);
        _valueOffset += length;
        dynamicValueOffset = offset;
        return _valueBacking.AsSpan(valueOffset, length);
    }

    /// <summary>
    /// Escapes and stores a UTF-8 string value in the dynamic value buffer, returning its offset and whether escaping was required.
    /// </summary>
    /// <param name="utf8Value">The UTF-8 string value to escape and store.</param>
    /// <param name="requiredEscaping">Indicates whether the string required escaping.</param>
    /// <param name="encoder">The optional JavaScript encoder to use for escaping.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int EscapeAndStoreRawStringValue(ReadOnlySpan<byte> utf8Value, out bool requiredEscaping, JavaScriptEncoder? encoder)
    {
        int offset = _valueOffset;

        int valueIdx = JsonWriterHelper.NeedsEscaping(utf8Value, encoder);

        Debug.Assert(valueIdx >= -1 && valueIdx < utf8Value.Length);

        int maxRequiredSize = valueIdx == -1 ? utf8Value.Length + 2 + 4 : JsonWriterHelper.GetMaxEscapedLength(utf8Value.Length, valueIdx) + 2 + 4;

        Enlarge(_valueOffset + maxRequiredSize, ref _valueBacking);

        int written;

        int index = offset + 4;

        _valueBacking[index++] = JsonConstants.Quote;

        if (valueIdx != -1)
        {
            requiredEscaping = true;
            JsonWriterHelper.EscapeString(utf8Value, _valueBacking.AsSpan(index), valueIdx, encoder, out written);
            index += written;
        }
        else
        {
            requiredEscaping = false;
            utf8Value.CopyTo(_valueBacking.AsSpan(index));
            written = utf8Value.Length;
            index += written;
        }

        _valueBacking[index++] = JsonConstants.Quote;

        // Then write the type information.
        uint length = (uint)(written + 2);
        if (length > 0x0FFFFFFF)
        {
            ThrowHelper.ThrowArgumentException_ValueTooLarge(length);
        }

        // Shift it and OR in the value type.
        // The result is always normalized for JavaScriptEncoder.Default because
        // we either verified no escaping was needed, or we applied the escaping.
        length <<= 4;
        length |= (uint)DynamicValueType.NormalizedQuotedUtf8String;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(offset), length);
        _valueOffset = index;
        return offset | StringFacts(_valueBacking.AsSpan(offset + 5, written));
    }

    /// <summary>
    /// Escapes and stores a character string value in the dynamic value buffer, returning its offset and whether escaping was required.
    /// </summary>
    /// <param name="value">The character string value to escape and store.</param>
    /// <param name="requiredEscaping">Indicates whether the string required escaping.</param>
    /// <param name="encoder">The optional JavaScript encoder to use for escaping.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int EscapeAndStoreRawStringValue(ReadOnlySpan<char> value, out bool requiredEscaping, JavaScriptEncoder? encoder)
    {
        int offset = _valueOffset;

        int valueIdx = JsonWriterHelper.NeedsEscaping(value, encoder);

        int valueLength = value.Length;
        Debug.Assert(valueIdx >= -1 && valueIdx < valueLength);

        int maxRequiredSize = valueIdx == -1 ? valueLength + 2 + 4 : JsonWriterHelper.GetMaxEscapedLength(valueLength, valueIdx) + 2 + 4;

        Enlarge(_valueOffset + maxRequiredSize, ref _valueBacking);

        int written;

        int index = offset + 4;

        _valueBacking[index++] = JsonConstants.Quote;

        if (valueIdx != -1)
        {
            requiredEscaping = true;

            // Size the scratch buffer to the MAX ESCAPED length, not the raw length: escaping expands (e.g. ' -> ',
            // 6x), so a buffer sized to valueLength overflows when an escapable char pushes the output past it (and past a
            // pool bucket). This mirrors the writer's WriteStringEscapeValue and the _valueBacking sizing above.
            int maxEscapedLength = JsonWriterHelper.GetMaxEscapedLength(valueLength, valueIdx);
            char[]? buffer = null;
            Span<char> escapedBuffer = maxEscapedLength <= JsonConstants.StackallocCharThreshold ? stackalloc char[JsonConstants.StackallocCharThreshold] : (buffer = ArrayPool<char>.Shared.Rent(maxEscapedLength)).AsSpan();

            JsonWriterHelper.EscapeString(value, escapedBuffer, valueIdx, encoder, out written);
            JsonWriterHelper.ToUtf8(escapedBuffer.Slice(0, written), _valueBacking.AsSpan(index), out written);
            index += written;
        }
        else
        {
            requiredEscaping = false;
            JsonWriterHelper.ToUtf8(value, _valueBacking.AsSpan(index), out written);
            written = valueLength;
            index += written;
        }

        _valueBacking[index++] = JsonConstants.Quote;

        // Then write the type information.
        uint length = (uint)(written + 2);
        if (length > 0x0FFFFFFF)
        {
            ThrowHelper.ThrowArgumentException_ValueTooLarge(length);
        }

        // Shift it and OR in the value type.
        // The result is always normalized for JavaScriptEncoder.Default because
        // we either verified no escaping was needed, or we applied the escaping.
        length <<= 4;
        length |= (uint)DynamicValueType.NormalizedQuotedUtf8String;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(offset), length);
        _valueOffset = index;
        return offset | StringFacts(_valueBacking.AsSpan(offset + 5, written));
    }

    /// <summary>
    /// Stores a raw escaped string value in the dynamic value buffer and returns its offset.
    /// The string is assumed to be normalized for <see cref="System.Text.Encodings.Web.JavaScriptEncoder.Default"/>.
    /// </summary>
    /// <param name="escapedString">The already-escaped string to store. Must be normalized for <see cref="System.Text.Encodings.Web.JavaScriptEncoder.Default"/>.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreRawStringValue(ReadOnlySpan<byte> escapedString)
    {
        int offset = _valueOffset;

        // We write the value buffer offset here, to save doing it again later.
        _valueOffset += escapedString.Length + 6;

        Enlarge(_valueOffset, ref _valueBacking);

        uint length = (uint)escapedString.Length + 2;

        // Use unsigned comparison for efficient bounds check
        if (length > 0x0FFFFFFF)
        {
            ThrowHelper.ThrowArgumentException_ValueTooLarge(length);
        }

        // Shift it and OR in the value type.
        length <<= 4;
        length |= (uint)DynamicValueType.NormalizedQuotedUtf8String;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(offset), length);
        int index = offset + 4;
        _valueBacking[index++] = JsonConstants.Quote;
        escapedString.CopyTo(_valueBacking.AsSpan(index));
        index += escapedString.Length;
        _valueBacking[index++] = JsonConstants.Quote;
        return offset | StringFacts(escapedString);
    }

    /// <summary>
    /// Stores a pre-baked dynamic value in the value buffer and returns its offset.
    /// The value must contain the complete encoded representation including the 4-byte header,
    /// as produced by the code generator for known property names.
    /// </summary>
    /// <param name="prebakedValue">The complete pre-baked value including header and payload.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    public int StorePrebakedValue(ReadOnlySpan<byte> prebakedValue)
    {
        int offset = _valueOffset;
        _valueOffset += prebakedValue.Length;
        Enlarge(_valueOffset, ref _valueBacking);
        prebakedValue.CopyTo(_valueBacking.AsSpan(offset));
        return offset;
    }

    /// <summary>
    /// What a number's text is, for the row that will hold the stored value: the store functions return it in the
    /// spare bits of the location (see <see cref="DbRow.NumberShapeShift"/>), so that a row written by a mutation
    /// says what a parsed row says.
    /// </summary>
    /// <param name="text">The number's text.</param>
    /// <returns><see cref="DbRow.NumberIntegerLiteral"/> or <see cref="DbRow.NumberFractionOrExponent"/>.</returns>
    private static int NumberFacts(ReadOnlySpan<byte> text)
    {
        return text.IndexOfAny((byte)'.', (byte)'e', (byte)'E') < 0 ? (int)DbRow.NumberIntegerLiteral : (int)DbRow.NumberFractionOrExponent;
    }

    /// <summary>What a stored string's text is, as <see cref="NumberFacts"/> for a number: <see cref="DbRow.StringIsAscii"/> when no byte is above 0x7F.</summary>
    /// <param name="text">The string's stored text, without its quotes.</param>
    /// <returns>The facts.</returns>
    private static int StringFacts(ReadOnlySpan<byte> text)
    {
#if NET
        return System.Text.Ascii.IsValid(text) ? (int)DbRow.StringIsAscii : 0;
#else
        return 0;
#endif
    }

    /// <summary>
    /// Stores a raw unescaped number value in the dynamic value buffer and returns its offset.
    /// </summary>
    /// <param name="unescapedNumberValue">The unescaped number value to store.</param>
    /// <returns>The offset of the stored value in the value buffer.</returns>
    protected int StoreRawNumberValue(ReadOnlySpan<byte> unescapedNumberValue)
    {
        JsonWriterHelper.ValidateNumber(unescapedNumberValue);
        int offset = _valueOffset;

        // We write the value buffer offset here, to save doing it again later.
        _valueOffset += unescapedNumberValue.Length + 4;

        Enlarge(_valueOffset, ref _valueBacking);

        uint length = (uint)unescapedNumberValue.Length;

        // Use unsigned comparison for efficient bounds check
        if (length > 0x0FFFFFFF)
        {
            ThrowHelper.ThrowArgumentException_ValueTooLarge(length);
        }

        // Shift it and OR in the value type.
        length <<= 4;
        length |= (uint)DynamicValueType.Number;

        BitConverter.TryWriteBytes(_valueBacking.AsSpan(offset), length);
        unescapedNumberValue.CopyTo(_valueBacking.AsSpan(offset + 4));

        return offset | NumberFacts(unescapedNumberValue);
    }

    /// <summary>
    /// Reads an unescaped UTF-8 string from the dynamic value buffer at the specified offset.
    /// </summary>
    /// <param name="offset">The offset in the value buffer where the string is stored.</param>
    /// <returns>A memory span containing the unescaped UTF-8 string data.</returns>
    protected ReadOnlyMemory<byte> ReadDynamicUnescapedUtf8String(int offset)
    {
        // The first 4 bytes are the type and length
        uint length = BitConverter.ToUInt32(_valueBacking!, offset);

        Debug.Assert((DynamicValueType)(length & 0xF) == DynamicValueType.UnescapedUtf8String, $"Expected Unescaped UTF8 string at {offset}");

        length >>= 4;

        return _valueBacking.AsMemory(offset + 4, (int)length);
    }

    /// <summary>
    /// Reads a simple dynamic value (string, number, boolean, or null) from the dynamic value buffer at the specified offset.
    /// </summary>
    /// <param name="offset">The offset in the value buffer where the value is stored.</param>
    /// <param name="includeQuotes">Whether to include quotes in the result for string values.</param>
    /// <returns>A memory span containing the dynamic value data.</returns>
    protected ReadOnlyMemory<byte> ReadRawSimpleDynamicValue(int offset, bool includeQuotes)
    {
        // The first 4 bytes are the type and length
        uint length = BitConverter.ToUInt32(_valueBacking!, offset);

        var valueType = (DynamicValueType)(length & 0xF);
        Debug.Assert(valueType is DynamicValueType.QuotedUtf8String or DynamicValueType.NormalizedQuotedUtf8String or DynamicValueType.Number or DynamicValueType.Boolean or DynamicValueType.Null, $"Expected simple value at {offset}");

        length >>= 4;

        int start;

        if (!includeQuotes && valueType is DynamicValueType.QuotedUtf8String or DynamicValueType.NormalizedQuotedUtf8String)
        {
            start = offset + 5;
            length -= 2;
        }
        else
        {
            start = offset + 4;
        }

        return _valueBacking.AsMemory(start, (int)length);
    }

    /// <summary>
    /// Reads a simple dynamic value (string, number, boolean, or null) from the dynamic value buffer at the specified offset.
    /// </summary>
    /// <param name="offset">The offset in the value buffer where the value is stored.</param>
    /// <returns>A memory span containing the dynamic value data.</returns>
    protected ReadOnlyMemory<byte> ReadRawSimpleDynamicValue(int offset)
    {
        // The first 4 bytes are the type and length
        uint length = BitConverter.ToUInt32(_valueBacking!, offset);

        var valueType = (DynamicValueType)(length & 0xF);
        Debug.Assert(valueType is DynamicValueType.QuotedUtf8String or DynamicValueType.NormalizedQuotedUtf8String or DynamicValueType.Number or DynamicValueType.Boolean or DynamicValueType.Null, $"Expected simple value at {offset}");

        length >>= 4;

        int start;

        if (valueType is DynamicValueType.QuotedUtf8String or DynamicValueType.NormalizedQuotedUtf8String)
        {
            start = offset + 5;
            length -= 2;
        }
        else
        {
            start = offset + 4;
        }

        return _valueBacking.AsMemory(start, (int)length);
    }

    /// <summary>
    /// Attempts to get the index of a named property value within a JSON object using a character span property name.
    /// </summary>
    /// <param name="index">The index of the JSON object.</param>
    /// <param name="propertyName">The name of the property to find.</param>
    /// <param name="valueIndex">The index of the property value if found.</param>
    /// <returns><see langword="true"/> if the property is found; otherwise, <see langword="false"/>.</returns>
    protected bool TryGetNamedPropertyValueIndexUnsafe(int index, ReadOnlySpan<char> propertyName, out int valueIndex)
    {
        DbRow row = _parsedData.Get(index);

        CheckExpectedType(JsonTokenType.StartObject, row.TokenType);

        // Only one row means it was EndObject.
        if (!row.FromExternalDocument && row.NumberOfRows == 1)
        {
            valueIndex = -1;
            return false;
        }

        int maxBytes = JsonReaderHelper.s_utf8Encoding.GetMaxByteCount(propertyName.Length);

        byte[]? byteBuffer = null;

        Span<byte> utf8Name =
            maxBytes < JsonConstants.StackallocByteThreshold
                ? stackalloc byte[JsonConstants.StackallocByteThreshold]
                : (byteBuffer = ArrayPool<byte>.Shared.Rent(maxBytes)).AsSpan();

        try
        {
            int len = JsonReaderHelper.GetUtf8FromText(propertyName, utf8Name);
            utf8Name = utf8Name.Slice(0, len);

            return TryGetNamedPropertyValueIndexUnsafe(
                index,
                utf8Name,
                out valueIndex);
        }
        finally
        {
            if (byteBuffer is byte[] b)
            {
                ArrayPool<byte>.Shared.Return(b, clearArray: true);
            }
        }
    }

    /// <summary>
    /// Attempts to get the index of a named property value within a JSON object using a UTF-8 byte span property name.
    /// </summary>
    /// <param name="startIndex">The starting index of the JSON object.</param>
    /// <param name="propertyName">The UTF-8 encoded name of the property to find.</param>
    /// <param name="valueIndex">The index of the property value if found.</param>
    /// <returns><see langword="true"/> if the property is found; otherwise, <see langword="false"/>.</returns>
    protected bool TryGetNamedPropertyValueIndexUnsafe(
        int startIndex,
        ReadOnlySpan<byte> propertyName,
        out int valueIndex)
    {
        DbRow row = _parsedData.Get(startIndex);

        CheckExpectedType(JsonTokenType.StartObject, row.TokenType);

        // Only one row means it was EndObject.
        if (!row.FromExternalDocument && row.NumberOfRows == 1)
        {
            valueIndex = -1;
            return false;
        }

        int endIndex = startIndex + GetDbSizeUnsafe(startIndex, false); // checked(row.NumberOfRows * DbRow.Size + startIndex);

        DbRow endObjectRow = _parsedData.Get(endIndex);

        if (endObjectRow.HasPropertyMap)
        {
            return TryGetNamedPropertyValueFromPropertyMap(endObjectRow.SizeOrLengthOrPropertyMapIndex, propertyName, out valueIndex);
        }

        return TryGetNamedPropertyValueIndexUnsafe(ref _parsedData, startIndex, endIndex, propertyName, out valueIndex);
    }

    /// <summary>
    /// Try to resolve the given UTF-8 JSON pointer.
    /// </summary>
    /// <param name="jsonPointerUtf8">The UTF-8 JSON pointer to resolve.</param>
    /// <param name="startRowIndex">The index of the element.</param>
    /// <param name="resultIndex">The index of the result, if it could be resolved. Otherwise <c>-1</c>.</param>
    /// <returns><see langword="true"/> if the pointer could be resolved, otherwise <see langword="false"/>.</returns>
    [CLSCompliant(false)]
    protected bool TryResolveJsonPointerUnsafe(ReadOnlySpan<byte> jsonPointerUtf8, int startRowIndex, out int resultIndex)
    {
        int currentRowIndex = startRowIndex;

        int index = 0;
        int startRun = 0;
        byte[]? decodedComponentBytes = null;
        Span<byte> decodedComponent =
            jsonPointerUtf8.Length < JsonConstants.StackallocByteThreshold
                ? stackalloc byte[jsonPointerUtf8.Length]
                : (decodedComponentBytes = ArrayPool<byte>.Shared.Rent(jsonPointerUtf8.Length));

        try
        {
            while (index < jsonPointerUtf8.Length)
            {
                if (index == 0 && jsonPointerUtf8[index] == (byte)'#')
                {
                    ++index;
                }

                if (index >= jsonPointerUtf8.Length)
                {
                    break;
                }

                if (jsonPointerUtf8[index] == (byte)'/')
                {
                    ++index;
                }

                startRun = index;

                while (index < jsonPointerUtf8.Length && jsonPointerUtf8[index] != (byte)'/')
                {
                    ++index;
                }

                // We've either reached the fragment.Length (so have to go 1 back from the end)
                // or we're sitting on the terminating '/'
                int endRun = index;
                ReadOnlySpan<byte> encodedComponent = jsonPointerUtf8[startRun..endRun];
                int decodedWritten = Utf8JsonPointerTools.DecodePointer(encodedComponent, decodedComponent);
                ReadOnlySpan<byte> component = decodedComponent[..decodedWritten];
                JsonTokenType currentTokenType = _parsedData.GetJsonTokenType(currentRowIndex);
                if (currentTokenType == JsonTokenType.StartObject)
                {
                    if (TryGetNamedPropertyValueIndexUnsafe(currentRowIndex, component, out int next))
                    {
                        currentRowIndex = next;
                    }
                    else
                    {
                        // We were unable to find the element at that location.
                        resultIndex = -1;
                        return false;
                    }
                }
                else if (currentTokenType == JsonTokenType.StartArray)
                {
                    if (!IsValidRfc6901ArrayIndex(component, out int targetArrayIndex))
                    {
                        resultIndex = -1;
                        return false;
                    }

                    if (targetArrayIndex >= GetArrayLengthUnsafe(currentRowIndex))
                    {
                        resultIndex = -1;
                        return false;
                    }

                    currentRowIndex = GetArrayIndexElementUnsafe(currentRowIndex, targetArrayIndex);
                }
                else
                {
                    // Current element is a scalar — cannot navigate further.
                    resultIndex = -1;
                    return false;
                }
            }

            resultIndex = currentRowIndex;
            return true;
        }
        finally
        {
            if (decodedComponentBytes is byte[] dcb)
            {
                ArrayPool<byte>.Shared.Return(dcb);
            }
        }
    }

    /// <summary>
    /// Validates that a decoded JSON Pointer segment is a valid RFC 6901 array index
    /// and parses it.
    /// </summary>
    /// <param name="segment">The decoded pointer segment.</param>
    /// <param name="arrayIndex">The parsed array index when valid.</param>
    /// <returns><see langword="true"/> if the segment is a valid non-negative integer
    /// with no leading zeros and all bytes consumed; otherwise, <see langword="false"/>.</returns>
    private static bool IsValidRfc6901ArrayIndex(ReadOnlySpan<byte> segment, out int arrayIndex)
    {
        arrayIndex = -1;

        if (segment.Length == 0)
        {
            return false;
        }

        // Leading zeros are invalid per RFC 6901 (except "0" itself).
        if (segment.Length > 1 && segment[0] == (byte)'0')
        {
            return false;
        }

        // All bytes must be consumed to reject inputs like "1e0".
        return Utf8Parser.TryParse(segment, out arrayIndex, out int bytesConsumed)
            && bytesConsumed == segment.Length
            && arrayIndex >= 0;
    }

    /// <summary>
    /// Gets the length of the JSON array at the specified index without performing any safety checks.
    /// </summary>
    /// <param name="index">The index of the start of the array.</param>
    /// <returns>The length of the array.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    protected int GetArrayLengthUnsafe(int index)
    {
        DbRow row = _parsedData.Get(index);

        CheckExpectedType(JsonTokenType.StartArray, row.TokenType);

        return row.SizeOrLengthOrPropertyMapIndex;
    }

    /// <summary>
    /// Gets the named property value from a specific <see cref="MetadataDb"/>.
    /// </summary>
    /// <param name="parsedData">The parsed data. This is used in place of the document's own MetadataDb.</param>
    /// <param name="startIndex">The index of the first property name.</param>
    /// <param name="endIndex">The index of the last property value.</param>
    /// <param name="propertyName">The unescaped property name to look up.</param>
    /// <param name="valueIndex">The index of the value corresponding to the given property name.</param>
    /// <returns><see langword="true"/> if the property with the given name is found.</returns>
    protected bool TryGetNamedPropertyValueIndexUnsafe(ref MetadataDb parsedData, int startIndex, int endIndex, ReadOnlySpan<byte> propertyName, out int valueIndex)
    {
        Span<byte> utf8UnescapedStack = stackalloc byte[JsonConstants.StackallocByteThreshold];
        int index = endIndex - DbRow.Size;
        while (index > startIndex)
        {
            DbRow row = parsedData.Get(index);
            Debug.Assert(row.TokenType != JsonTokenType.PropertyName);

            // Move before the value
            if (row.IsSimpleValue)
            {
                index -= DbRow.Size;
            }
            else
            {
                Debug.Assert(row.NumberOfRows > 0);
                index -= DbRow.Size * (row.NumberOfRows + 1);
            }

            row = parsedData.Get(index);

            Debug.Assert(row.TokenType == JsonTokenType.PropertyName);

            ReadOnlySpan<byte> currentPropertyName = GetRawSimpleValueUnsafe(ref parsedData, index, false).Span;

            if (row.HasComplexChildren)
            {
                // An escaped property name will be longer than an unescaped candidate, so only unescape
                // when the lengths are compatible. Use unsigned comparison for optimization.
                if ((uint)currentPropertyName.Length > (uint)propertyName.Length)
                {
                    int idx = currentPropertyName.IndexOf(JsonConstants.BackSlash);
                    Debug.Assert(idx >= 0);

                    // If everything up to where the property name has a backslash matches, keep going.
                    // Use unsigned comparison for index validation
                    if ((uint)propertyName.Length > (uint)idx &&
                        currentPropertyName.Slice(0, idx).SequenceEqual(propertyName.Slice(0, idx)))
                    {
                        int remaining = currentPropertyName.Length - idx;
                        int written = 0;
                        byte[]? rented = null;

                        try
                        {
                            Span<byte> utf8Unescaped = remaining <= utf8UnescapedStack.Length ?
                                utf8UnescapedStack :
                                (rented = ArrayPool<byte>.Shared.Rent(remaining));

                            // Only unescape the part we haven't processed.
                            JsonReaderHelper.Unescape(currentPropertyName.Slice(idx), utf8Unescaped, 0, out written);

                            // If the unescaped remainder matches the input remainder, it's a match.
                            if (utf8Unescaped.Slice(0, written).SequenceEqual(propertyName.Slice(idx)))
                            {
                                // If the property name is a match, the answer is the next element.
                                valueIndex = index + DbRow.Size;
                                return true;
                            }
                        }
                        finally
                        {
                            if (rented != null)
                            {
                                rented.AsSpan(0, written).Clear();
                                ArrayPool<byte>.Shared.Return(rented);
                            }
                        }
                    }
                }
            }
            else if (currentPropertyName.SequenceEqual(propertyName))
            {
                // If the property name is a match, the answer is the next element.
                valueIndex = index + DbRow.Size;
                return true;
            }

            // Move to the previous value
            index -= DbRow.Size;
        }

        valueIndex = -1;
        return false;
    }

    /// <summary>
    /// Appends a copy of the element's metadb rows to the given database, for a value that is
    /// being captured from this document and later spliced back into this same document.
    /// </summary>
    /// <param name="index">The starting metadb byte index of the element.</param>
    /// <param name="db">The database to append the rows to.</param>
    /// <remarks>
    /// <para>
    /// A cross-document capture (<see cref="IJsonDocument.AppendElementToMetadataDb"/>) records
    /// simple values as external-reference rows addressed by ROW INDEX into the source document.
    /// When the source document is also the destination, any subsequent row-table surgery
    /// (remove, insert) shifts those indices and the captured reference resolves to the wrong
    /// row — or to itself, producing an unbounded read cycle. See issue #954.
    /// </para>
    /// <para>
    /// This method instead copies the row run verbatim: row locations are byte offsets into
    /// this document's backing buffers (original text, value backing), which are append-only
    /// and therefore stable across row-table surgery. The single transformation applied is to
    /// an end-object row carrying a property-map index, which is restored to its plain length:
    /// the map's entries hold absolute row positions that will not survive the splice.
    /// </para>
    /// </remarks>
    internal void AppendSameDocumentElementRows(int index, ref MetadataDb db)
    {
        int byteSize = GetDbSizeUnsafe(index, true);
        for (int i = index; i < index + byteSize; i += DbRow.Size)
        {
            DbRow row = _parsedData.Get(i);
            if (!row.FromExternalDocument && row.TokenType == JsonTokenType.EndObject && row.RawSizeOrLength < 0)
            {
                db.Append(new DbRow(JsonTokenType.EndObject, row.LocationOrIndex, GetLengthOfEndToken(row.SizeOrLengthOrPropertyMapIndex), row.NumberOfRows, hasComplexChildren: false));
            }
            else
            {
                db.Append(in row);
            }
        }
    }

    /// <summary>
    /// Copies the metadb segment and only the referenced value backing from this document
    /// into a target document for a freeze operation, compacting the value backing into a
    /// raw-JSON region followed by a DynamicValue region.
    /// </summary>
    /// <param name="target">The target document to initialize.</param>
    /// <param name="index">The starting metadb byte index of the element to freeze.</param>
    /// <param name="byteSize">The byte size of the metadb segment.</param>
    /// <param name="rawJsonLength">The length of this document's raw-JSON backing region;
    /// value rows whose location is below this point into the original parsed JSON and carry
    /// no DynamicValue header (the same <c>location &lt; rawJsonLength</c> convention used by
    /// the value readers).</param>
    /// <returns>The length of the raw-JSON region written to the target's value backing. The
    /// caller must assign this to the target's raw-JSON length so the frozen document reads
    /// raw and dynamic values back with the same discriminator.</returns>
    internal int CopyFreezeState(JsonDocument target, int index, int byteSize, int rawJsonLength)
    {
        target._parsedData = _parsedData.CopySegmentRaw(index, index + byteSize);

        if (_valueBacking == null || _valueOffset <= 0)
        {
            return 0;
        }

        // The value backing is compacted into two regions, each holding only the referenced
        // values for this segment:
        //  - Raw-JSON values (location < rawJsonLength) carry no header. Strings and property
        //    names are copied with their surrounding quotes (location points one past the
        //    opening quote); numbers are copied verbatim. These occupy [0..rawRegionLength).
        //  - DynamicValue blobs ([4-byte header: length << 4 | type][data]) keep their layout
        //    and follow the raw region.
        // The caller sets the target's raw-JSON length to rawRegionLength, so the frozen
        // document resolves each row to the correct region via the same location comparison.

        // Pass 1: size each region so they can be laid out contiguously in one buffer.
        int rawRegionLength = 0;
        int dynamicRegionLength = 0;
        for (int i = 0; i < byteSize; i += DbRow.Size)
        {
            DbRow row = target._parsedData.Get(i);
            if (row.FromExternalDocument || row.TokenType is not (JsonTokenType.String or JsonTokenType.Number or JsonTokenType.PropertyName))
            {
                continue;
            }

            int loc = row.LocationOrIndex;
            if (loc < rawJsonLength)
            {
                bool quoted = row.TokenType is JsonTokenType.String or JsonTokenType.PropertyName;
                rawRegionLength += row.SizeOrLengthOrPropertyMapIndex + (quoted ? 2 : 0);
            }
            else
            {
                uint header = BitConverter.ToUInt32(_valueBacking, loc);
                dynamicRegionLength += 4 + (int)(header >> 4);
            }
        }

        if (rawRegionLength == 0 && dynamicRegionLength == 0)
        {
            return 0;
        }

        byte[] targetBacking = ArrayPool<byte>.Shared.Rent(rawRegionLength + dynamicRegionLength);
        int rawWrite = 0;
        int dynamicWrite = rawRegionLength;

        // Pass 2: copy each value into its region and rewrite the row's location.
        for (int i = 0; i < byteSize; i += DbRow.Size)
        {
            DbRow row = target._parsedData.Get(i);
            if (row.FromExternalDocument || row.TokenType is not (JsonTokenType.String or JsonTokenType.Number or JsonTokenType.PropertyName))
            {
                continue;
            }

            int loc = row.LocationOrIndex;
            if (loc < rawJsonLength)
            {
                bool quoted = row.TokenType is JsonTokenType.String or JsonTokenType.PropertyName;
                int sourceStart = quoted ? loc - 1 : loc;
                int copyLength = row.SizeOrLengthOrPropertyMapIndex + (quoted ? 2 : 0);

                Buffer.BlockCopy(_valueBacking, sourceStart, targetBacking, rawWrite, copyLength);

                // Preserve the convention: location points one past the opening quote for
                // quoted tokens, or at the value start for numbers.
                target._parsedData.SetRowLocation(i, quoted ? rawWrite + 1 : rawWrite);
                rawWrite += copyLength;
            }
            else
            {
                uint header = BitConverter.ToUInt32(_valueBacking, loc);
                int storedSize = 4 + (int)(header >> 4);

                Buffer.BlockCopy(_valueBacking, loc, targetBacking, dynamicWrite, storedSize);
                target._parsedData.SetRowLocation(i, dynamicWrite);
                dynamicWrite += storedSize;
            }
        }

        target._valueBacking = targetBacking;
        target._valueOffset = dynamicWrite;
        return rawRegionLength;
    }

    /// <summary>
    /// Disposes of the core resources used by the JSON document, including returning rented arrays to their pools.
    /// </summary>
    protected void DisposeCore()
    {
        _parsedData.Dispose();

        if (_propertyMapBacking != null)
        {
            // The property map is a rented array, so we need to return it to the pool.
            byte[]? propertyMapBacking = Interlocked.Exchange(ref _propertyMapBacking, null);
            if (propertyMapBacking != null)
            {
                // It does not need to be cleared as it contains no sensitive data
                ArrayPool<byte>.Shared.Return(propertyMapBacking);
            }
        }

        if (_bucketsBacking != null)
        {
            // The buckets are a rented array, so we need to return it to the pool.
            int[]? bucketsBacking = Interlocked.Exchange(ref _bucketsBacking, null);
            if (bucketsBacking != null)
            {
                // It does not need to be cleared as it contains no sensitive data
                ArrayPool<int>.Shared.Return(bucketsBacking);
            }
        }

        if (_entriesBacking != null)
        {
            byte[]? entriesBacking = Interlocked.Exchange(ref _entriesBacking, null);
            if (entriesBacking != null)
            {
                // It does not need to be cleared as it contains no sensitive data
                ArrayPool<byte>.Shared.Return(entriesBacking);
            }
        }

        if (_valueBacking != null)
        {
            byte[]? valueBacking = Interlocked.Exchange(ref _valueBacking, null);
            if (valueBacking != null)
            {
                valueBacking.AsSpan(0, _valueOffset).Clear();
                ArrayPool<byte>.Shared.Return(valueBacking);
            }
        }
    }

    /// <summary>
    /// Resets the core storage state so a pooled document instance can be reused after
    /// <see cref="DisposeCore"/> has returned its buffers. Clears the buffer offsets, the interned
    /// literal indices, and the metadata database reference.
    /// </summary>
    private protected void ResetCoreForReuse()
    {
        _raw = default;
        _parsedData = default;
        _valueOffset = 0;
        _propertyMapOffset = 0;
        _bucketOffset = 0;
        _entryOffset = 0;
        _nullIndex = -1;
        _trueIndex = -1;
        _falseIndex = -1;
    }

    /// <summary>
    /// Gets the hash code for the JSON element at the specified index using an unsafe method that doesn't validate input.
    /// </summary>
    /// <param name="index">The index of the element to get the hash code for.</param>
    /// <returns>The hash code of the element.</returns>
    protected int GetHashCodeUnsafe(int index)
    {
        return _parsedData.GetJsonTokenType(index) switch
        {
            JsonTokenType.StartArray => GetHashCodeForArray(index),
            JsonTokenType.StartObject => GetHashCodeForObject(index),
            JsonTokenType.Number => GetHashCodeForNumber(index),
            JsonTokenType.String => GetHashCodeForString(index),
            JsonTokenType.PropertyName => GetHashCodeForProperty(index),
            JsonTokenType.True => true.GetHashCode(),
            JsonTokenType.False => false.GetHashCode(),
            JsonTokenType.Null => s_nullHashCode,
            _ => s_undefinedHashCode,
        };
    }

    private int GetHashCodeForProperty(int index)
    {
        HashCode code = default;
        code.Add(GetHashCodeForString(index));
        code.Add(GetHashCodeUnsafe(index + DbRow.Size));
        return code.ToHashCode();
    }

    private int GetHashCodeForString(int index)
    {
        ReadOnlySpan<byte> value = GetRawSimpleValueUnsafe(index, false).Span;
        return GetHashCodeForString(value);
    }

    /// <summary>
    /// Gets the hash code for a string value, as string equality reads it.
    /// </summary>
    /// <param name="value">The raw UTF-8 text of the string, without its quotes, which may contain escapes.</param>
    /// <returns>The hash code for the specified value.</returns>
    /// <remarks>
    /// The hash is Marvin, with the process's random seed, over the unescaped text, so distinct strings spread across
    /// a hash table and an attacker cannot choose strings that collide. An escape is read as string equality reads
    /// it (as generalized UTF-8), so <c>"A"</c> and <c>"\u0041"</c>, and an escaped lone surrogate and the bytes it is
    /// read as, have one hash code.
    /// </remarks>
    internal static int GetHashCodeForString(ReadOnlySpan<byte> value)
    {
        int backslash = value.IndexOf(JsonConstants.BackSlash);
        if (backslash < 0)
        {
            return Marvin.ComputeHash32(value, Marvin.DefaultSeed);
        }

        byte[]? rented = null;
        Span<byte> buffer = value.Length <= JsonConstants.StackallocByteThreshold
            ? stackalloc byte[JsonConstants.StackallocByteThreshold]
            : (rented = ArrayPool<byte>.Shared.Rent(value.Length));

        int written = 0;
        try
        {
            JsonReaderHelper.UnescapeToGeneralizedUtf8(value, buffer, backslash, out written);
            return Marvin.ComputeHash32(buffer.Slice(0, written), Marvin.DefaultSeed);
        }
        finally
        {
            if (rented is not null)
            {
                // Clear the buffer to avoid leaking sensitive information.
                rented.AsSpan(0, written).Clear();
                ArrayPool<byte>.Shared.Return(rented);
            }
        }
    }

    /// <summary>
    /// Gets the hash code for a number value, as number equality reads it.
    /// </summary>
    /// <param name="value">The raw UTF-8 text of the number.</param>
    /// <returns>The hash code for the specified value.</returns>
    /// <remarks>
    /// Equal numbers have the same sign, exponent and significand in normal form (see
    /// <see cref="JsonElementHelpers.ParseNumber(ReadOnlySpan{byte}, out bool, out ReadOnlySpan{byte}, out ReadOnlySpan{byte}, out int)"/>),
    /// but the significand can be split between its integral and fractional digits in more than one way (as for
    /// <c>12345.6</c> and <c>1.23456e4</c>), so the significand is hashed whole, with Marvin and the process's random
    /// seed.
    /// </remarks>
    internal static int GetHashCodeForNumber(ReadOnlySpan<byte> value)
    {
        JsonElementHelpers.ParseNumber(value, out bool isNegative, out ReadOnlySpan<byte> integral, out ReadOnlySpan<byte> fractional, out int exponent);

        int significandHash;
        if (fractional.IsEmpty)
        {
            significandHash = Marvin.ComputeHash32(integral, Marvin.DefaultSeed);
        }
        else if (integral.IsEmpty)
        {
            significandHash = Marvin.ComputeHash32(fractional, Marvin.DefaultSeed);
        }
        else
        {
            int length = integral.Length + fractional.Length;
            byte[]? rented = null;
            Span<byte> significand = length <= JsonConstants.StackallocByteThreshold
                ? stackalloc byte[JsonConstants.StackallocByteThreshold]
                : (rented = ArrayPool<byte>.Shared.Rent(length));

            integral.CopyTo(significand);
            fractional.CopyTo(significand.Slice(integral.Length));
            significandHash = Marvin.ComputeHash32(significand.Slice(0, length), Marvin.DefaultSeed);

            if (rented is not null)
            {
                ArrayPool<byte>.Shared.Return(rented);
            }
        }

        HashCode code = default;
        code.Add(isNegative);
        code.Add(significandHash);
        code.Add(exponent);
        return code.ToHashCode();
    }

    private int GetHashCodeForNumber(int index)
    {
        return GetHashCodeForNumber(GetRawSimpleValueUnsafe(index, false).Span);
    }

    private int GetHashCodeForObject(int index)
    {
        // We have to be a JSON document!
        Debug.Assert(this is IJsonDocument);

        ObjectEnumerator enumerator = new((IJsonDocument)this, index);

        DbRow row = _parsedData.Get(index);
        int arrayLength = row.SizeOrLengthOrPropertyMapIndex;

        // This is likely to be recursive, so we are conservative in our stack buffer
        // Build a list of hashes of all the properties (name/value pairs).
        using ValueListBuilder<int> valueListBuilder = new(stackalloc int[JsonConstants.StackallocByteThreshold / sizeof(int)]);

        while (enumerator.MoveNext())
        {
            valueListBuilder.Append(GetHashCodeUnsafe(enumerator.CurrentIndex));
        }

        // Then sort them by hash code for stability
        // (as we are property order independent)
        valueListBuilder.Sort();

        // Then build the hash from the ordered list
        HashCode hash = default;

        ReadOnlySpan<int> span = valueListBuilder.AsSpan();
        for (int i = 0; i < span.Length; ++i)
        {
            hash.Add(span[i]);
        }

        return hash.ToHashCode();
    }

    private int GetHashCodeForArray(int index)
    {
        HashCode hash = default;

        // We have to be a JSON document!
        Debug.Assert(this is IJsonDocument);

        ArrayEnumerator enumerator = new((IJsonDocument)this, index);
        while (enumerator.MoveNext())
        {
            hash.Add(GetHashCodeUnsafe(enumerator.CurrentIndex));
        }

        return hash.ToHashCode();
    }

    /// <summary>
    /// Gets the null hash code.
    /// </summary>
    internal static readonly int s_nullHashCode = CreateNullHashCode();

    /// <summary>
    /// Gets the undefined hash code.
    /// </summary>
    internal static readonly int s_undefinedHashCode = CreateUndefinedHashCode();

    private static int CreateNullHashCode()
    {
        HashCode code = default;
        code.Add((object?)null);
        return code.ToHashCode();
    }

    private static int CreateUndefinedHashCode()
    {
        HashCode code = default;

        // We'll pick a random value and use it as our undefined hash code.
        code.Add(Guid.NewGuid());
        return code.ToHashCode();
    }
}
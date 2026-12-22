using System;
using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Soenneker.Json.TrimConverter;

/// <summary>
/// Trims JSON string values when reading and preserves them unchanged when writing.
/// </summary>
public sealed class TrimJsonConverter : JsonConverter<string?>
{
    /// <summary>
    /// Reads a JSON string and removes leading and trailing whitespace.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <param name="typeToConvert">The type to convert.</param>
    /// <param name="options">The options.</param>
    /// <returns>The trimmed string, or <see langword="null"/> for JSON null.</returns>
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
            return null;

        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException($"Expected a JSON string but found {reader.TokenType}.");

        if (!reader.HasValueSequence && !reader.ValueIsEscaped)
        {
            ReadOnlySpan<byte> value = reader.ValueSpan;
            if (value.IsEmpty || (value[0] is > 32 and < 128 && value[^1] is > 32 and < 128))
                return reader.GetString();

            // Space is the only ASCII whitespace allowed unescaped in a JSON string.
            if (value.Length >= 64 && (value[0] == ' ' || value[^1] == ' '))
            {
                int start = value.IndexOfAnyExcept((byte)' ');
                if (start < 0)
                    return string.Empty;

                ReadOnlySpan<byte> trimmed = value[start..(value.LastIndexOfAnyExcept((byte)' ') + 1)];
                if (Ascii.IsValid(trimmed))
                    return Encoding.ASCII.GetString(trimmed);

                // Long runs of space do not need to be decoded, pooled or cleared.
                // Invalid UTF-8 still goes through the reader for its usual exception.
                if (trimmed.Length <= value.Length / 2 && DecodeTrimmed(trimmed) is { } text)
                    return text;
            }
            else if (Ascii.IsValid(value))
                return Encoding.ASCII.GetString(value[Ascii.Trim(value)]);
        }

        long length = reader.HasValueSequence ? reader.ValueSequence.Length : reader.ValueSpan.Length;
        if (length > Array.MaxLength)
            return reader.GetString()?.Trim();

        char[]? rented = null;
        Span<char> buffer = length <= 512 ? stackalloc char[(int)length] : (rented = ArrayPool<char>.Shared.Rent((int)length));
        try
        {
            int written = reader.CopyString(buffer);
            return buffer[..written].Trim().ToString();
        }
        finally
        {
            if (rented is not null)
                ArrayPool<char>.Shared.Return(rented, clearArray: true);
        }
    }

    private static string? DecodeTrimmed(ReadOnlySpan<byte> bytes)
    {
        char[]? rented = null;
        Span<char> buffer = bytes.Length <= 512 ? stackalloc char[bytes.Length] : (rented = ArrayPool<char>.Shared.Rent(bytes.Length));
        try
        {
            if (System.Text.Unicode.Utf8.ToUtf16(bytes, buffer, out _, out int written, replaceInvalidSequences: false) != OperationStatus.Done)
                return null;

            // Space removal can expose other Unicode whitespace at either end.
            return buffer[..written].Trim().ToString();
        }
        finally
        {
            if (rented is not null)
                ArrayPool<char>.Shared.Return(rented, clearArray: true);
        }
    }

    /// <summary>
    /// Writes the string without trimming it.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="value">The value.</param>
    /// <param name="options">The options.</param>
    public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value);
    }
}

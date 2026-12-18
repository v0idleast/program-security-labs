using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace StudyForge.Application.Documents;

/// <summary>
/// Turns the bytes of a text file into a string. Recognises UTF-8 and UTF-16 byte-order marks,
/// strict UTF-8 without a BOM, and the legacy Cyrillic code page Windows-1251 (common for Ukrainian
/// TXT files saved by older Windows editors). Binary data is rejected.
/// </summary>
public static class PlainTextDecoder
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Decodes <paramref name="bytes"/>; returns <c>false</c> for data that is not text.</summary>
    public static bool TryDecode(ReadOnlySpan<byte> bytes, [NotNullWhen(true)] out string? text)
    {
        text = null;
        string decoded;
        try
        {
            decoded = bytes switch
            {
                [0xEF, 0xBB, 0xBF, ..] => StrictUtf8.GetString(bytes[3..]),
                [0xFF, 0xFE, ..] => new UnicodeEncoding(bigEndian: false, byteOrderMark: false, throwOnInvalidBytes: true).GetString(bytes[2..]),
                [0xFE, 0xFF, ..] => new UnicodeEncoding(bigEndian: true, byteOrderMark: false, throwOnInvalidBytes: true).GetString(bytes[2..]),
                _ => DecodeWithoutBom(bytes),
            };
        }
        catch (DecoderFallbackException)
        {
            return false;
        }

        if (!LooksLikeText(decoded))
        {
            return false;
        }

        text = decoded;
        return true;
    }

    private static string DecodeWithoutBom(ReadOnlySpan<byte> bytes)
    {
        try
        {
            return StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            // Not UTF-8: a single-byte code page. In Windows-1251 text every letter of a Cyrillic word is a
            // high byte, so high bytes come in runs; accented letters of Latin-1 text stand alone ("Café").
            var high = 0;
            var inRuns = 0;
            for (var i = 0; i < bytes.Length; i++)
            {
                if (bytes[i] >= 0x80)
                {
                    high++;
                    if ((i > 0 && bytes[i - 1] >= 0x80) || (i + 1 < bytes.Length && bytes[i + 1] >= 0x80))
                    {
                        inRuns++;
                    }
                }
            }

            var encoding = inRuns * 2 >= high ? CodePagesEncodingProvider.Instance.GetEncoding(1251)! : Encoding.Latin1;
            return encoding.GetString(bytes);
        }
    }

    /// <summary>No NUL characters and almost no other control characters (binary files have many).</summary>
    private static bool LooksLikeText(string text)
    {
        var control = 0;
        foreach (var c in text)
        {
            if (c == '\0')
            {
                return false;
            }

            if (char.IsControl(c) && c is not ('\n' or '\r' or '\t' or '\f'))
            {
                control++;
            }
        }

        return control * 1000 <= text.Length;
    }
}

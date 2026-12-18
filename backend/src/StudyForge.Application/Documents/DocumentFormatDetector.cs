using System.IO.Compression;
using System.Text;
using StudyForge.Application.Exceptions;
using StudyForge.Domain.Documents;

namespace StudyForge.Application.Documents;

/// <summary>
/// Decides the format of an upload from its extension <em>and</em> its content, so a renamed file
/// (an executable called <c>notes.pdf</c>, a ZIP called <c>essay.docx</c>) is refused at upload time
/// instead of failing later. DOCX packages are also checked against ZIP bombs.
/// </summary>
public static class DocumentFormatDetector
{
    /// <summary>Extensions accepted in the file picker, with their format.</summary>
    public static readonly IReadOnlyDictionary<string, DocumentFileType> Extensions = new Dictionary<string, DocumentFileType>
    {
        ["pdf"] = DocumentFileType.Pdf,
        ["docx"] = DocumentFileType.Docx,
        ["txt"] = DocumentFileType.PlainText,
        ["text"] = DocumentFileType.PlainText,
        ["md"] = DocumentFileType.PlainText,
        ["markdown"] = DocumentFileType.PlainText,
    };

    /// <summary>Largest total unpacked size of a DOCX package (protects against ZIP bombs).</summary>
    public const long MaxDocxUnpackedBytes = 100L * 1024 * 1024;

    /// <summary>Largest number of entries in a DOCX package.</summary>
    public const int MaxDocxEntries = 5000;

    private const string Field = "file";
    private static readonly byte[] PdfSignature = "%PDF-"u8.ToArray();
    private static readonly byte[] ZipSignature = [0x50, 0x4B, 0x03, 0x04];

    /// <summary>Returns the format of the file, checking that the content matches the extension.</summary>
    /// <param name="fileName">Sanitised file name (its extension selects the expected format).</param>
    /// <param name="content">Complete file content.</param>
    /// <exception cref="RequestValidationException">Unsupported extension, or the content is not of that format.</exception>
    public static DocumentFileType Detect(string fileName, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var extension = FileNameSanitizer.ExtensionOf(fileName);
        if (!Extensions.TryGetValue(extension, out var format))
        {
            throw Invalid(extension == "doc"
                ? "Old Word documents (.doc) are not supported. Save the file as .docx and upload it again."
                : "Unsupported file type. Upload a PDF, DOCX or TXT file.");
        }

        var matches = format switch
        {
            DocumentFileType.Pdf => IsPdf(content),
            DocumentFileType.Docx => IsDocx(content),
            _ => PlainTextDecoder.TryDecode(content, out _),
        };

        return matches ? format : throw Invalid(format switch
        {
            DocumentFileType.Pdf => "The file is not a valid PDF document.",
            DocumentFileType.Docx => "The file is not a valid Word (.docx) document.",
            _ => "The file does not contain readable text. Save it as UTF-8 text and try again.",
        });
    }

    /// <summary>A PDF starts with <c>%PDF-</c>; the specification allows a few junk bytes before it.</summary>
    private static bool IsPdf(byte[] content) =>
        content.AsSpan(0, Math.Min(content.Length, 1024)).IndexOf(PdfSignature) >= 0;

    private static bool IsDocx(byte[] content)
    {
        if (!content.AsSpan().StartsWith(ZipSignature))
        {
            return false;
        }

        try
        {
            using var zip = new ZipArchive(new MemoryStream(content, writable: false), ZipArchiveMode.Read);
            if (zip.Entries.Count > MaxDocxEntries)
            {
                return false;
            }

            long unpacked = 0;
            var hasContentTypes = false;
            var hasDocument = false;
            foreach (var entry in zip.Entries)
            {
                unpacked += entry.Length;
                hasContentTypes |= entry.FullName == "[Content_Types].xml";
                hasDocument |= entry.FullName == "word/document.xml";
            }

            return hasContentTypes && hasDocument && unpacked <= MaxDocxUnpackedBytes && IsWordPackage(zip);
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    /// <summary>The package declares a Word main document (not a spreadsheet or presentation renamed to .docx).</summary>
    private static bool IsWordPackage(ZipArchive zip)
    {
        var entry = zip.GetEntry("[Content_Types].xml");
        if (entry is null || entry.Length > 1024 * 1024)
        {
            return false;
        }

        using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
        var contentTypes = reader.ReadToEnd();
        return contentTypes.Contains("wordprocessingml.document.main+xml", StringComparison.Ordinal)
            || contentTypes.Contains("wordprocessingml.template.main+xml", StringComparison.Ordinal);
    }

    private static RequestValidationException Invalid(string message) =>
        new(new Dictionary<string, string[]> { [Field] = [message] });
}

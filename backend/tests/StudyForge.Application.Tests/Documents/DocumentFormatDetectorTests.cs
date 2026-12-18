using StudyForge.Application.Documents;
using StudyForge.Application.Exceptions;
using StudyForge.Domain.Documents;

namespace StudyForge.Application.Tests.Documents;

public sealed class DocumentFormatDetectorTests
{
    private static string ErrorOf(string fileName, byte[] content) =>
        FluentActions.Invoking(() => DocumentFormatDetector.Detect(fileName, content))
            .Should().Throw<RequestValidationException>().Which.Errors["file"].Single();

    [Theory]
    [InlineData("lecture.pdf")]
    [InlineData("LECTURE.PDF")]
    public void Pdf_WithPdfSignature_IsAccepted(string name) =>
        DocumentFormatDetector.Detect(name, TestFiles.Pdf).Should().Be(DocumentFileType.Pdf);

    [Fact]
    public void Pdf_SignatureAfterAFewJunkBytes_IsAccepted() =>
        DocumentFormatDetector.Detect("a.pdf", [.. "\r\n  "u8.ToArray(), .. TestFiles.Pdf]).Should().Be(DocumentFileType.Pdf);

    [Fact]
    public void RenamedFile_WithPdfExtension_IsRejected()
    {
        ErrorOf("notes.pdf", [0x4D, 0x5A, 0x90, 0x00, 0x03]).Should().Be("The file is not a valid PDF document.");
        ErrorOf("notes.pdf", TestFiles.Utf8("just some text pretending to be a pdf")).Should().Be("The file is not a valid PDF document.");
    }

    [Fact]
    public void WordPackage_IsAccepted() =>
        DocumentFormatDetector.Detect("essay.docx", TestFiles.Zip()).Should().Be(DocumentFileType.Docx);

    [Fact]
    public void ZipWithoutWordDocument_OrOtherOfficeFile_IsRejectedAsDocx()
    {
        const string message = "The file is not a valid Word (.docx) document.";
        ErrorOf("essay.docx", TestFiles.Zip(("readme.txt", "hello"))).Should().Be(message);
        ErrorOf("essay.docx", TestFiles.Zip(
            ("[Content_Types].xml", "<Types><Override ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/></Types>"),
            ("word/document.xml", "<x/>"))).Should().Be(message);
        ErrorOf("essay.docx", TestFiles.Pdf).Should().Be(message);
        ErrorOf("essay.docx", [0x50, 0x4B, 0x03, 0x04, 0x00, 0x01]).Should().Be(message);
    }

    [Theory]
    [InlineData("notes.txt")]
    [InlineData("notes.md")]
    [InlineData("notes.markdown")]
    public void Text_InUtf8_IsAccepted(string name) =>
        DocumentFormatDetector.Detect(name, TestFiles.Utf8("Конспект лекції: клітина.")).Should().Be(DocumentFileType.PlainText);

    [Fact]
    public void BinaryData_NamedTxt_IsRejected() =>
        ErrorOf("notes.txt", [0x00, 0x01, 0x02, 0xFF, 0xD8, 0x00]).Should().StartWith("The file does not contain readable text");

    [Theory]
    [InlineData("virus.exe")]
    [InlineData("slides.pptx")]
    [InlineData("noextension")]
    [InlineData("image.png")]
    public void UnsupportedExtensions_AreRejected(string name) =>
        ErrorOf(name, TestFiles.Pdf).Should().Be("Unsupported file type. Upload a PDF, DOCX or TXT file.");

    [Fact]
    public void LegacyDoc_GetsAHelpfulMessage() =>
        ErrorOf("old.doc", [0xD0, 0xCF, 0x11, 0xE0]).Should().Contain("Save the file as .docx");
}

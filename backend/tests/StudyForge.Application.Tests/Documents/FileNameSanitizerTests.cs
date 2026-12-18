using StudyForge.Application.Documents;

namespace StudyForge.Application.Tests.Documents;

public sealed class FileNameSanitizerTests
{
    [Theory]
    [InlineData("../../etc/passwd.txt", "passwd.txt")]
    [InlineData("..\\..\\Windows\\win.ini.txt", "win.ini.txt")]
    [InlineData("C:\\Users\\Ann\\Lecture 1.pdf", "Lecture 1.pdf")]
    [InlineData("/var/tmp/notes.docx", "notes.docx")]
    [InlineData("Лекція 3. Клітина.pdf", "Лекція 3. Клітина.pdf")]
    [InlineData("  spaced    out   name.txt  ", "spaced out name.txt")]
    [InlineData("bad<>:\"|?*chars.pdf", "badchars.pdf")]
    [InlineData("tab\there\nnewline.txt", "tabherenewline.txt")]
    [InlineData("invoice\u202Efdp.exe", "invoicefdp.exe")]
    public void RemovesDirectoriesAndUnsafeCharacters(string input, string expected) =>
        FileNameSanitizer.Sanitize(input).Should().Be(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("...")]
    [InlineData("../")]
    [InlineData("\u0000\u0001")]
    public void FallsBackWhenNothingIsLeft(string? input) =>
        FileNameSanitizer.Sanitize(input, "Pasted text").Should().Be("Pasted text");

    [Fact]
    public void ShortensLongNames_KeepingTheExtension()
    {
        var name = FileNameSanitizer.Sanitize(new string('a', 400) + ".docx");

        name.Should().HaveLength(FileNameSanitizer.MaxLength).And.EndWith("a.docx");
    }

    [Theory]
    [InlineData("Lecture.PDF", "pdf")]
    [InlineData("archive.tar.gz", "gz")]
    [InlineData("README", "")]
    public void ExtensionOf_IsLowerCaseWithoutDot(string name, string extension) =>
        FileNameSanitizer.ExtensionOf(name).Should().Be(extension);
}

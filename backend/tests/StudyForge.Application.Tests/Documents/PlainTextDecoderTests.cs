using System.Text;
using StudyForge.Application.Documents;

namespace StudyForge.Application.Tests.Documents;

public sealed class PlainTextDecoderTests
{
    private const string Ukrainian = "Клітина — основна одиниця життя. Ґрунт, їжак, Євген, інтерес.";

    private static string Decode(byte[] bytes)
    {
        PlainTextDecoder.TryDecode(bytes, out var text).Should().BeTrue();
        return text!;
    }

    [Fact]
    public void Utf8_WithAndWithoutBom()
    {
        Decode(Encoding.UTF8.GetBytes(Ukrainian)).Should().Be(Ukrainian);
        Decode([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(Ukrainian)]).Should().Be(Ukrainian);
    }

    [Fact]
    public void Utf16_WithBom()
    {
        Decode([0xFF, 0xFE, .. Encoding.Unicode.GetBytes(Ukrainian)]).Should().Be(Ukrainian);
        Decode([0xFE, 0xFF, .. Encoding.BigEndianUnicode.GetBytes(Ukrainian)]).Should().Be(Ukrainian);
    }

    [Fact]
    public void Windows1251_UkrainianText()
    {
        var bytes = CodePagesEncodingProvider.Instance.GetEncoding(1251)!.GetBytes(Ukrainian);

        Decode(bytes).Should().Be(Ukrainian);
    }

    [Fact]
    public void Latin1_FallsBackWhenTheBytesAreNotCyrillic() =>
        Decode(Encoding.Latin1.GetBytes("Café crème brûlée")).Should().Be("Café crème brûlée");

    [Fact]
    public void BinaryData_IsRejected()
    {
        PlainTextDecoder.TryDecode([0x48, 0x00, 0x49], out _).Should().BeFalse();
        PlainTextDecoder.TryDecode(Enumerable.Range(0, 64).Select(i => (byte)(i % 32)).Concat(Encoding.ASCII.GetBytes("abc")).ToArray(), out _).Should().BeFalse();
    }
}

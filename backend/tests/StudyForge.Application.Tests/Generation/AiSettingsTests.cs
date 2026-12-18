using StudyForge.Application.Generation;

namespace StudyForge.Application.Tests.Generation;

public sealed class AiSettingsTests
{
    [Fact]
    public void Defaults_AreLocalAndValid()
    {
        var settings = new AiSettings();

        settings.Validate().Should().BeNull();
        settings.Provider.Should().Be(AiProvider.Ollama);
        settings.Ollama.Model.Should().Be("qwen3:8b");
        settings.Ollama.ContextTokens.Should().Be(8192);
        settings.Claude.Enabled.Should().BeFalse();
    }

    [Theory]
    [InlineData("http://example.com:11434")]
    [InlineData("http://192.168.1.10:11434")]
    [InlineData("https://ollama.com")]
    [InlineData("ftp://localhost")]
    [InlineData("localhost:11434")]
    [InlineData("")]
    public void AnAddressOutsideThisComputer_IsRefused(string url) => new AiSettings { Ollama = { BaseUrl = url } }.Validate().Should().Contain("BaseUrl");

    [Theory]
    [InlineData("http://localhost:11434")]
    [InlineData("http://127.0.0.1:9999/")]
    [InlineData("http://[::1]:11434")]
    public void LoopbackAddresses_AreAccepted(string url) => new AiSettings { Ollama = { BaseUrl = url } }.Validate().Should().BeNull();

    [Theory]
    [InlineData("gpt-oss:120b-cloud")]
    [InlineData("glm:cloud")]
    [InlineData("")]
    public void CloudOrEmptyModels_AreRefused(string model)
    {
        new AiSettings { Ollama = { Model = model } }.Validate().Should().Contain("not allowed");
        new AiSettings { Ollama = { Models = [new OllamaModelSettings { Name = model }] } }.Validate().Should().Contain("not allowed");
    }

    [Fact]
    public void AContextTooSmallForAPassage_IsRefused() => new AiSettings { Ollama = { ContextTokens = 3000 } }.Validate().Should().Contain("ContextTokens");

    [Fact]
    public void TheDefaultModel_IsAlwaysApproved() =>
        new OllamaSettings { Models = [new OllamaModelSettings { Name = "qwen3:4b" }] }.ApprovedModels.Select(m => m.Name).Should().Equal("qwen3:8b", "qwen3:4b");
}

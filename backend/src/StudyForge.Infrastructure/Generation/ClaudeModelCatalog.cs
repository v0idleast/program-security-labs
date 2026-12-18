using StudyForge.Application.Generation;
using StudyForge.Domain.Generation;

namespace StudyForge.Infrastructure.Generation;

/// <summary>The optional Claude provider. It is usable only when it is enabled explicitly and the server has a key.</summary>
public sealed class ClaudeModelCatalog(AiSettings settings, string? apiKey) : IAiModelCatalog
{
    public const string NotEnabledMessage = "The Claude provider is not enabled on this server.";
    public const string NoKeyMessage = "The Claude provider has no API key on this server.";

    /// <summary>Plenty for a passage; the real context window is far larger.</summary>
    internal const int PassageLimit = 4000;

    public GenerationProvider Provider => GenerationProvider.Claude;

    public IReadOnlyList<AiModelInfo> Models =>
        [new AiModelInfo(settings.Claude.Model, "Claude", "Paid cloud model", IsDefault: true, IsInstalled: UnavailableReason is null, 2, 4)];

    public int MaxPassageTokens => PassageLimit;

    internal string? UnavailableReason =>
        !settings.Claude.Enabled ? NotEnabledMessage : string.IsNullOrWhiteSpace(apiKey) ? NoKeyMessage : null;

    public Task<AiAvailability> CheckAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new AiAvailability(UnavailableReason is null, UnavailableReason, Models));
}

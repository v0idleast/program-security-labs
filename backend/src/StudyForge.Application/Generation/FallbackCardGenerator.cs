namespace StudyForge.Application.Generation;

/// <summary>
/// Decorator that uses the AI generator and falls back to rules when it fails, reporting why.
/// The only fallback is AI → rules: a paid provider is never used in place of a local one.
/// </summary>
/// <param name="ai">The configured AI generator.</param>
/// <param name="rules">The rule-based generator.</param>
public sealed class FallbackCardGenerator(ICardGenerator ai, ICardGenerator rules) : ICardGenerator
{
    /// <inheritdoc />
    public async Task<CardGenerationResult> GenerateAsync(CardGenerationRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!request.UseAi)
        {
            return await rules.GenerateAsync(request, cancellationToken);
        }

        try
        {
            return await ai.GenerateAsync(request, cancellationToken);
        }
        catch (CardGenerationException e)
        {
            var result = await rules.GenerateAsync(request, cancellationToken);
            return result with { Failure = e, InputTokens = e.Tokens.Input, OutputTokens = e.Tokens.Output };
        }
    }
}

using StudyForge.Domain.Documents;
using StudyForge.Domain.Generation;

namespace StudyForge.Application.Generation;

/// <summary>
/// Template method shared by all language models: build the prompt, check that it fits, send it, read and
/// validate the answer, and try once more when the answer is unusable. Subclasses only talk to their service.
/// </summary>
public abstract class LlmCardGenerator : ICardGenerator
{
    /// <summary>Shown when no usable card came back.</summary>
    public const string UnusableMessage = "The AI model's answer could not be used for part of the text.";

    /// <summary>Shown when a passage is too long.</summary>
    public const string TooLongMessage = "Part of the text is too long for the AI model.";

    /// <summary>Provider recorded on the cards.</summary>
    protected abstract GenerationProvider Provider { get; }

    /// <summary>Context window of the model.</summary>
    protected abstract TokenBudget Budget { get; }

    /// <inheritdoc />
    public async Task<CardGenerationResult> GenerateAsync(CardGenerationRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var model = await PrepareAsync(request, cancellationToken);
        var (count, input, output, discarded) = (request.Count, 0, 0, 0);
        for (var attempt = 0; ; attempt++)
        {
            var prompt = CardPromptBuilder.Build(request, count);
            if (!Budget.Fits(prompt.FullText))
            {
                throw new CardGenerationException(GenerationFailure.PromptTooLong, TooLongMessage) { Tokens = (input, output) };
            }

            try
            {
                var reply = await SendAsync(prompt, model, request with { Seed = request.Seed + attempt }, cancellationToken);
                input += reply.InputTokens;
                output += reply.OutputTokens;
                if (reply.IsTruncated)
                {
                    count = Math.Max(1, count / 2);
                }
                else
                {
                    var parsed = CardAnswerParser.Parse(reply.Text, request with { Count = count });
                    discarded += parsed.Discarded;
                    if (parsed.Cards.Count > 0)
                    {
                        return new CardGenerationResult(parsed.Cards, Provider, model, discarded, input, output);
                    }
                }

                if (attempt > 0)
                {
                    throw new CardGenerationException(GenerationFailure.InvalidResponse, UnusableMessage) { Tokens = (input, output) };
                }
            }
            catch (CardGenerationException e) when (attempt == 0 && e.IsWorthRetrying)
            {
                // One more try.
            }
        }
    }

    /// <summary>Checks that the service is ready and returns the model to use.</summary>
    protected abstract Task<string> PrepareAsync(CardGenerationRequest request, CancellationToken cancellationToken);

    /// <summary>Sends the prompt and returns the raw answer.</summary>
    /// <exception cref="CardGenerationException">The service cannot deliver.</exception>
    protected abstract Task<LlmReply> SendAsync(CardPrompt prompt, string model, CardGenerationRequest request, CancellationToken cancellationToken);
}

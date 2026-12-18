namespace StudyForge.Application.Generation;

/// <summary>Strategy that turns a passage of lecture text into cards.</summary>
public interface ICardGenerator
{
    /// <summary>Generates cards.</summary>
    /// <exception cref="CardGenerationException">The generator cannot deliver.</exception>
    /// <exception cref="OperationCanceledException">Cancelled by the student or by a shutdown.</exception>
    Task<CardGenerationResult> GenerateAsync(CardGenerationRequest request, CancellationToken cancellationToken);
}

namespace StudyForge.Application.ImportExport;

/// <summary>What an import did, or would do.</summary>
/// <param name="DryRun">Whether the file was only checked.</param>
/// <param name="DeckId">Deck with the cards; <c>null</c> when a new one was not created yet.</param>
/// <param name="DeckTitle">Its title.</param>
/// <param name="Cards">Cards imported, or ready to be.</param>
/// <param name="Drafts">How many of them are drafts.</param>
/// <param name="Duplicates">Records skipped because the deck or the file already has the same card.</param>
/// <param name="Invalid">Records skipped because they are wrong.</param>
/// <param name="Problems">The first wrong records.</param>
/// <param name="Preview">The first cards.</param>
public sealed record ImportResultDto(
    bool DryRun,
    Guid? DeckId,
    string DeckTitle,
    int Cards,
    int Drafts,
    int Duplicates,
    int Invalid,
    IReadOnlyList<ImportProblemDto> Problems,
    IReadOnlyList<ImportPreviewDto> Preview);

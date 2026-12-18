using StudyForge.Domain.Cards;
using StudyForge.Domain.Generation;

namespace StudyForge.Domain.Tests.Generation;

public sealed class CardFingerprintTests
{
    private static readonly Guid Deck = Guid.NewGuid();

    private static Card Basic(string question, string answer) => BasicCard.Create(Deck, CardOrigin.Ai, question, answer, null, DateTimeOffset.UnixEpoch);

    private static Card Cloze(string text) => ClozeCard.Create(Deck, CardOrigin.Ai, text, null, DateTimeOffset.UnixEpoch);

    private static Card Choice(string question, params string[] options) => MultipleChoiceCard.Create(Deck, CardOrigin.Ai, question, options, 0, null, DateTimeOffset.UnixEpoch);

    public static TheoryData<Card, Card> Duplicates => new()
    {
        { Basic("What is osmosis?", "Diffusion of water"), Basic("  what is OSMOSIS ", "Something else") },
        { Basic("Where does photosynthesis occur in plants?", "In the chloroplasts"), Basic("Where does photosynthesis take place in plants?", "In chloroplasts.") },
        { Basic("Where do the light-dependent reactions occur?", "In the thylakoid membranes"), Cloze("The light-dependent reactions occur in the {{c1::thylakoid}} membranes.") },
        { Choice("Where do the light-dependent reactions occur in photosynthesis?", "In the thylakoid membranes", "In the nucleus"), Basic("Where do the light-dependent reactions occur?", "In the thylakoid membranes") },
        { Cloze("{{c1::Генетика}} — це наука про закономірності спадковості та мінливості організмів."), Basic("Що таке генетика?", "Наука про закономірності спадковості та мінливості організмів.") },
        { Basic("Що гарантує цілісність інформації?", "Інформацію не змінено без дозволу"), Basic("Що забезпечує цілісність інформації?", "Цілісність забезпечує, що інформацію не змінено без дозволу.") },
    };

    public static TheoryData<Card, Card> Different => new()
    {
        { Basic("What is osmosis?", "Diffusion of water"), Basic("What is diffusion?", "Movement of particles") },
        { Basic("How many ATP does stage 1 make?", "2 ATP"), Basic("How many ATP does stage 2 make?", "4 ATP") },
        { Basic("Що таке ендоцитоз?", "Поглинання частинок"), Basic("Що таке екзоцитоз?", "Виведення частинок") },
        { Basic("Куди звернені гідрофільні голівки?", "Назовні"), Basic("Куди звернені гідрофобні хвости?", "Всередину") },
        { Basic("What is the worst-case time complexity of quicksort?", "O(n^2)"), Basic("What is the worst-case time complexity of merge sort?", "O(n log n)") },
    };

    [Theory]
    [MemberData(nameof(Duplicates))]
    public void SameFact_IsADuplicate_WhateverTheKind(Card a, Card b)
    {
        CardFingerprint.Of(a).IsDuplicateOf(CardFingerprint.Of(b)).Should().BeTrue();
        CardFingerprint.Of(b).IsDuplicateOf(CardFingerprint.Of(a)).Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(Different))]
    public void SimilarWordingOfDifferentFacts_IsKept(Card a, Card b) =>
        CardFingerprint.Of(a).IsDuplicateOf(CardFingerprint.Of(b)).Should().BeFalse();
}

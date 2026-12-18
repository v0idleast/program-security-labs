using StudyForge.Domain.Cards;

namespace StudyForge.Infrastructure.Demo;

/// <summary>The texts of the demonstration data. All people are invented.</summary>
internal static class DemoContent
{
    public const string StudentEmail = "student@demo.test";
    public const string FriendEmail = "friend@demo.test";
    public const string AdminEmail = "admin@demo.test";

    /// <summary>Password of all demonstration accounts. They exist only in the database made for demonstrations.</summary>
    public const string Password = "demo-pass-42";

    /// <summary>Makes a card for a deck.</summary>
    public delegate Card Make(Guid deckId, DateTimeOffset now);

    public static readonly Make[] Biology =
    [
        Basic("What is the basic unit of life?", "The cell", "Every organism consists of one or more cells."),
        Basic("Which organelle makes most of the ATP of a cell?", "Mitochondrion"),
        Basic("What is osmosis?", "Diffusion of water through a membrane", "Water moves towards the higher concentration of dissolved substances."),
        Basic("Where in a plant cell does photosynthesis take place?", "Chloroplast"),
        Basic("How many chromosomes does a human body cell have?", "46"),
        Cloze("The {{c1::nucleus}} of a cell contains its {{c2::DNA}}."),
        Cloze("{{c1::Ribosomes}} build proteins from amino acids."),
        Cloze("Plant cells have a cell wall made of {{c1::cellulose}}."),
        Choice("Which structure controls what enters and leaves a cell?", ["Cell membrane", "Cytoplasm", "Nucleolus", "Cell wall"], 0),
        Choice("Which process produces two identical daughter cells?", ["Meiosis", "Mitosis", "Fertilisation"], 1),
        Choice("Which molecule carries genetic information from DNA to the ribosomes?", ["tRNA", "mRNA", "ATP", "Glucose"], 1),
        Basic("What do enzymes do?", "They speed up chemical reactions"),
    ];

    public static readonly Make[] OperatingSystems =
    [
        Basic("Що таке процес?", "Програма під час виконання", "Процес має власний адресний простір."),
        Basic("Як називається найменша одиниця виконання всередині процесу?", "Потік"),
        Cloze("Взаємне блокування процесів називають {{c1::дедлоком}}."),
        Cloze("{{c1::Планувальник}} вирішує, який процес отримає процесор."),
        Choice("Який алгоритм планування надає кожному процесу однаковий квант часу?", ["FIFO", "Round Robin", "SJF"], 1),
        Basic("Що таке віртуальна пам’ять?", "Розширення оперативної пам’яті за рахунок диска"),
        Basic("Скільки процесів може одночасно перебувати в критичній секції?", "1"),
        Choice("Що з переліченого є примітивом синхронізації?", ["Семафор", "Сторінка", "Файл"], 0),
    ];

    public static readonly Make[] Networks =
    [
        Basic("Which protocol translates domain names into IP addresses?", "DNS"),
        Basic("How many bits does an IPv4 address have?", "32"),
        Cloze("{{c1::TCP}} guarantees delivery, {{c2::UDP}} does not."),
        Choice("On which layer of the OSI model does a router work?", ["Physical", "Data link", "Network", "Transport"], 2),
        Basic("What does HTTPS add to HTTP?", "Encryption"),
        Choice("Which port does HTTPS use by default?", ["80", "22", "443"], 2),
    ];

    private static Make Basic(string question, string answer, string? explanation = null) =>
        (deckId, now) => BasicCard.Create(deckId, CardOrigin.Manual, question, answer, explanation, now);

    private static Make Cloze(string text) => (deckId, now) => ClozeCard.Create(deckId, CardOrigin.Manual, text, null, now);

    private static Make Choice(string question, string[] options, int correct) =>
        (deckId, now) => MultipleChoiceCard.Create(deckId, CardOrigin.Manual, question, options, correct, null, now);
}

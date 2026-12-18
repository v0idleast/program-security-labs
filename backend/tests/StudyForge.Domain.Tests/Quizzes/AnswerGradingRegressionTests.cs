using StudyForge.Domain.Quizzes;

namespace StudyForge.Domain.Tests.Quizzes;

/// <summary>
/// What students really type, graded the way a quiz does it. The first group was accepted before M10, although it says the opposite of
/// the right answer or names something else.
/// </summary>
public sealed class AnswerGradingRegressionTests
{
    [Theory]
    // Opposites made with a prefix
    [InlineData("The reaction is impossible", "The reaction is possible")]
    [InlineData("It is impossible", "It is possible")]
    [InlineData("exothermic reaction", "endothermic reaction")]
    [InlineData("the rate decreases with temperature", "the rate increases with temperature")]
    [InlineData("disables the process", "enables the process")]
    [InlineData("extracellular transport", "intracellular transport")]
    [InlineData("outgoing current flow", "ingoing current flow")]
    [InlineData("adsorption", "absorption")]
    [InlineData("intermolecular", "intramolecular")]
    [InlineData("denitrification converts ammonia", "nitrification converts ammonia")]
    [InlineData("hyperthyroidism", "hypothyroidism")]
    [InlineData("macroorganism", "microorganism")]
    [InlineData("asymmetric encryption", "symmetric encryption")]
    [InlineData("the efferent neurons", "the afferent neurons")]
    [InlineData("ендотермічна реакція", "екзотермічна реакція")]
    [InlineData("асиметричне шифрування", "симетричне шифрування")]
    [InlineData("незалежна змінна", "залежна змінна")]
    [InlineData("макроорганізм", "мікроорганізм")]
    // Other words with nearly the same letters
    [InlineData("Vitamin B", "Vitamin A")]
    [InlineData("World War I", "World War II")]
    [InlineData("The minimum value of the function", "The maximum value of the function")]
    [InlineData("Cells divide by meiosis in the body", "Cells divide by mitosis in the body")]
    [InlineData("The north pole of the magnet", "The south pole of the magnet")]
    [InlineData("lactose", "lactase")]
    [InlineData("nitrite", "nitrate")]
    [InlineData("propene", "propane")]
    [InlineData("osteoclast", "osteoblast")]
    [InlineData("employee", "employer")]
    [InlineData("neuron", "neutron")]
    [InlineData("лактоза", "лактаза")]
    // Negation
    [InlineData("The membrane can't be crossed by ions", "The membrane can be crossed by ions")]
    [InlineData("The reaction isn't reversible at all", "The reaction is reversible at all")]
    [InlineData("Enzymes are never consumed in the reaction", "Enzymes are consumed in the reaction")]
    [InlineData("Процес неможливо зупинити після старту", "Процес можливо зупинити після старту")]
    // Signs, order and left-out words
    [InlineData("The temperature falls to 5 degrees below", "The temperature falls to -5 degrees below")]
    [InlineData("The efficiency is < 90 percent in practice", "The efficiency is > 90 percent in practice")]
    [InlineData("heat flows from cold to hot", "heat flows from hot to cold")]
    [InlineData("All living organisms are made of cells", "Almost all living organisms are made of cells")]
    public void Rejects_AnswersThatMeanSomethingElse(string given, string expected)
    {
        IsCorrect(given, expected).Should().BeFalse();
        IsCorrect(expected, given).Should().BeFalse("the same two answers are just as different the other way round");
    }

    [Theory]
    [InlineData("hypotension", "hypertension")]
    [InlineData("meiosis", "mitosis")]
    [InlineData("hydrophobic", "hydrophilic")]
    [InlineData("prokaryotic", "eukaryotic")]
    [InlineData("irreversible", "reversible")]
    [InlineData("гіпотонія", "гіпертонія")]
    [InlineData("RNA", "DNA")]
    [InlineData("ADP", "ATP")]
    [InlineData("8", "seven")]
    public void StillRejects(string given, string expected) => IsCorrect(given, expected).Should().BeFalse();

    [Theory]
    // Small spelling mistakes
    [InlineData("mitochondrian", "mitochondrion")]
    [InlineData("exotermic reaction", "exothermic reaction")]
    [InlineData("asymetric encryption", "asymmetric encryption")]
    [InlineData("imposible to predict", "impossible to predict")]
    [InlineData("photosyntesis", "photosynthesis")]
    [InlineData("insulyn", "insulin")]
    [InlineData("The rate increses with temperature", "The rate increases with temperature")]
    [InlineData("фотосинтиз", "фотосинтез")]
    [InlineData("асиметрічне шифрування", "асиметричне шифрування")]
    // Formatting, articles, joined words
    [InlineData("the cell membrane", "Cell membrane.")]
    [InlineData("Enzymes speed up reactions in the cell", "Enzymes speed up the reactions in the cell")]
    [InlineData("photo synthesis", "photosynthesis")]
    [InlineData("wellknown", "well-known")]
    // The same thing written in another fixed way
    [InlineData("The process cannot be reversed", "The process can't be reversed")]
    [InlineData("Enzymes do not change in the reaction", "Enzymes don't change in the reaction")]
    [InlineData("D.N.A.", "DNA")]
    [InlineData("seven", "7")]
    [InlineData("7", "seven")]
    [InlineData("сім", "7")]
    [InlineData("The efficiency reaches 90% in practice", "The efficiency reaches 90 percent in practice")]
    public void Accepts_TheSameAnswer(string given, string expected) => IsCorrect(given, expected).Should().BeTrue();

    /// <summary>Documented limits: fixed rules compare letters and know no synonyms. The app tells students so; these are no bugs.</summary>
    [Theory]
    [InlineData("automobile", "car")]
    [InlineData("membrane of the cell", "cell membrane")]
    [InlineData("deoxyribonucleic acid", "DNA")]
    [InlineData("It makes the energy a cell needs", "It produces energy for the cell")]
    public void DoesNotUnderstand_SynonymsAndOtherWording(string given, string expected) => IsCorrect(given, expected).Should().BeFalse();

    private static bool IsCorrect(string given, string expected) => AnswerText.CheckerFor(expected).IsCorrect(given, expected);
}

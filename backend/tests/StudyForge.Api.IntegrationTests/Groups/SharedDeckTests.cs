using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Documents;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Cards;
using StudyForge.Application.Decks;
using StudyForge.Application.Documents;
using StudyForge.Application.Generation;
using StudyForge.Application.Groups;
using StudyForge.Application.Quizzes;
using StudyForge.Application.Reviews;
using StudyForge.Application.Statistics;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Generation;
using StudyForge.Infrastructure.Persistence;

namespace StudyForge.Api.IntegrationTests.Groups;

/// <summary>What members can and cannot do with a deck of another student, and that learning never mixes.</summary>
public sealed class SharedDeckTests(StudyForgeApiFactory factory) : IClassFixture<StudyForgeApiFactory>
{
    private const string SecretText = "SECRETLECTURE";

    private sealed record Shared(StudentClient Owner, StudentClient Member, GroupDto Group, DeckDto Deck, CardDto Card);

    /// <summary>A group of two; the owner shares a deck with one card.</summary>
    private async Task<Shared> SharedAsync(params CardContent[] more)
    {
        var owner = await StudentClient.RegisterAsync(factory, "Olena");
        var member = await StudentClient.RegisterAsync(factory, "Taras");
        var deck = await owner.CreateDeckAsync("Cells", "BIO", "exam");
        var card = await owner.CreateCardAsync(deck.Id, new BasicCardContent("What is a cell?", "The unit of life"), "Because");
        foreach (var content in more)
        {
            await owner.CreateCardAsync(deck.Id, content);
        }

        var group = await owner.CreateGroupAsync("Biology", member);
        (await owner.ShareAsync(group.Id, deck.Id).StatusAsync()).Should().Be(HttpStatusCode.OK);
        return new Shared(owner, member, group, deck, card);
    }

    private static Task<HttpResponseMessage> Review(StudentClient student, Guid cardId, int grade = 4) =>
        student.PostAsync("/api/reviews", new SubmitReviewRequest(cardId, grade, 1000));

    private static async Task<List<CardDto>> CardsAsync(StudentClient student, Guid deckId) =>
        (await student.GetAsync<List<CardDto>>($"/api/decks/{deckId}/cards"))!;

    private static Task<HttpResponseMessage> View(Shared s) => s.Member.Http.GetAsync($"/api/groups/{s.Group.Id}/decks/{s.Deck.Id}");

    /// <summary>Uploads a lecture and adds an accepted AI card, a draft and a rejected card made from it.</summary>
    private async Task<(DocumentDto Document, Guid ChunkId)> AddGeneratedCardsAsync(Shared s)
    {
        var document = await s.Owner.UploadOkAsync(s.Deck.Id, "private-notes.txt", Encoding.UTF8.GetBytes($"# Cells\n\n{SecretText} is in my notes."));
        (await s.Owner.WaitUntilProcessedAsync(document.Id)).Status.Should().Be(DocumentStatus.Chunked);
        var chunkId = (await s.Owner.ChunksAsync(document.Id))[0].Id;
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StudyForgeDbContext>();
        foreach (var question in new[] { "AI-ACCEPTED", "AI-DRAFT", "AI-REJECTED" })
        {
            var card = BasicCard.Create(s.Deck.Id, CardOrigin.Ai, question, "answer", null, DateTimeOffset.UtcNow);
            card.SetSource(GenerationProvider.Ollama, "qwen3:8b", chunkId);
            if (question == "AI-ACCEPTED")
            {
                card.Accept(DateTimeOffset.UtcNow);
            }
            else if (question == "AI-REJECTED")
            {
                card.Reject(DateTimeOffset.UtcNow);
            }

            db.Cards.Add(card);
        }

        await db.SaveChangesAsync();
        return (document, chunkId);
    }

    [Fact]
    public async Task Member_SeesAcceptedCardsOnly_AndNothingPrivate()
    {
        var s = await SharedAsync();
        var (document, chunkId) = await AddGeneratedCardsAsync(s);
        await Review(s.Owner, s.Card.Id);

        var response = await View(s);
        var json = await response.Content.ReadAsStringAsync();
        var view = (await response.ReadAsync<SharedDeckDetailsDto>())!;

        view.GroupName.Should().Be("Biology");
        view.Deck.Should().BeEquivalentTo(new { Title = "Cells", OwnerName = "Olena", IsMine = false, IsHidden = false, CardCount = 2, MyCopyId = (Guid?)null });
        view.Cards.Select(c => (c.Front, c.Origin, c.Model)).Should().Equal(
            ("What is a cell?", CardOrigin.Manual, null), ("AI-ACCEPTED", CardOrigin.Ai, "qwen3:8b"));
        json.Should().NotContainAny(
            "AI-DRAFT", "AI-REJECTED", SecretText, "private-notes", document.Id.ToString(), chunkId.ToString(), "@",
            "\"status\"", "\"chunkId\"", "Learning", "\"easeFactor\"", "\"dueAt\"");
        (await s.Member.Http.GetStringAsync($"/api/groups/{s.Group.Id}")).Should().NotContainAny("private-notes", SecretText, "@");
    }

    [Fact]
    public async Task Sharing_OpensNoOtherDoorToTheDeck()
    {
        var s = await SharedAsync(new BasicCardContent("Second?", "Yes"));
        var (document, _) = await AddGeneratedCardsAsync(s);
        var aiCard = (await CardsAsync(s.Owner, s.Deck.Id)).Single(c => c.Front == "AI-ACCEPTED").Id;
        var draft = (await CardsAsync(s.Owner, s.Deck.Id)).Single(c => c.Front == "AI-DRAFT").Id;
        var quiz = (await (await s.Owner.PostAsync($"/api/decks/{s.Deck.Id}/quizzes", new CreateQuizRequest(1))).ReadAsync<QuizDto>())!;
        var started = await s.Owner.PostAsync($"/api/documents/{document.Id}/generate", new GenerateCardsRequest(1, [CardKind.Cloze], RequestedGenerator.RuleBased));
        var job = (await started.ReadAsync<GenerationJobDto>())!;
        var (http, member) = (s.Member.Http, s.Member);
        var (deck, card, doc) = ($"/api/decks/{s.Deck.Id}", $"/api/cards/{s.Card.Id}", $"/api/documents/{document.Id}");

        var attempts = new (string What, Func<Task<HttpResponseMessage>> Send)[]
        {
            ("read deck", () => http.GetAsync(deck)),
            ("edit deck", () => member.PutAsync(deck, new SaveDeckRequest("Hacked", null, null))),
            ("delete deck", () => http.DeleteAsync(deck)),
            ("archive", () => member.PostAsync($"{deck}/archive")),
            ("unarchive", () => member.PostAsync($"{deck}/unarchive")),
            ("list cards", () => http.GetAsync($"{deck}/cards")),
            ("list drafts", () => http.GetAsync($"{deck}/cards?status=Draft")),
            ("add card", () => member.PostAsync("/api/cards", new CreateCardRequest(s.Deck.Id, new BasicCardContent("Q", "A"), null))),
            ("bulk accept", () => member.PostAsync("/api/cards/bulk-accept", new BulkAcceptRequest(s.Deck.Id, null))),
            ("read card", () => http.GetAsync(card)),
            ("edit card", () => member.PutAsync(card, new UpdateCardRequest(new BasicCardContent("Hacked", "A"), null))),
            ("delete card", () => http.DeleteAsync(card)),
            ("accept", () => member.PostAsync($"/api/cards/{draft}/accept")),
            ("reject", () => member.PostAsync($"/api/cards/{draft}/reject")),
            ("suspend", () => member.PostAsync($"{card}/suspend")),
            ("unsuspend", () => member.PostAsync($"{card}/unsuspend")),
            ("card source", () => http.GetAsync($"/api/cards/{aiCard}/source")),
            ("list documents", () => http.GetAsync($"{deck}/documents")),
            ("upload", () => member.UploadAsync(s.Deck.Id, "x.txt", Encoding.UTF8.GetBytes("Some text that is long enough."))),
            ("paste", () => member.PostAsync($"{deck}/documents/text", new PasteTextRequest("T", "Some text that is long enough."))),
            ("read document", () => http.GetAsync(doc)),
            ("read text", () => http.GetAsync($"{doc}/chunks")),
            ("retry document", () => member.PostAsync($"{doc}/retry")),
            ("delete document", () => http.DeleteAsync(doc)),
            ("generate", () => member.PostAsync($"{doc}/generate", new GenerateCardsRequest(1, [CardKind.Basic], RequestedGenerator.RuleBased))),
            ("list jobs", () => http.GetAsync($"{deck}/generation-jobs")),
            ("read job", () => http.GetAsync($"/api/generation-jobs/{job.Id}")),
            ("cancel job", () => member.PostAsync($"/api/generation-jobs/{job.Id}/cancel")),
            ("queue", () => http.GetAsync($"/api/reviews/due?deckId={s.Deck.Id}")),
            ("review", () => Review(member, s.Card.Id)),
            ("start quiz", () => member.PostAsync($"{deck}/quizzes", new CreateQuizRequest(1))),
            ("quiz history", () => http.GetAsync($"{deck}/quizzes")),
            ("read quiz", () => http.GetAsync($"/api/quizzes/{quiz.Summary.Id}")),
            ("answer quiz", () => member.PutAsync($"/api/quizzes/{quiz.Summary.Id}/answers/{quiz.Questions[0].Id}", new SaveAnswerRequest(["x"]))),
            ("submit quiz", () => member.PostAsync($"/api/quizzes/{quiz.Summary.Id}/submit", new SubmitQuizRequest([]))),
            ("abandon quiz", () => member.PostAsync($"/api/quizzes/{quiz.Summary.Id}/abandon")),
            ("statistics", () => http.GetAsync($"/api/stats/overview?deckId={s.Deck.Id}")),
            ("heatmap", () => http.GetAsync($"/api/stats/heatmap?deckId={s.Deck.Id}")),
            ("weak topics", () => http.GetAsync($"/api/stats/weak-topics?deckId={s.Deck.Id}")),
        };

        foreach (var (what, send) in attempts)
        {
            (await send()).StatusCode.Should().Be(HttpStatusCode.NotFound, what);
        }

        (await s.Member.GetAsync<List<DeckDto>>("/api/decks")).Should().BeEmpty("a shared deck is not the member's deck");
        (await s.Member.GetAsync<ReviewQueueDto>("/api/reviews/due"))!.Cards.Should().BeEmpty();
        (await s.Owner.GetAsync<CardDto>(card))!.Should().BeEquivalentTo(new { Status = CardStatus.New, Front = "What is a cell?" });
        (await s.Owner.GetAsync<CardDto>($"/api/cards/{draft}"))!.Status.Should().Be(CardStatus.Draft);
    }

    [Fact]
    public async Task OnlyOwnDecksCanBeShared()
    {
        var s = await SharedAsync();
        var outsider = await StudentClient.RegisterAsync(factory);
        var foreign = await outsider.CreateDeckAsync("Someone's private deck");
        var membersDeck = await s.Member.CreateDeckAsync("Member's private deck");

        (await s.Member.ShareAsync(s.Group.Id, foreign.Id).StatusAsync()).Should().Be(HttpStatusCode.NotFound);
        (await s.Owner.ShareAsync(s.Group.Id, membersDeck.Id).StatusAsync()).Should().Be(HttpStatusCode.NotFound, "the group owner does not own members' decks");
        (await outsider.ShareAsync(s.Group.Id, foreign.Id).StatusAsync()).Should().Be(HttpStatusCode.NotFound);
        (await s.Member.ShareAsync(s.Group.Id, Guid.NewGuid()).StatusAsync()).Should().Be(HttpStatusCode.NotFound);
        (await s.Owner.ShareAsync(s.Group.Id, s.Deck.Id).StatusAsync()).Should().Be(HttpStatusCode.Conflict, "already shared");
        (await s.Owner.GroupAsync(s.Group.Id)).Decks.Should().ContainSingle();

        (await s.Member.ShareAsync(s.Group.Id, membersDeck.Id).StatusAsync()).Should().Be(HttpStatusCode.OK, "members may share their own decks");
    }

    [Fact]
    public async Task PrivateDecksOfAGroupMember_CannotBeReadOrCopied()
    {
        var s = await SharedAsync();
        var hidden = await s.Owner.CreateDeckAsync("Not shared");
        await s.Owner.CreateCardAsync(hidden.Id, new BasicCardContent("Q", "A"));

        (await s.Member.Http.GetAsync($"/api/groups/{s.Group.Id}/decks/{hidden.Id}").StatusAsync()).Should().Be(HttpStatusCode.NotFound);
        (await s.Member.CopyAsync(hidden.Id).StatusAsync()).Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeckSharedInOneGroup_IsNotVisibleThroughAnother()
    {
        var s = await SharedAsync();
        var mine = await s.Member.CreateGroupAsync("Member's own group");

        (await s.Member.Http.GetAsync($"/api/groups/{mine.Id}/decks/{s.Deck.Id}").StatusAsync()).Should().Be(HttpStatusCode.NotFound);
        (await s.Member.Http.DeleteAsync($"/api/groups/{mine.Id}/decks/{s.Deck.Id}").StatusAsync()).Should().Be(HttpStatusCode.NotFound);
        (await View(s)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Copy_IsACompleteIndependentDeck()
    {
        var s = await SharedAsync(
            new ClozeCardContent("{{c1::Kyiv}} is the capital."), new MultipleChoiceCardContent("Largest planet?", ["Mars", "Jupiter"], 1));
        await AddGeneratedCardsAsync(s);
        await Review(s.Owner, s.Card.Id);
        var last = (await CardsAsync(s.Owner, s.Deck.Id)).Single(c => c.Kind == CardKind.MultipleChoice);
        await s.Owner.PostAsync($"/api/cards/{last.Id}/suspend");

        var copy = await s.Member.CopyOkAsync(s.Deck.Id);

        copy.Should().BeEquivalentTo(new { Title = "Cells", Subject = "BIO", IsCopy = true, IsArchived = false, SharedGroupCount = 0, CardCount = 4 });
        copy.Tags.Should().Equal("exam");
        copy.CardCounts[CardStatus.New].Should().Be(4, "learning states of the owner are not copied");
        var cards = await CardsAsync(s.Member, copy.Id);
        cards.Select(c => c.Front).Should().Equal("AI-ACCEPTED", "Largest planet?", "[...] is the capital.", "What is a cell?");
        cards.Should().OnlyContain(c => c.ChunkId == null);
        cards[0].Should().BeEquivalentTo(new { Origin = CardOrigin.Ai, Provider = GenerationProvider.Ollama, Model = "qwen3:8b" });
        cards[1].Content.Should().BeEquivalentTo(new MultipleChoiceCardContent("Largest planet?", ["Mars", "Jupiter"], 1));
        cards[3].Explanation.Should().Be("Because");

        (await s.Member.Http.GetAsync($"/api/cards/{cards[0].Id}/source").StatusAsync()).Should().Be(HttpStatusCode.NotFound, "the lecture is not copied");
        (await s.Member.GetAsync<List<DocumentDto>>($"/api/decks/{copy.Id}/documents")).Should().BeEmpty();
        (await s.Member.GetAsync<ReviewQueueDto>($"/api/reviews/due?deckId={copy.Id}"))!.Cards.Select(c => c.Front)
            .Should().Equal(cards.Select(c => c.Front).Reverse(), "cards are studied in the order of the original");
        (await s.Member.GroupAsync(s.Group.Id)).Decks.Single().MyCopyId.Should().Be(copy.Id);
        (await s.Owner.GroupAsync(s.Group.Id)).Decks.Single().MyCopyId.Should().BeNull("who copied a deck is not shown to others");
    }

    [Fact]
    public async Task LearningStaysSeparate_InBothDirections()
    {
        var s = await SharedAsync(new BasicCardContent("Second?", "Yes"));
        var third = await StudentClient.RegisterAsync(factory);
        await third.JoinAsync(s.Group.JoinCode!);
        var copy = await s.Member.CopyOkAsync(s.Deck.Id);
        var thirdCopy = await third.CopyOkAsync(s.Deck.Id);
        var memberCards = await CardsAsync(s.Member, copy.Id);

        // The member learns both cards, badly, and takes a quiz; the owner learns one, well.
        foreach (var card in memberCards)
        {
            (await Review(s.Member, card.Id, 1).StatusAsync()).Should().Be(HttpStatusCode.OK);
        }

        var quiz = (await (await s.Member.PostAsync($"/api/decks/{copy.Id}/quizzes", new CreateQuizRequest(2))).ReadAsync<QuizDto>())!;
        await s.Member.PostAsync($"/api/quizzes/{quiz.Summary.Id}/submit", new SubmitQuizRequest([]));
        await s.Member.PostAsync($"/api/cards/{memberCards[0].Id}/suspend");
        (await Review(s.Owner, s.Card.Id, 5).StatusAsync()).Should().Be(HttpStatusCode.OK);

        var owner = (await s.Owner.GetAsync<StatsOverviewDto>("/api/stats/overview"))!;
        var member = (await s.Member.GetAsync<StatsOverviewDto>("/api/stats/overview"))!;
        var untouched = (await third.GetAsync<StatsOverviewDto>("/api/stats/overview"))!;
        (owner.Reviews.Total, owner.Reviews.AccuracyPercent, owner.Quizzes.Completed, owner.Cards.New, owner.Cards.Suspended).Should().Be((1, 100, 0, 1, 0));
        (member.Reviews.Total, member.Reviews.AccuracyPercent, member.Quizzes.Completed, member.Cards.New, member.Cards.Suspended).Should().Be((2, 0, 1, 0, 1));
        (untouched.Reviews.Total, untouched.HasHistory, untouched.Cards.New).Should().Be((0, false, 2));
        member.Decks.Should().ContainSingle().Which.Id.Should().Be(copy.Id);
        (await third.GetAsync<ReviewQueueDto>($"/api/reviews/due?deckId={thirdCopy.Id}"))!.NewCount.Should().Be(2);
        (await s.Owner.GetAsync<ReviewQueueDto>("/api/reviews/due"))!.NewCount.Should().Be(1);
        (await s.Owner.GetAsync<List<QuizSummaryDto>>($"/api/decks/{s.Deck.Id}/quizzes")).Should().BeEmpty();
    }

    [Fact]
    public async Task DailyNewCardLimit_CountsCopiedCardsOfTheStudentOnly()
    {
        using var limited = factory.WithWebHostBuilder(b => b.UseSetting("Review:NewCardsPerDay", "2"));
        var owner = await StudentClient.RegisterAsync(limited);
        var member = await StudentClient.RegisterAsync(limited);
        var deck = await owner.CreateDeckAsync();
        for (var i = 0; i < 4; i++)
        {
            await owner.CreateCardAsync(deck.Id, new BasicCardContent($"Q{i}", "A"));
        }

        var group = await owner.CreateGroupAsync("Limit", member);
        await owner.ShareAsync(group.Id, deck.Id);
        var copy = await member.CopyOkAsync(deck.Id);
        var cards = await CardsAsync(member, copy.Id);
        await Review(member, cards[0].Id);
        await Review(member, cards[1].Id);

        (await Review(member, cards[2].Id).StatusAsync()).Should().Be(HttpStatusCode.Conflict);
        (await owner.GetAsync<ReviewQueueDto>("/api/reviews/due"))!.NewCardsLeftToday.Should().Be(2);

        await member.Http.DeleteAsync($"/api/decks/{copy.Id}");
        await member.CopyOkAsync(deck.Id);
        (await member.GetAsync<ReviewQueueDto>("/api/reviews/due"))!.Should().BeEquivalentTo(
            new { NewCardsLeftToday = 0, NewCount = 0 }, "copying again does not refund the limit");
    }

    [Fact]
    public async Task EditingTheOriginal_ChangesTheViewButNeverACopy_AndViceVersa()
    {
        var s = await SharedAsync();
        var copy = await s.Member.CopyOkAsync(s.Deck.Id);
        var copied = (await CardsAsync(s.Member, copy.Id)).Single();

        await s.Owner.PutAsync($"/api/cards/{s.Card.Id}", new UpdateCardRequest(new BasicCardContent("Edited?", "Edited"), null));
        await s.Owner.CreateCardAsync(s.Deck.Id, new BasicCardContent("Added?", "Yes"));
        await s.Owner.PutAsync($"/api/decks/{s.Deck.Id}", new SaveDeckRequest("Renamed", null, null));

        var view = (await (await View(s)).ReadAsync<SharedDeckDetailsDto>())!;
        view.Deck.Title.Should().Be("Renamed");
        view.Cards.Select(c => c.Front).Should().Equal("Edited?", "Added?");
        (await CardsAsync(s.Member, copy.Id)).Should().ContainSingle().Which.Should().BeEquivalentTo(copied);
        (await s.Member.GetAsync<DeckDto>($"/api/decks/{copy.Id}"))!.Title.Should().Be("Cells");

        await s.Member.PutAsync($"/api/cards/{copied.Id}", new UpdateCardRequest(new BasicCardContent("Mine?", "Mine"), null));
        await s.Member.PutAsync($"/api/decks/{copy.Id}", new SaveDeckRequest("My version", null, null));
        (await s.Owner.GetAsync<CardDto>($"/api/cards/{s.Card.Id}"))!.Front.Should().Be("Edited?");
        (await s.Owner.GetAsync<DeckDto>($"/api/decks/{s.Deck.Id}"))!.Title.Should().Be("Renamed");
    }

    [Fact]
    public async Task ArchivingTheOriginal_HidesItFromMembersUntilItIsRestored()
    {
        var s = await SharedAsync();
        var copy = await s.Member.CopyOkAsync(s.Deck.Id);
        var late = await StudentClient.RegisterAsync(factory);
        await late.JoinAsync(s.Group.JoinCode!);

        await s.Owner.PostAsync($"/api/decks/{s.Deck.Id}/archive");

        (await s.Member.GroupAsync(s.Group.Id)).Decks.Should().BeEmpty();
        (await s.Member.GetAsync<List<GroupSummaryDto>>("/api/groups"))!.Single().DeckCount.Should().Be(0);
        (await View(s)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await late.CopyAsync(s.Deck.Id).StatusAsync()).Should().Be(HttpStatusCode.NotFound);
        (await s.Owner.GroupAsync(s.Group.Id)).Decks.Should().ContainSingle().Which.IsHidden.Should().BeTrue();
        (await Review(s.Member, (await CardsAsync(s.Member, copy.Id)).Single().Id).StatusAsync()).Should().Be(HttpStatusCode.OK, "copies keep working");

        await s.Owner.PostAsync($"/api/decks/{s.Deck.Id}/unarchive");
        (await View(s)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await late.CopyAsync(s.Deck.Id).StatusAsync()).Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task ArchivedDecks_CannotBeShared()
    {
        var s = await SharedAsync();
        var deck = await s.Owner.CreateDeckAsync();
        await s.Owner.PostAsync($"/api/decks/{deck.Id}/archive");

        (await s.Owner.ShareAsync(s.Group.Id, deck.Id).StatusAsync()).Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task DeletingTheOriginal_EndsSharing_AndLeavesCopiesWithTheirHistory()
    {
        var s = await SharedAsync();
        var copy = await s.Member.CopyOkAsync(s.Deck.Id);
        var card = (await CardsAsync(s.Member, copy.Id)).Single();
        await Review(s.Member, card.Id);

        (await s.Owner.Http.DeleteAsync($"/api/decks/{s.Deck.Id}").StatusAsync()).Should().Be(HttpStatusCode.NoContent);

        (await s.Member.GroupAsync(s.Group.Id)).Decks.Should().BeEmpty();
        (await View(s)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await s.Member.CopyAsync(s.Deck.Id).StatusAsync()).Should().Be(HttpStatusCode.NotFound);
        (await s.Member.GetAsync<DeckDto>($"/api/decks/{copy.Id}"))!.IsCopy.Should().BeTrue("a copy stays marked as one");
        (await s.Member.GetAsync<CardDto>($"/api/cards/{card.Id}"))!.Status.Should().Be(CardStatus.Learning);
        (await s.Member.GetAsync<StatsOverviewDto>($"/api/stats/overview?deckId={copy.Id}"))!.Reviews.Total.Should().Be(1);
    }

    [Theory]
    [InlineData("leave")]
    [InlineData("removed")]
    [InlineData("unshared")]
    [InlineData("group deleted")]
    public async Task HoweverAccessEnds_CopiesStay_AndNoNewOnesCanBeMade(string how)
    {
        var s = await SharedAsync();
        var copy = await s.Member.CopyOkAsync(s.Deck.Id);
        var group = $"/api/groups/{s.Group.Id}";
        var end = how switch
        {
            "leave" => await s.Member.PostAsync($"{group}/leave"),
            "removed" => await s.Owner.Http.DeleteAsync($"{group}/members/{s.Member.UserId}"),
            "unshared" => await s.Owner.Http.DeleteAsync($"{group}/decks/{s.Deck.Id}"),
            _ => await s.Owner.Http.DeleteAsync(group),
        };
        end.IsSuccessStatusCode.Should().BeTrue();

        (await View(s)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Review(s.Member, (await CardsAsync(s.Member, copy.Id)).Single().Id).StatusAsync()).Should().Be(HttpStatusCode.OK);
        (await s.Member.Http.DeleteAsync($"/api/decks/{copy.Id}").StatusAsync()).Should().Be(HttpStatusCode.NoContent);
        (await s.Member.CopyAsync(s.Deck.Id).StatusAsync()).Should().Be(HttpStatusCode.NotFound);
        (await s.Owner.Http.GetAsync($"/api/decks/{s.Deck.Id}").StatusAsync()).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Access_LastsWhileAnyCommonGroupSharesTheDeck()
    {
        var s = await SharedAsync();
        var second = await s.Owner.CreateGroupAsync("Second group", s.Member);
        await s.Owner.ShareAsync(second.Id, s.Deck.Id);
        (await s.Owner.GetAsync<DeckDto>($"/api/decks/{s.Deck.Id}"))!.SharedGroupCount.Should().Be(2);
        (await s.Owner.GetAsync<List<DeckDto>>("/api/decks"))!.Single().SharedGroupCount.Should().Be(2);

        await s.Member.PostAsync($"/api/groups/{s.Group.Id}/leave");

        (await View(s)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await s.Member.Http.GetAsync($"/api/groups/{second.Id}/decks/{s.Deck.Id}").StatusAsync()).Should().Be(HttpStatusCode.OK);
        await s.Member.CopyOkAsync(s.Deck.Id);
    }

    [Fact]
    public async Task Copy_IsRefusedWhenItMakesNoSense()
    {
        var s = await SharedAsync();
        var empty = await s.Owner.CreateDeckAsync("Empty");
        await s.Owner.ShareAsync(s.Group.Id, empty.Id);
        await s.Member.CopyOkAsync(s.Deck.Id);

        (await s.Owner.CopyAsync(s.Deck.Id).StatusAsync()).Should().Be(HttpStatusCode.Conflict, "it is the owner's own deck");
        (await s.Member.CopyAsync(s.Deck.Id).StatusAsync()).Should().Be(HttpStatusCode.Conflict, "already copied");
        (await s.Member.CopyAsync(empty.Id).StatusAsync()).Should().Be(HttpStatusCode.Conflict, "no cards");
        (await s.Member.CopyAsync(Guid.NewGuid()).StatusAsync()).Should().Be(HttpStatusCode.NotFound);
        (await s.Member.GetAsync<List<DeckDto>>("/api/decks")).Should().ContainSingle();
    }

    [Fact]
    public async Task Leaderboard_RanksMembersByTheirOwnReviews()
    {
        var s = await SharedAsync(new BasicCardContent("Second?", "Yes"));
        var outsider = await StudentClient.RegisterAsync(factory);
        var outsidersDeck = await outsider.CreateDeckAsync();
        await Review(outsider, (await outsider.CreateCardAsync(outsidersDeck.Id, new BasicCardContent("Q", "A"))).Id);
        var copy = await s.Member.CopyOkAsync(s.Deck.Id);
        foreach (var card in await CardsAsync(s.Member, copy.Id))
        {
            await Review(s.Member, card.Id);
        }

        await Review(s.Owner, s.Card.Id);
        var board = (await s.Owner.GetAsync<LeaderboardDto>($"/api/groups/{s.Group.Id}/leaderboard"))!;

        board.WeekStart.DayOfWeek.Should().Be(DayOfWeek.Monday);
        board.Entries.Select(e => (e.Rank, e.DisplayName, e.Reviews, e.Streak, e.IsMe)).Should().Equal((1, "Taras", 2, 1, false), (2, "Olena", 1, 1, true));
    }

    [Fact]
    public async Task Leaderboard_CountsFromMondayMidnightUtc()
    {
        var s = await SharedAsync();
        await Review(s.Owner, s.Card.Id);
        var monday = Domain.Groups.Leaderboard.WeekStart(DateOnly.FromDateTime(DateTime.UtcNow));
        await ShiftReviewsAsync(s.Owner, new DateTimeOffset(monday, TimeOnly.MinValue, TimeSpan.Zero).AddTicks(-TimeSpan.TicksPerSecond));

        var sundayBefore = (await s.Owner.GetAsync<LeaderboardDto>($"/api/groups/{s.Group.Id}/leaderboard"))!.Entries.Single(e => e.IsMe);
        await ShiftReviewsAsync(s.Owner, new DateTimeOffset(monday, TimeOnly.MinValue, TimeSpan.Zero));
        var mondayMidnight = (await s.Owner.GetAsync<LeaderboardDto>($"/api/groups/{s.Group.Id}/leaderboard"))!.Entries.Single(e => e.IsMe);

        sundayBefore.Reviews.Should().Be(0);
        mondayMidnight.Reviews.Should().Be(1);
    }

    private async Task ShiftReviewsAsync(StudentClient student, DateTimeOffset to)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StudyForgeDbContext>();
        await db.ReviewLogs.Where(l => l.UserId == student.UserId).ExecuteUpdateAsync(u => u.SetProperty(l => l.ReviewedAt, to));
    }
}

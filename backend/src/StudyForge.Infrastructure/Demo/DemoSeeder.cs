using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudyForge.Application.Abstractions;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Groups;
using StudyForge.Domain.Quizzes;
using StudyForge.Domain.Reviews;
using StudyForge.Domain.Statistics;
using StudyForge.Domain.Users;
using StudyForge.Infrastructure.Identity;
using StudyForge.Infrastructure.Persistence;

namespace StudyForge.Infrastructure.Demo;

/// <summary>
/// Fills an empty database for a demonstration: three accounts, decks in English and Ukrainian, a month of reviews and quizzes, and a study
/// group with a shared deck. Everything goes through the domain rules with a clock in the past, so statistics, streak and due cards fit
/// together. The same day always gives the same data.
/// </summary>
public sealed class DemoSeeder(
    StudyForgeDbContext db, UserManager<ApplicationUser> users, RoleManager<IdentityRole<Guid>> roles, IReviewScheduler scheduler, IClock clock)
{
    private const int DaysOfHistory = 30;
    private const int Seed = 42;

    /// <summary>Days without studying, counted back from today: a streak of 8 days now, the longest one has 11.</summary>
    private static readonly HashSet<int> DaysOff = [9, 10, 24, 25];

    private readonly Random _random = new(Seed);

    /// <summary>Why a database with accounts is refused.</summary>
    public const string NotEmptyMessage =
        "The demonstration data can only be written into an empty database, so that it never mixes with real data. Set ConnectionStrings__Default to another file.";

    /// <summary>Writes the data in one transaction.</summary>
    /// <exception cref="InvalidOperationException">The database already has accounts.</exception>
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await db.Users.AnyAsync(cancellationToken))
        {
            throw new InvalidOperationException(NotEmptyMessage);
        }

        var today = new DateTimeOffset(clock.UtcNow.UtcDateTime.Date, TimeSpan.Zero);
        var start = today.AddDays(-DaysOfHistory).AddHours(15);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await CreateUserAsync(DemoContent.AdminEmail, "Demo Administrator", UserRoles.Admin, start);
        var student = await CreateUserAsync(DemoContent.StudentEmail, "Olena Demo", UserRoles.Student, start);
        var friend = await CreateUserAsync(DemoContent.FriendEmail, "Taras Demo", UserRoles.Student, start);

        var biology = AddDeck(student, "Cell biology", "Biology", ["exam", "cells"], DemoContent.Biology, start);
        var systems = AddDeck(student, "Операційні системи", "Операційні системи", ["іспит"], DemoContent.OperatingSystems, start.AddDays(22));
        var networks = AddDeck(friend, "Computer networks", "Networks", ["exam"], DemoContent.Networks, start);
        Study(student, [biology, systems], today);
        Study(friend, [networks], today);
        await db.SaveChangesAsync(cancellationToken);

        TakeQuiz(student, biology, today.AddDays(-12).AddHours(16), rightAnswers: 5, questions: 8);
        TakeQuiz(student, biology, today.AddDays(-5).AddHours(16), rightAnswers: 6, questions: 8);
        TakeQuiz(student, biology, today.AddDays(-1).AddHours(16), rightAnswers: 7, questions: 8);

        var group = StudyGroup.Create(friend, "Exam preparation", start.AddDays(5));
        group.Join(student, start.AddDays(6));
        group.ShareDeck(networks.Deck, friend, start.AddDays(6));
        db.Add(group);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<Guid> CreateUserAsync(string email, string name, string role, DateTimeOffset now)
    {
        if (!await roles.RoleExistsAsync(role))
        {
            Ensure(await roles.CreateAsync(new IdentityRole<Guid>(role)));
        }

        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = email, Email = email, DisplayName = name, CreatedAt = now };
        Ensure(await users.CreateAsync(user, DemoContent.Password));
        Ensure(await users.AddToRoleAsync(user, role));
        return user.Id;
    }

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
        }
    }

    private StudiedDeck AddDeck(Guid owner, string title, string subject, string[] tags, DemoContent.Make[] content, DateTimeOffset now)
    {
        var deck = Deck.Create(owner, title, subject, tags, now);
        var cards = content.Select((make, i) => make(deck.Id, now.AddSeconds(i))).ToList();
        db.Add(deck);
        db.AddRange(cards);
        return new StudiedDeck(deck, cards, now);
    }

    /// <summary>Every afternoon (except on days off) all due cards are reviewed and one new card is started.</summary>
    private void Study(Guid user, IReadOnlyList<StudiedDeck> decks, DateTimeOffset today)
    {
        var states = new Dictionary<Guid, ReviewState>();
        for (var daysAgo = DaysOfHistory; daysAgo >= 1; daysAgo--)
        {
            if (DaysOff.Contains(daysAgo))
            {
                continue;
            }

            var now = today.AddDays(-daysAgo).AddHours(15.5);
            var fresh = 0;
            foreach (var (deck, cards, since) in decks.Where(d => d.Since <= now))
            {
                foreach (var card in cards.Where(c => states.TryGetValue(c.Id, out var s) ? s.IsDue(now, StudyCalendar.Utc) : fresh++ < 1))
                {
                    if (!states.TryGetValue(card.Id, out var state))
                    {
                        states[card.Id] = state = ReviewState.StartFor(card.Id, now);
                        db.Add(state);
                    }

                    var grade = _random.Next(100) switch { < 14 => ReviewGrade.Again, < 30 => ReviewGrade.Hard, < 82 => ReviewGrade.Good, _ => ReviewGrade.Easy };
                    var outcome = state.Apply(scheduler, grade, now, StudyCalendar.Utc);
                    card.RecordReview(outcome.IntervalDays, outcome.Lapsed, now);
                    db.Add(ReviewLog.Record(state, deck.Id, user, grade, outcome, scheduler.Kind, _random.Next(2_000, 15_000), now));
                    now = now.AddSeconds(_random.Next(5, 25));
                }
            }
        }
    }

    private void TakeQuiz(Guid user, StudiedDeck deck, DateTimeOffset start, int rightAnswers, int questions)
    {
        var chosen = deck.Cards.Where(c => c.IsReviewable).OrderBy(_ => _random.Next()).Take(questions).Select(c => c.CreateQuizQuestion(_random)).ToList();
        var quiz = Quiz.Create(deck.Deck.Id, user, chosen, start);
        quiz.Start(start);
        foreach (var question in quiz.Questions.Take(rightAnswers))
        {
            var answer = question is ChoiceQuestion choice
                ? [choice.CorrectIndex.ToString(System.Globalization.CultureInfo.InvariantCulture)]
                : question.CorrectAnswers;
            quiz.SaveAnswer(question.Id, answer, start.AddMinutes(3));
        }

        quiz.Submit(start.AddMinutes(6));
        quiz.Grade(start.AddMinutes(6));
        db.Add(quiz);
    }

    private sealed record StudiedDeck(Deck Deck, IReadOnlyList<Card> Cards, DateTimeOffset Since);
}

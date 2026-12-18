namespace StudyForge.Domain.Quizzes;

/// <summary>Lifecycle state of a <see cref="Quiz"/>.</summary>
public enum QuizStatus
{
    /// <summary>The questions are chosen, but the student cannot answer yet.</summary>
    Created,

    /// <summary>The student is answering.</summary>
    InProgress,

    /// <summary>The answers are final and wait for grading.</summary>
    Submitted,

    /// <summary>Graded; the result never changes again.</summary>
    Graded,

    /// <summary>Given up by the student, or not submitted in time.</summary>
    Abandoned,
}

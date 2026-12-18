using System.ComponentModel.DataAnnotations;

namespace StudyForge.Application.Abstractions;

/// <summary>Which page of a list to return.</summary>
public abstract record PageQuery
{
    /// <summary>Largest allowed page.</summary>
    public const int MaxPageSize = 100;

    /// <summary>Page number, starting at 1.</summary>
    [Range(1, 1_000_000)]
    public int Page { get; init; } = 1;

    /// <summary>Items per page.</summary>
    [Range(1, MaxPageSize)]
    public int PageSize { get; init; } = 20;

    /// <summary>Counts the items on earlier pages.</summary>
    public int CountBefore() => (Page - 1) * PageSize;
}

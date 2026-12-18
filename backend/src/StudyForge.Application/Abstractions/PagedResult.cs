namespace StudyForge.Application.Abstractions;

/// <summary>One page of a longer list.</summary>
/// <param name="Items">Items of this page.</param>
/// <param name="Total">Number of items on all pages.</param>
/// <param name="Page">Page number, starting at 1.</param>
/// <param name="PageSize">Largest number of items on a page.</param>
/// <typeparam name="T">Item type.</typeparam>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

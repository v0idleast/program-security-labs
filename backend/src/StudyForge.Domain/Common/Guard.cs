using StudyForge.Domain.Exceptions;

namespace StudyForge.Domain.Common;

/// <summary>Input checks shared by entities. Failures become <see cref="DomainValidationException"/>.</summary>
public static class Guard
{
    /// <summary>Trims <paramref name="value"/> and checks that it is not empty and not longer than <paramref name="maxLength"/>.</summary>
    /// <returns>The trimmed value.</returns>
    public static string RequiredText(string? value, string field, int maxLength)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new DomainValidationException(field, "This field is required.");
        }

        return MaxLength(trimmed, field, maxLength);
    }

    /// <summary>Trims <paramref name="value"/>; blank becomes <c>null</c>. Checks the maximum length.</summary>
    public static string? OptionalText(string? value, string field, int maxLength)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : MaxLength(trimmed, field, maxLength);
    }

    private static string MaxLength(string value, string field, int maxLength) =>
        value.Length <= maxLength
            ? value
            : throw new DomainValidationException(field, $"Use at most {maxLength} characters.");
}

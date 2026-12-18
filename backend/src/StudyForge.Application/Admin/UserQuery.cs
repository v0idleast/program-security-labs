using System.ComponentModel.DataAnnotations;
using StudyForge.Application.Abstractions;
using StudyForge.Domain.Users;

namespace StudyForge.Application.Admin;

/// <summary>Filters of the account list; those left out match everything.</summary>
public sealed record UserQuery : PageQuery
{
    /// <summary>Part of the name or email, in any letter case.</summary>
    [StringLength(100)]
    public string? Search { get; init; }

    /// <summary>Only blocked (or only active) accounts.</summary>
    public bool? Blocked { get; init; }

    /// <summary>Only accounts with this role.</summary>
    [AllowedValues(null, UserRoles.Student, UserRoles.Admin, ErrorMessage = "The role must be Student or Admin.")]
    public string? Role { get; init; }
}

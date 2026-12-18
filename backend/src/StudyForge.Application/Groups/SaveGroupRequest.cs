using System.ComponentModel.DataAnnotations;
using StudyForge.Domain.Groups;

namespace StudyForge.Application.Groups;

/// <summary>Values of a group when it is created or renamed.</summary>
/// <param name="Name">Group name, 1–60 characters.</param>
public sealed record SaveGroupRequest([Required, StringLength(StudyGroup.NameMaxLength)] string Name);

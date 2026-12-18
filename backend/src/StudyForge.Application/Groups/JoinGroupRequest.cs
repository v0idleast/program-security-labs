using System.ComponentModel.DataAnnotations;

namespace StudyForge.Application.Groups;

/// <summary>Request to join a group.</summary>
/// <param name="Code">Join code received from the group owner; case, spaces and dashes do not matter.</param>
public sealed record JoinGroupRequest([Required, StringLength(50)] string Code);

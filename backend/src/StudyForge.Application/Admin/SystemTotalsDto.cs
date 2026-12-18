namespace StudyForge.Application.Admin;

/// <summary>How much the system holds; numbers only.</summary>
/// <param name="Users">Accounts.</param>
/// <param name="BlockedUsers">Blocked accounts.</param>
/// <param name="Decks">Decks of all students.</param>
/// <param name="Cards">Cards of all students.</param>
/// <param name="Documents">Uploaded materials.</param>
/// <param name="Reviews">Card reviews ever done.</param>
/// <param name="Groups">Study groups.</param>
public sealed record SystemTotalsDto(int Users, int BlockedUsers, int Decks, int Cards, int Documents, int Reviews, int Groups);

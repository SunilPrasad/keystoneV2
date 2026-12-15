namespace App.Infrastructure.Persistence.Entities;

/// <summary>
/// A person in the company, and their login. One row per person, never duplicated. Team, pod, position and fixed
/// pay are not here: they change by month and live in the roster (<see cref="RosterLine"/>).
/// </summary>
public sealed class Member : TenantBusinessRecord
{
    public required string Name { get; set; }

    public string? Email { get; set; }

    /// <summary>The member's login (Auth0 subject), set when they accept their invitation. Empty means no login.</summary>
    public string? Auth0Id { get; set; }

    public DateTimeOffset? LastLoginAt { get; set; }

    public DateOnly JoinedDate { get; set; }

    public DateOnly? LeftDate { get; set; }
}
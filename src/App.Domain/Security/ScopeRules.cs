namespace App.Domain.Security;

/// <summary>Where someone sits this month for scope checks: their team and pod, or none (for example an Admin).</summary>
public readonly record struct Placement(Guid MemberId, Guid? TeamId, Guid? PodId);

/// <summary>
/// Whether a permission's scope covers another person (glossary: Scope). Own covers only yourself; Pod your pod's
/// people; Team your team's people; Company everyone. Someone without a placement is covered only at Company scope
/// (or Own, for themselves).
/// </summary>
public static class ScopeRules
{
    public static bool Covers(PermissionScope scope, Placement viewer, Placement person) => scope switch
    {
        PermissionScope.Company => true,
        PermissionScope.Team => viewer.MemberId == person.MemberId || (viewer.TeamId is { } team && person.TeamId == team),
        PermissionScope.Pod => viewer.MemberId == person.MemberId || (viewer.PodId is { } pod && person.PodId == pod),
        _ => viewer.MemberId == person.MemberId,
    };
}
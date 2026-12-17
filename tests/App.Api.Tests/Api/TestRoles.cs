namespace App.Api.Tests.Api;

/// <summary>
/// Roles a company might create (REQ-SETUP-004: none exist by default), used by tests that need someone with a
/// particular reach. Each is a list of permission codes with their scope.
/// </summary>
public static class TestRoles
{
    public const string SeniorManager = "Senior Manager";
    public const string Asm = "ASM";
    public const string Sc = "SC";
    public const string Se = "SE";

    /// <summary>Someone who closes deals: they can be picked as whose deal it is (REQ-SETUP-004 AC-10).</summary>
    public const string Closer = "Closer";

    /// <summary>Sees and logs only their own deals, and can't change them.</summary>
    public const string Salesperson = "Salesperson";

    /// <summary>REQ-SETUP-005: sends invitations and switches people Active or Inactive, nothing else.</summary>
    public const string LoginManager = "Login Manager";

    public static readonly IReadOnlyDictionary<string, IReadOnlyList<(string Code, string Scope)>> Grants =
        new Dictionary<string, IReadOnlyList<(string Code, string Scope)>>
        {
            [SeniorManager] = Every("Team", "home.view", "deals.view", "deals.close", "deals.edit", "members.view", "salaries.view", "targets.view", "targets.set"),
            [Asm] = Every("Pod", "home.view", "deals.view", "deals.close", "deals.edit", "members.view", "targets.view"),
            [Sc] = Every("Pod", "home.view", "deals.view", "deals.close", "deals.edit", "members.view", "targets.view"),
            [Se] = Every("Own", "home.view", "deals.view", "members.view", "targets.view"),
            [Closer] = Every("Own", "deals.close"),
            [Salesperson] = Every("Own", "deals.view", "deals.close"),
            [LoginManager] = Every("Company", "invitations.manage"),
        };

    private static (string Code, string Scope)[] Every(string scope, params string[] codes) =>
        [.. codes.Select(code => (code, scope))];
}
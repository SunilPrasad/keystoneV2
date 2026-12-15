namespace App.Infrastructure.Persistence;

/// <summary>
/// SQL for the RLS tenant-isolation policy (coding-standards assets/rls_policy_template.sql). Call it in the same
/// migration that creates the table, so no company-owned table ever exists without its policy.
/// </summary>
internal static class RowLevelSecurity
{
    /// <summary>The role the API connects as. Created once per server by db/setup.sql, not by migrations.</summary>
    public const string AppRole = "app_user";

    /// <summary>
    /// The current company as a uuid, or null. nullif turns the empty setting (no company) into null, which matches
    /// no rows; without it the cast of '' to uuid would fail instead.
    /// </summary>
    public const string CurrentTenant = "nullif(current_setting('app.tenant_id', true), '')::uuid";

    public static string TenantIsolation(string table, string grants) => $"""
        alter table {table} enable row level security;
        alter table {table} force row level security;
        grant {grants} on {table} to {AppRole};
        create policy tenant_isolation on {table} for all to {AppRole}
          using      (tenant_id = {CurrentTenant})
          with check (tenant_id = {CurrentTenant});
        """;
}
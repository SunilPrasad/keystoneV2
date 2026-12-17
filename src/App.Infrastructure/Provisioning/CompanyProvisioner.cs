using System.Text.Json;

using App.Domain.Common;
using App.Domain.Organisation;
using App.Domain.Settings;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

namespace App.Infrastructure.Provisioning;

/// <summary>
/// Creates a company with its default settings, the Admin role and its first Admin (REQ-PLAT-003 AC-9). A company
/// starts with no other roles: it creates its own (REQ-SETUP-004 AC-2). Platform operation: run only by the operator's setup command, on a connection that may
/// create companies. <paramref name="database"/> must work for <paramref name="tenantId"/>.
/// </summary>
public static class CompanyProvisioner
{
    /// <summary>The built-in role's fixed name (REQ-SETUP-004).</summary>
    public const string AdminRoleName = "Admin";

    public static async Task<ProvisionedCompany> CreateAsync(
        KeystoneDbContext database,
        Guid tenantId,
        NewCompany company,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(company);

        var name = CompanyNameRules.Normalise(company.CompanyName)
            ?? throw new ArgumentException("Enter the company name.", nameof(company));
        var email = company.AdminEmail.Trim();
        var normalizedEmail = email.ToLowerInvariant();
        if (await database.Logins.AnyAsync(login => login.NormalizedEmail == normalizedEmail, cancellationToken))
        {
            throw new InvalidOperationException("This email is already used in another Keystone account.");
        }

        CompanyCalendar.TryFindTimeZone(CompanyDefaults.TimeZoneId, out var timeZone);
        var firstMonth = MonthKey.From(CompanyCalendar.Today(now, timeZone));

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        database.Tenants.Add(new Tenant { Id = tenantId, Name = name, Status = TenantStatus.Active });
        await database.SaveChangesAsync(cancellationToken);

        var admin = new Member
        {
            Id = Guid.NewGuid(),
            Name = company.AdminName.Trim(),
            Email = email,
            JoinedDate = firstMonth.FirstDay,
        };
        database.Members.Add(admin);
        database.CompanySettings.Add(new CompanySettings
        {
            Name = name,
            TimeZone = CompanyDefaults.TimeZoneId,
            FinancialYearStartMonth = CompanyDefaults.FinancialYearStartMonth,
        });
        database.CompanyWeeklyOff.Add(new CompanyWeeklyOff
        {
            FromMonth = firstMonth.FirstDay,
            DayOfWeek = CompanyDefaults.WeeklyOffDay,
        });

        // The Admin role has every permission through IsAdmin, so it stores no permission rows.
        var adminRole = new Role { Id = Guid.NewGuid(), Name = AdminRoleName, IsAdmin = true };
        database.Roles.Add(adminRole);
        database.RoleMembers.Add(new RoleMember { RoleId = adminRole.Id, MemberId = admin.Id });
        await database.SaveChangesAsync(cancellationToken);

        var login = new Login
        {
            Id = Guid.NewGuid(),
            Email = email,
            NormalizedEmail = normalizedEmail,
            PasswordHash = company.AdminPasswordHash,
            TenantId = tenantId,
            MemberId = admin.Id,
            CreatedAt = now,
        };
        database.Logins.Add(login);
        database.AuditLog.Add(new AuditEntry
        {
            Id = Guid.NewGuid(),
            Action = "company.created",
            EntityType = "company",
            EntityId = tenantId,
            After = JsonSerializer.Serialize(new { name, adminEmail = email }),
        });
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new ProvisionedCompany(tenantId, admin.Id, login.Id);
    }
}
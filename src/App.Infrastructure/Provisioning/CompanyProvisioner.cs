using System.Text.Json;

using App.Domain.Common;
using App.Domain.Organisation;
using App.Domain.Security;
using App.Domain.Settings;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

namespace App.Infrastructure.Provisioning;

/// <summary>
/// Creates a company with its default settings, its ready-made security groups and its first Admin
/// (REQ-PLAT-003 AC-9). Platform operation: run only by the operator's setup command, on a connection that may
/// create companies. <paramref name="database"/> must work for <paramref name="tenantId"/>.
/// </summary>
public static class CompanyProvisioner
{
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

        var adminGroup = new SecurityGroup { Id = Guid.NewGuid(), Name = ReadyMadeGroups.Admin, IsSystem = true };
        database.SecurityGroups.Add(adminGroup);
        foreach (var code in await database.Permissions.Select(permission => permission.Code).ToListAsync(cancellationToken))
        {
            database.SecurityGroupPermissions.Add(new SecurityGroupPermission
            {
                SecurityGroupId = adminGroup.Id,
                PermissionCode = code,
                Scope = PermissionScope.Company,
            });
        }

        foreach (var (groupName, permissions) in ReadyMadeGroups.Editable)
        {
            var group = new SecurityGroup { Id = Guid.NewGuid(), Name = groupName };
            database.SecurityGroups.Add(group);
            foreach (var (code, scope) in permissions)
            {
                database.SecurityGroupPermissions.Add(new SecurityGroupPermission
                {
                    SecurityGroupId = group.Id,
                    PermissionCode = code,
                    Scope = scope,
                });
            }
        }

        database.SecurityGroupMembers.Add(new SecurityGroupMember { SecurityGroupId = adminGroup.Id, MemberId = admin.Id });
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
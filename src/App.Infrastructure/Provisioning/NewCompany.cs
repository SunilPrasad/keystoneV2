namespace App.Infrastructure.Provisioning;

/// <summary>What the operator gives to create a company (REQ-PLAT-003 AC-9). The password arrives already hashed.</summary>
public sealed record NewCompany(string CompanyName, string AdminName, string AdminEmail, string AdminPasswordHash);

/// <summary>The ids of what was created.</summary>
public sealed record ProvisionedCompany(Guid TenantId, Guid AdminMemberId, Guid LoginId);
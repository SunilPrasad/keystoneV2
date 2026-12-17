using App.Domain.Security;

namespace App.Api.Features.Roles;

/// <summary>
/// Team setup › Roles (REQ-SETUP-004): every role with its accesses and people, the accesses a role can be given, and
/// the people who can be given a role.
/// </summary>
public sealed record RolesResponse(
    IReadOnlyList<RoleResponse> Roles, IReadOnlyList<AccessResponse> Accesses, IReadOnlyList<RolePersonResponse> People);

/// <summary>A role. The Admin role lists no accesses: it has every one, at Company scope.</summary>
public sealed record RoleResponse(
    Guid Id, string Name, bool IsAdmin, IReadOnlyList<RoleAccessResponse> Accesses, IReadOnlyList<RolePersonResponse> People);

public sealed record RoleAccessResponse(string Code, PermissionScope Scope);

/// <summary>An access a role can be given. A company-only access is always given at Company scope.</summary>
public sealed record AccessResponse(string Code, string Name, string Area, bool IsSensitive, bool IsCompanyOnly);

public sealed record RolePersonResponse(Guid MemberId, string Name);

/// <summary>Create a role, or rename it and replace its accesses.</summary>
public sealed record RoleRequest(string? Name, IReadOnlyList<RoleAccessRequest>? Accesses);

/// <summary>Scope may be left out for a company-only access.</summary>
public sealed record RoleAccessRequest(string? Code, PermissionScope? Scope);
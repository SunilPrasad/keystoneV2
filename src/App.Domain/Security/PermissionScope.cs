namespace App.Domain.Security;

/// <summary>Whose data a permission covers, from narrowest to widest.</summary>
public enum PermissionScope
{
    Own,
    Pod,
    Team,
    Company,
}
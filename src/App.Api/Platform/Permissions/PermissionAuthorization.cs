using App.Api.Platform.Errors;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.Extensions.Options;

namespace App.Api.Platform.Permissions;

/// <summary>Endpoint metadata: the permission an endpoint needs and the message shown when it is missing.</summary>
public sealed record PermissionRequirement(string Code, string DeniedMessage) : IAuthorizationRequirement;

/// <summary>Endpoint metadata for endpoints open to every signed-in member of the company.</summary>
public sealed record AnyMemberRequirement : IAuthorizationRequirement;

public static class PermissionEndpointExtensions
{
    /// <summary>Every endpoint declares exactly one of these, or AllowAnonymous (checked by a test).</summary>
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, string code, string deniedMessage)
        where TBuilder : IEndpointConventionBuilder
    {
        var requirement = new PermissionRequirement(code, deniedMessage);
        builder.WithMetadata(requirement);
        return builder.RequireAuthorization(policy => policy
            .AddAuthenticationSchemes(Authentication.SessionCookie.Scheme)
            .RequireAuthenticatedUser()
            .AddRequirements(requirement));
    }

    public static TBuilder RequireAnyMember<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        var requirement = new AnyMemberRequirement();
        builder.WithMetadata(requirement);
        return builder.RequireAuthorization(policy => policy
            .AddAuthenticationSchemes(Authentication.SessionCookie.Scheme)
            .RequireAuthenticatedUser()
            .AddRequirements(requirement));
    }
}

internal sealed class PermissionHandler(MemberPermissions permissions) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (await permissions.ScopeOfAsync(requirement.Code, CancellationToken.None) is not null)
        {
            context.Succeed(requirement);
        }
    }
}

internal sealed class AnyMemberHandler(Tenancy.RequestTenantContext tenantContext) : AuthorizationHandler<AnyMemberRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, AnyMemberRequirement requirement)
    {
        if (tenantContext.ActingMemberId is not null)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

/// <summary>401 when not signed in, 403 with the endpoint's own message when the permission is missing.</summary>
internal sealed class PermissionResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Challenged)
        {
            return ProblemResponses.WriteAsync(context, StatusCodes.Status401Unauthorized, "Sign in to continue.");
        }

        if (authorizeResult.Forbidden)
        {
            var message = context.GetEndpoint()?.Metadata.GetMetadata<PermissionRequirement>()?.DeniedMessage
                ?? "You don't have access to this.";
            return ProblemResponses.WriteAsync(context, StatusCodes.Status403Forbidden, message);
        }

        return _default.HandleAsync(next, context, policy, authorizeResult);
    }
}

public static class PermissionSetup
{
    public static IServiceCollection AddKeystonePermissions(this IServiceCollection services)
    {
        services.AddScoped<MemberPermissions>();
        services.AddScoped<IAuthorizationHandler, PermissionHandler>();
        services.AddScoped<IAuthorizationHandler, AnyMemberHandler>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, PermissionResultHandler>();
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder(Authentication.SessionCookie.Scheme).RequireAuthenticatedUser().Build());
        return services;
    }
}
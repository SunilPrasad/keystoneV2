using App.Api.Platform.Authentication;
using App.Api.Platform.Errors;
using App.Api.Platform.Permissions;
using App.Api.Platform.Tenancy;
using App.Infrastructure.Persistence;

using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.SignIn;

public sealed record SignInRequest(string? Email, string? Password);

/// <summary>The signed-in member and what they may do, so the app can hide pages they can't use.</summary>
public sealed record MeResponse(Guid MemberId, string Name, string? Email, IReadOnlyDictionary<string, App.Domain.Security.PermissionScope> Permissions);

/// <summary>REQ-PLAT-003: sign in, sign out, who am I, and the anti-forgery tokens the app needs first.</summary>
public static class SignInEndpoints
{
    public const string IncorrectMessage = "Email or password is incorrect.";
    public const string LockedMessage = "Too many attempts. Try again in 15 minutes.";
    public const string InactiveMessage = "Your access has ended. Contact your admin.";

    public static void MapSignInEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth");

        // The app calls this first to receive its anti-forgery cookie (AC-7).
        auth.MapGet("/antiforgery", (HttpContext context) =>
        {
            AuthenticationSetup.IssueAntiforgeryTokens(context);
            return Results.NoContent();
        }).AllowAnonymous();

        auth.MapPost("/sign-in", SignInAsync).AllowAnonymous();
        auth.MapPost("/sign-out", SignOutAsync).RequireAnyMember();
        auth.MapGet("/me", MeAsync).RequireAnyMember();
    }

    private static async Task<IResult> SignInAsync(SignInRequest request, SignInService signIn, HttpContext context, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
        {
            return ProblemResponses.Validation("email", "Enter your email and password.");
        }

        var result = await signIn.SignInAsync(request.Email, request.Password, cancellationToken);
        switch (result.Outcome)
        {
            case SignInOutcome.Locked:
                return Results.Problem(detail: LockedMessage, statusCode: StatusCodes.Status429TooManyRequests, title: "Locked.");
            case SignInOutcome.Inactive:
                return Results.Problem(detail: InactiveMessage, statusCode: StatusCodes.Status403Forbidden, title: "Access ended.");
            case SignInOutcome.Incorrect:
                return Results.Problem(detail: IncorrectMessage, statusCode: StatusCodes.Status401Unauthorized, title: "Not signed in.");
        }

        var principal = AuthenticationSetup.PrincipalFor(result.SessionId!.Value);
        await context.SignInAsync(SessionCookie.Scheme, principal, new AuthenticationProperties { IsPersistent = false });

        // The anti-forgery token is bound to the user, so the signed-in user gets a fresh pair.
        context.User = principal;
        AuthenticationSetup.IssueAntiforgeryTokens(context);
        return Results.NoContent();
    }

    private static async Task<IResult> SignOutAsync(SignInService signIn, HttpContext context, CancellationToken cancellationToken)
    {
        if (AuthenticationSetup.SessionIdOf(context.User) is { } sessionId)
        {
            await signIn.SignOutAsync(sessionId, cancellationToken);
        }

        await context.SignOutAsync(SessionCookie.Scheme);
        context.User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity());
        AuthenticationSetup.IssueAntiforgeryTokens(context);
        return Results.NoContent();
    }

    private static async Task<IResult> MeAsync(
        KeystoneDbContext database, RequestTenantContext tenant, MemberPermissions permissions, CancellationToken cancellationToken)
    {
        var memberId = tenant.Required.MemberId;
        var member = await database.Members
            .AsNoTracking()
            .Where(row => row.Id == memberId)
            .Select(row => new { row.Id, row.Name, row.Email })
            .SingleAsync(cancellationToken);
        return Results.Ok(new MeResponse(member.Id, member.Name, member.Email, await permissions.AllAsync(cancellationToken)));
    }
}
using App.Api.Platform.Authentication;
using App.Api.Platform.Email;
using App.Api.Platform.Errors;

using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace App.Api.Features.PasswordReset;

public sealed record ForgotPasswordRequest(string? Email);

/// <summary>The same answer for every email (AC-1).</summary>
public sealed record ForgotPasswordResponse(string Message);

/// <summary>What the reset page shows before the person chooses a new password.</summary>
public sealed record PasswordResetResponse(string Email, int MinimumPasswordLength);

public sealed record ResetPasswordRequest(string? Password);

/// <summary>
/// REQ-SETUP-006 Forgot password, all before sign-in: ask for a link, open it, set a new password. Emails go through
/// the queue so the answer takes as long whether or not the email has an account.
/// </summary>
public static partial class PasswordResetEndpoints
{
    public const string SentMessage = "If this email has a Keystone account, we've sent a reset link.";
    public const string EmailNeededMessage = "Enter your email.";
    public const string LinkMessage = "This reset link has expired or was already used. Ask for a new one.";
    public const string SameMessage = "Choose a password different from your current one.";

    public static void MapPasswordResetEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth");
        auth.MapPost("/forgot-password", ForgotAsync).AllowAnonymous();
        auth.MapGet("/reset-password/{token}", OpenAsync).AllowAnonymous();
        auth.MapPost("/reset-password/{token}", ResetAsync).AllowAnonymous();
    }

    public static string PasswordMessage(int length) => $"Choose a password of at least {length} characters.";

    /// <summary>AC-1, AC-2, AC-6: always the same answer; an email only when there is someone to send it to.</summary>
    private static async Task<IResult> ForgotAsync(
        ForgotPasswordRequest request,
        SignInService signIn,
        IEmailQueue emails,
        IOptions<WebAppOptions> webApp,
        ILoggerFactory loggers,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
        {
            return ProblemResponses.Validation("email", EmailNeededMessage);
        }

        var reset = await signIn.RequestPasswordResetAsync(request.Email, cancellationToken);
        if (reset is not null)
        {
            if (webApp.Value.PublicUrl is { } baseUrl)
            {
                emails.Enqueue(ResetEmails.Link(reset, $"{baseUrl.TrimEnd('/')}/reset-password/{reset.Token}"));
            }
            else
            {
                LogNoPublicUrl(loggers.CreateLogger(nameof(PasswordResetEndpoints)));
            }
        }

        return Results.Ok(new ForgotPasswordResponse(SentMessage));
    }

    private static async Task<IResult> OpenAsync(string token, SignInService signIn, CancellationToken cancellationToken) =>
        await signIn.OpenPasswordResetAsync(token, cancellationToken) is { } email
            ? Results.Ok(new PasswordResetResponse(email, signIn.MinimumPasswordLength))
            : ProblemResponses.NotFound(LinkMessage);

    /// <summary>AC-3, AC-5, AC-7: sets the password, tells the member by email and signs them in here.</summary>
    private static async Task<IResult> ResetAsync(
        string token,
        ResetPasswordRequest request,
        SignInService signIn,
        IEmailQueue emails,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var result = await signIn.ResetPasswordAsync(token, request.Password ?? "", cancellationToken);
        switch (result.Outcome)
        {
            case PasswordResetOutcome.LinkNotValid:
                return ProblemResponses.NotFound(LinkMessage);
            case PasswordResetOutcome.TooShort:
                return ProblemResponses.Validation("password", PasswordMessage(signIn.MinimumPasswordLength));
            case PasswordResetOutcome.SameAsCurrent:
                return ProblemResponses.Validation("password", SameMessage);
        }

        emails.Enqueue(ResetEmails.Changed(result.Email!, result.Name!));
        var principal = AuthenticationSetup.PrincipalFor(result.SessionId!.Value);
        await context.SignInAsync(SessionCookie.Scheme, principal, new AuthenticationProperties { IsPersistent = false });
        context.User = principal;
        AuthenticationSetup.IssueAntiforgeryTokens(context);
        return Results.NoContent();
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "WebApp:PublicUrl isn't set, so a password reset email was not sent.")]
    private static partial void LogNoPublicUrl(ILogger logger);
}
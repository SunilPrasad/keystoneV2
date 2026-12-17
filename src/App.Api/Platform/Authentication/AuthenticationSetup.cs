using System.Security.Claims;

using App.Api.Platform.Errors;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace App.Api.Platform.Authentication;

public static class AuthenticationSetup
{
    public const string AntiforgeryHeader = "X-XSRF-TOKEN";

    /// <summary>Readable by the app's scripts (it is only the request half of the anti-forgery pair).</summary>
    public const string AntiforgeryRequestCookie = "XSRF-TOKEN";

    public static IServiceCollection AddKeystoneSignIn(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<SignInOptions>(configuration.GetSection(SignInOptions.Section));
        services.AddSingleton<IPasswordHasher<App.Infrastructure.Persistence.Entities.Login>, PasswordHasher<App.Infrastructure.Persistence.Entities.Login>>();
        services.AddScoped<SignInService>();
        services.AddScoped<MemberLogins>();

        services
            .AddAuthentication(SessionCookie.Scheme)
            .AddCookie(SessionCookie.Scheme, options =>
            {
                options.Cookie.Name = SessionCookie.Name;
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.Path = "/";

                // The server-side session decides expiry (AC-4). The cookie lasts as long as the idle timeout (set
                // below from SignInOptions) and is renewed while the member uses the app.
                options.SlidingExpiration = true;
                options.Events = new CookieAuthenticationEvents
                {
                    OnValidatePrincipal = ValidateSessionAsync,
                    OnRedirectToLogin = context => ProblemResponses.WriteAsync(context.HttpContext, StatusCodes.Status401Unauthorized, "Sign in to continue."),
                    OnRedirectToAccessDenied = context => ProblemResponses.WriteAsync(context.HttpContext, StatusCodes.Status403Forbidden, "You don't have access to this."),
                };
            });

        services
            .AddOptions<CookieAuthenticationOptions>(SessionCookie.Scheme)
            .Configure<IOptions<SignInOptions>>((cookie, signIn) => cookie.ExpireTimeSpan = signIn.Value.IdleTimeout);

        services.AddAntiforgery(options =>
        {
            options.HeaderName = AntiforgeryHeader;
            options.Cookie.Name = "__Host-keystone-xsrf";
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });

        return services;
    }

    /// <summary>
    /// AC-7: every request that changes data must carry the anti-forgery header. Runs after authentication, because
    /// the token is bound to the signed-in user.
    /// </summary>
    public static IApplicationBuilder UseKeystoneAntiforgery(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method)
                && !HttpMethods.IsOptions(context.Request.Method))
            {
                var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();
                if (!await antiforgery.IsRequestValidAsync(context))
                {
                    await ProblemResponses.WriteAsync(context, StatusCodes.Status400BadRequest, "This page has expired. Reload it and try again.");
                    return;
                }
            }

            await next(context);
        });

    /// <summary>Issues a fresh anti-forgery pair for the current user (after sign-in or sign-out the user changes).</summary>
    public static void IssueAntiforgeryTokens(HttpContext context)
    {
        var tokens = context.RequestServices.GetRequiredService<IAntiforgery>().GetAndStoreTokens(context);
        context.Response.Cookies.Append(AntiforgeryRequestCookie, tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/",
        });
    }

    public static ClaimsPrincipal PrincipalFor(Guid sessionId) =>
        new(new ClaimsIdentity([new Claim(SessionCookie.SessionIdClaim, sessionId.ToString())], SessionCookie.Scheme));

    public static Guid? SessionIdOf(ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(SessionCookie.SessionIdClaim), out var id) ? id : null;

    private static async Task ValidateSessionAsync(CookieValidatePrincipalContext context)
    {
        var sessionId = context.Principal is null ? null : SessionIdOf(context.Principal);
        var service = context.HttpContext.RequestServices.GetRequiredService<SignInService>();
        if (sessionId is null || !await service.ValidateSessionAsync(sessionId.Value, context.HttpContext.RequestAborted))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(SessionCookie.Scheme);
        }
    }
}
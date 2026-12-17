using System.Globalization;
using System.Net;

using App.Api.Platform.Authentication;
using App.Api.Platform.Email;

namespace App.Api.Features.PasswordReset;

/// <summary>REQ-SETUP-006: the reset link email (AC-3) and the "password changed" email (AC-7).</summary>
internal static class ResetEmails
{
    public static EmailMessage Link(PasswordResetEmail reset, string link)
    {
        var expires = reset.ExpiresAt.ToString("HH:mm 'UTC'", CultureInfo.InvariantCulture);
        var text = $"""
            Hi {reset.Name},

            Someone asked to reset the password for your Keystone account. If it was you, choose a new password here:
            {link}

            The link works once and expires at {expires}, an hour from now. If you didn't ask, ignore this email: your
            password stays the same.
            """;
        var html = $"""
            <p>Hi {WebUtility.HtmlEncode(reset.Name)},</p>
            <p>Someone asked to reset the password for your Keystone account. If it was you, choose a new password:</p>
            <p><a href="{WebUtility.HtmlEncode(link)}">Reset your password</a></p>
            <p>The link works once and expires at {expires}, an hour from now. If you didn't ask, ignore this email: your password stays the same.</p>
            """;
        return new EmailMessage(reset.Email, "Reset your Keystone password", text, html);
    }

    public static EmailMessage Changed(string email, string name)
    {
        var text = $"""
            Hi {name},

            Your Keystone password was just changed, and you were signed out everywhere else.

            If you didn't do this, contact your admin straight away.
            """;
        var html = $"""
            <p>Hi {WebUtility.HtmlEncode(name)},</p>
            <p>Your Keystone password was just changed, and you were signed out everywhere else.</p>
            <p>If you didn't do this, contact your admin straight away.</p>
            """;
        return new EmailMessage(email, "Your Keystone password was changed", text, html);
    }
}
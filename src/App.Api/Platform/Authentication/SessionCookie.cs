namespace App.Api.Platform.Authentication;

/// <summary>Names used by the session cookie (REQ-PLAT-003).</summary>
public static class SessionCookie
{
    public const string Scheme = "KeystoneSession";

    /// <summary>__Host- cookies are sent only over HTTPS, only to this host and path /, never to other sites.</summary>
    public const string Name = "__Host-keystone-session";

    /// <summary>The only claim in the cookie: the server-side session id.</summary>
    public const string SessionIdClaim = "sid";
}
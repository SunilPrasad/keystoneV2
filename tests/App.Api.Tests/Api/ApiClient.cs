using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace App.Api.Tests.Api;

/// <summary>
/// Talks to the API like the browser app: keeps cookies by hand (so a test can replay an old one) and sends the
/// anti-forgery header on every request that changes data.
/// </summary>
public sealed class ApiClient(HttpClient http) : IDisposable
{
    /// <summary>The API's JSON settings: web defaults with enums as strings.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    private readonly Dictionary<string, string> _cookies = new(StringComparer.Ordinal);

    public string? SessionCookie => _cookies.GetValueOrDefault("__Host-keystone-session");

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body = null, bool withAntiforgery = true)
    {
        if (method != HttpMethod.Get && withAntiforgery && !_cookies.ContainsKey("XSRF-TOKEN"))
        {
            await SendAsync(HttpMethod.Get, "/api/auth/antiforgery");
        }

        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (_cookies.Count > 0)
        {
            request.Headers.Add("Cookie", string.Join("; ", _cookies.Select(cookie => $"{cookie.Key}={cookie.Value}")));
        }

        if (method != HttpMethod.Get && withAntiforgery && _cookies.TryGetValue("XSRF-TOKEN", out var token))
        {
            request.Headers.Add("X-XSRF-TOKEN", Uri.UnescapeDataString(token));
        }

        var response = await http.SendAsync(request);
        Remember(response);
        return response;
    }

    public Task<HttpResponseMessage> GetAsync(string path) => SendAsync(HttpMethod.Get, path);

    public Task<HttpResponseMessage> PostAsync(string path, object? body = null) => SendAsync(HttpMethod.Post, path, body);

    public Task<HttpResponseMessage> PutAsync(string path, object body) => SendAsync(HttpMethod.Put, path, body);

    public Task<HttpResponseMessage> DeleteAsync(string path) => SendAsync(HttpMethod.Delete, path);

    /// <summary>
    /// Like the app's sign-in page: fetches fresh anti-forgery tokens first, because tokens from an ended session
    /// belong to the old user and are refused.
    /// </summary>
    public async Task<HttpResponseMessage> SignInAsync(string email, string password)
    {
        await GetAsync("/api/auth/antiforgery");
        return await PostAsync("/api/auth/sign-in", new { email, password });
    }

    public async Task SignInOkAsync(string email, string password)
    {
        var response = await SignInAsync(email, password);
        if (response.StatusCode != HttpStatusCode.NoContent)
        {
            throw new InvalidOperationException($"Sign-in failed: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        }
    }

    /// <summary>Replaces the session cookie, to replay an old one.</summary>
    public void UseSessionCookie(string value) => _cookies["__Host-keystone-session"] = value;

    public static async Task<string?> DetailAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("detail", out var detail) ? detail.GetString() : null;
    }

    public void Dispose() => http.Dispose();

    private void Remember(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var values))
        {
            return;
        }

        foreach (var header in values)
        {
            var pair = header.Split(';')[0];
            var separator = pair.IndexOf('=', StringComparison.Ordinal);
            var name = pair[..separator];
            var value = pair[(separator + 1)..];
            var expired = header.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase);
            if (expired || value.Length == 0)
            {
                _cookies.Remove(name);
            }
            else
            {
                _cookies[name] = value;
            }
        }
    }
}
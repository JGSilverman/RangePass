using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace RangePass.Api.Tests;

internal static class ApiClient
{
    public const string ValidPassword = "Range-Pass-123!";

    public static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";

    public static Task<HttpResponseMessage> RegisterAsync(this HttpClient client, string email, string password = ValidPassword)
        => client.PostAsJsonAsync("/api/v1/auth/register", new { email, password });

    public static Task<HttpResponseMessage> LoginAsync(this HttpClient client, string email, string password = ValidPassword)
        => client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });

    /// <summary>Registers a new account and signs in, returning its tokens.</summary>
    public static async Task<(string Email, TokenResponse Tokens)> CreateSignedInUserAsync(this HttpClient client)
    {
        var email = NewEmail();
        (await client.RegisterAsync(email)).EnsureSuccessStatusCode();

        var login = await client.LoginAsync(email);
        login.EnsureSuccessStatusCode();

        var tokens = await login.Content.ReadFromJsonAsync<TokenResponse>()
            ?? throw new InvalidOperationException("Login returned no tokens.");
        return (email, tokens);
    }

    public static Task<HttpResponseMessage> GetMeAsync(this HttpClient client, string? accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/me");
        if (accessToken is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client.SendAsync(request);
    }
}

internal sealed record TokenResponse(string TokenType, string AccessToken, long ExpiresIn, string RefreshToken);

internal sealed record MeResponse(string Id, string Email, bool EmailConfirmed);

internal sealed record ProblemResponse(string? Detail, Dictionary<string, string[]>? Errors);

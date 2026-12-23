using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RangePass.Mobile.Services;

/// <summary>
/// Registration and sign-in against the RangePass API (ASP.NET Core Identity bearer tokens).
/// Tokens are kept in platform secure storage, never in preferences or plain files.
/// </summary>
public sealed class AuthService
{
    private const string AccessTokenKey = "auth.access_token";
    private const string RefreshTokenKey = "auth.refresh_token";
    private const string ExpiresAtKey = "auth.expires_at";
    private const string EmailKey = "auth.email";

    private static readonly TimeSpan RefreshSkew = TimeSpan.FromMinutes(1);

    private readonly HttpClient _http;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private Task? _initialization;
    private string? _accessToken;
    private string? _refreshToken;
    private DateTimeOffset _expiresAt;

    public AuthService(ApiOptions options)
    {
        _http = new HttpClient
        {
            BaseAddress = new Uri(options.BaseAddress.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(30)
        };
    }

    public bool IsSignedIn => _refreshToken is not null;
    public string? Email { get; private set; }

    public event Action? AuthenticationChanged;

    /// <summary>Restores a saved session once per app run. Safe to await from any page.</summary>
    public Task InitializeAsync() => _initialization ??= RestoreSessionAsync();

    public async Task<AuthResult> RegisterAsync(string email, string password)
    {
        HttpResponseMessage response;
        try
        {
            response = await _http.PostAsJsonAsync("api/v1/auth/register", new { email, password });
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return AuthResult.Fail(UnreachableMessage);
        }

        if (response.IsSuccessStatusCode)
            return await SignInAsync(email, password);

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
            return AuthResult.Fail(TooManyRequestsMessage);

        return AuthResult.Fail(await ReadValidationErrorsAsync(response));
    }

    public async Task<AuthResult> SignInAsync(string email, string password)
    {
        HttpResponseMessage response;
        try
        {
            response = await _http.PostAsJsonAsync("api/v1/auth/login", new { email, password });
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return AuthResult.Fail(UnreachableMessage);
        }

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
            return AuthResult.Fail(TooManyRequestsMessage);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            var problem = await TryReadAsync<ProblemDetailsResponse>(response);
            return AuthResult.Fail(problem?.Detail == "LockedOut"
                ? "Too many failed attempts. Try again in 15 minutes."
                : "Email or password is incorrect.");
        }

        if (!response.IsSuccessStatusCode)
            return AuthResult.Fail("Sign-in failed. Please try again.");

        var tokens = await TryReadAsync<AccessTokenResponse>(response);
        if (tokens is null)
            return AuthResult.Fail("Sign-in failed. Please try again.");

        await SaveTokensAsync(tokens);
        Email = email.Trim();
        await SecureStorage.Default.SetAsync(EmailKey, Email);
        AuthenticationChanged?.Invoke();
        return AuthResult.Ok();
    }

    public Task SignOutAsync()
    {
        // Identity bearer tokens are stateless; discarding them ends the session on this device.
        ClearTokens();
        AuthenticationChanged?.Invoke();
        return Task.CompletedTask;
    }

    /// <summary>
    /// A valid access token for API calls, refreshed when close to expiry; null when signed out.
    /// </summary>
    public async Task<string?> GetAccessTokenAsync()
    {
        await InitializeAsync();

        await _tokenLock.WaitAsync();
        try
        {
            if (_refreshToken is null)
                return null;

            if (_accessToken is not null && DateTimeOffset.UtcNow < _expiresAt - RefreshSkew)
                return _accessToken;

            var refreshed = await RefreshAsync(_refreshToken);
            if (refreshed == RefreshOutcome.Rejected)
            {
                ClearTokens();
                AuthenticationChanged?.Invoke();
            }

            return refreshed == RefreshOutcome.Refreshed ? _accessToken : null;
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    private async Task RestoreSessionAsync()
    {
        try
        {
            _refreshToken = await SecureStorage.Default.GetAsync(RefreshTokenKey);
            _accessToken = await SecureStorage.Default.GetAsync(AccessTokenKey);
            Email = await SecureStorage.Default.GetAsync(EmailKey);
            var expiresAt = await SecureStorage.Default.GetAsync(ExpiresAtKey);
            _expiresAt = DateTimeOffset.TryParse(expiresAt, out var parsed) ? parsed : DateTimeOffset.MinValue;
        }
        catch (Exception)
        {
            // Secure storage can become unreadable (for example after a backup restore); start signed out.
            ClearTokens();
        }

        if (_refreshToken is null)
            return;

        // If the server rejects the saved refresh token, the user has to sign in again.
        // If the server is unreachable, keep the session so the user is not signed out offline.
        if (DateTimeOffset.UtcNow >= _expiresAt - RefreshSkew &&
            await RefreshAsync(_refreshToken) == RefreshOutcome.Rejected)
        {
            ClearTokens();
        }

        AuthenticationChanged?.Invoke();
    }

    private async Task<RefreshOutcome> RefreshAsync(string refreshToken)
    {
        try
        {
            var response = await _http.PostAsJsonAsync("api/v1/auth/refresh", new { refreshToken });
            if (!response.IsSuccessStatusCode)
                return response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest
                    ? RefreshOutcome.Rejected
                    : RefreshOutcome.Unavailable;

            var tokens = await TryReadAsync<AccessTokenResponse>(response);
            if (tokens is null)
                return RefreshOutcome.Unavailable;

            await SaveTokensAsync(tokens);
            return RefreshOutcome.Refreshed;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return RefreshOutcome.Unavailable;
        }
    }

    private async Task SaveTokensAsync(AccessTokenResponse tokens)
    {
        _accessToken = tokens.AccessToken;
        _refreshToken = tokens.RefreshToken;
        _expiresAt = DateTimeOffset.UtcNow.AddSeconds(tokens.ExpiresIn);

        await SecureStorage.Default.SetAsync(AccessTokenKey, _accessToken);
        await SecureStorage.Default.SetAsync(RefreshTokenKey, _refreshToken);
        await SecureStorage.Default.SetAsync(ExpiresAtKey, _expiresAt.ToString("O"));
    }

    private void ClearTokens()
    {
        _accessToken = null;
        _refreshToken = null;
        _expiresAt = DateTimeOffset.MinValue;
        Email = null;

        SecureStorage.Default.Remove(AccessTokenKey);
        SecureStorage.Default.Remove(RefreshTokenKey);
        SecureStorage.Default.Remove(ExpiresAtKey);
        SecureStorage.Default.Remove(EmailKey);
    }

    private static async Task<string> ReadValidationErrorsAsync(HttpResponseMessage response)
    {
        var problem = await TryReadAsync<ProblemDetailsResponse>(response);
        if (problem?.Errors is not { Count: > 0 } errors)
            return "Registration failed. Please try again.";

        if (errors.Keys.Any(key => key is "DuplicateUserName" or "DuplicateEmail"))
            return "An account with that email already exists. Try signing in.";

        return string.Join(" ", errors.Values.SelectMany(messages => messages).Distinct());
    }

    private static async Task<T?> TryReadAsync<T>(HttpResponseMessage response) where T : class
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<T>();
        }
        catch (JsonException)
        {
            return null;
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }

    private const string UnreachableMessage = "Can't reach RangePass. Check your connection and try again.";
    private const string TooManyRequestsMessage = "Too many attempts. Wait a minute and try again.";

    private enum RefreshOutcome { Refreshed, Rejected, Unavailable }

    private sealed record AccessTokenResponse(
        [property: JsonPropertyName("accessToken")] string AccessToken,
        [property: JsonPropertyName("expiresIn")] long ExpiresIn,
        [property: JsonPropertyName("refreshToken")] string RefreshToken);

    private sealed record ProblemDetailsResponse(
        [property: JsonPropertyName("detail")] string? Detail,
        [property: JsonPropertyName("errors")] Dictionary<string, string[]>? Errors);
}

public sealed record AuthResult(bool Succeeded, string? Error)
{
    public static AuthResult Ok() => new(true, null);
    public static AuthResult Fail(string error) => new(false, error);
}

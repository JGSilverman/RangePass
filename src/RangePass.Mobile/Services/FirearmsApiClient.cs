using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace RangePass.Mobile.Services;

public sealed record Firearm(
    Guid Id,
    string Make,
    string Model,
    string? SerialNumber,
    string? Nickname,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc)
{
    /// <summary>The nickname, or "Make Model" when there is none.</summary>
    public string DisplayName => string.IsNullOrWhiteSpace(Nickname) ? $"{Make} {Model}" : Nickname;
}

public sealed record NewFirearm(string Make, string Model, string? SerialNumber, string? Nickname);

/// <summary>
/// The outcome of an API call: a value, or an error message plus any per-field validation errors
/// (keyed by field name, as the API returns them).
/// </summary>
public sealed record ApiResult<T>(T? Value, string? Error, IReadOnlyDictionary<string, string[]> FieldErrors)
{
    public bool Succeeded => Error is null;

    public static ApiResult<T> Ok(T value) => new(value, null, Empty);
    public static ApiResult<T> Fail(string error, IReadOnlyDictionary<string, string[]>? fieldErrors = null)
        => new(default, error, fieldErrors ?? Empty);

    private static readonly IReadOnlyDictionary<string, string[]> Empty = new Dictionary<string, string[]>();
}

/// <summary>Calls the RangePass firearm endpoints as the signed-in user.</summary>
public sealed class FirearmsApiClient
{
    private readonly HttpClient _http;
    private readonly AuthService _auth;

    public FirearmsApiClient(ApiOptions options, AuthService auth)
    {
        _auth = auth;
        _http = new HttpClient
        {
            BaseAddress = new Uri(options.BaseAddress.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(30)
        };
    }

    public Task<ApiResult<List<Firearm>>> GetMyFirearmsAsync()
        => SendAsync<List<Firearm>>(HttpMethod.Get, "api/v1/firearms", body: null);

    public Task<ApiResult<Firearm>> CreateAsync(NewFirearm firearm)
        => SendAsync<Firearm>(HttpMethod.Post, "api/v1/firearms", firearm);

    private async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string path, object? body)
    {
        var token = await _auth.GetAccessTokenAsync();
        if (token is null)
            return ApiResult<T>.Fail("Your session has ended. Please sign in again.");

        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
            request.Content = JsonContent.Create(body);

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return ApiResult<T>.Fail("Can't reach RangePass. Check your connection and try again.");
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                var value = await TryReadAsync<T>(response);
                return value is null
                    ? ApiResult<T>.Fail("Something went wrong. Please try again.")
                    : ApiResult<T>.Ok(value);
            }

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                // The token was rejected; end the session so the app returns to sign-in.
                await _auth.SignOutAsync();
                return ApiResult<T>.Fail("Your session has ended. Please sign in again.");
            }

            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                var problem = await TryReadAsync<ProblemResponse>(response);
                if (problem?.Errors is { Count: > 0 } errors)
                    return ApiResult<T>.Fail("Please fix the highlighted fields.", errors);
            }

            return ApiResult<T>.Fail("Something went wrong. Please try again.");
        }
    }

    private static async Task<TValue?> TryReadAsync<TValue>(HttpResponseMessage response)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<TValue>();
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            return default;
        }
    }

    private sealed record ProblemResponse(Dictionary<string, string[]>? Errors);
}

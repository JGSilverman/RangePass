using System.Net;
using System.Net.Http.Json;

namespace RangePass.Api.Tests;

public sealed class AuthEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Health_ReturnsOk()
    {
        var response = await _client.GetAsync("/api/v1/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Register_WithValidCredentials_Succeeds()
    {
        var response = await _client.RegisterAsync(ApiClient.NewEmail());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Register_WithExistingEmail_IsRejected()
    {
        var email = ApiClient.NewEmail();
        (await _client.RegisterAsync(email)).EnsureSuccessStatusCode();

        var response = await _client.RegisterAsync(email);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>();
        Assert.NotNull(problem?.Errors);
        Assert.Contains(problem.Errors.Keys, key => key is "DuplicateUserName" or "DuplicateEmail");
    }

    [Theory]
    [InlineData("Short1!")]        // fewer than 8 characters
    [InlineData("alllower-123")]   // no upper case
    [InlineData("ALLUPPER-123")]   // no lower case
    [InlineData("NoDigits-abc")]   // no digit
    [InlineData("NoSymbol123a")]   // no symbol
    public async Task Register_WithWeakPassword_IsRejected(string password)
    {
        var email = ApiClient.NewEmail();

        var response = await _client.RegisterAsync(email, password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.LoginAsync(email, password)).StatusCode);
    }

    [Fact]
    public async Task Login_WithValidCredentials_ReturnsBearerTokens()
    {
        var (_, tokens) = await _client.CreateSignedInUserAsync();

        Assert.Equal("Bearer", tokens.TokenType);
        Assert.False(string.IsNullOrWhiteSpace(tokens.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(tokens.RefreshToken));
        Assert.True(tokens.ExpiresIn > 0);
    }

    [Fact]
    public async Task Login_WithWrongPassword_ReturnsUnauthorized()
    {
        var email = ApiClient.NewEmail();
        (await _client.RegisterAsync(email)).EnsureSuccessStatusCode();

        var response = await _client.LoginAsync(email, "Wrong-Pass-123!");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_WithUnknownEmail_ReturnsUnauthorized()
    {
        var response = await _client.LoginAsync(ApiClient.NewEmail());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_AfterFiveFailures_LocksTheAccount()
    {
        var email = ApiClient.NewEmail();
        (await _client.RegisterAsync(email)).EnsureSuccessStatusCode();

        for (var attempt = 0; attempt < 5; attempt++)
            await _client.LoginAsync(email, "Wrong-Pass-123!");

        // Even the correct password is refused while the account is locked.
        var response = await _client.LoginAsync(email);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>();
        Assert.Equal("LockedOut", problem?.Detail);
    }

    [Fact]
    public async Task Me_WithoutToken_ReturnsUnauthorized()
    {
        var response = await _client.GetMeAsync(accessToken: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithInvalidToken_ReturnsUnauthorized()
    {
        var response = await _client.GetMeAsync("not-a-real-token");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithToken_ReturnsThatUser()
    {
        var (email, tokens) = await _client.CreateSignedInUserAsync();

        var response = await _client.GetMeAsync(tokens.AccessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.Content.ReadFromJsonAsync<MeResponse>();
        Assert.Equal(email, me?.Email);
        Assert.False(string.IsNullOrWhiteSpace(me?.Id));
    }

    [Fact]
    public async Task Me_ReturnsOnlyTheCallersAccount()
    {
        var (firstEmail, firstTokens) = await _client.CreateSignedInUserAsync();
        var (secondEmail, secondTokens) = await _client.CreateSignedInUserAsync();

        var first = await (await _client.GetMeAsync(firstTokens.AccessToken)).Content.ReadFromJsonAsync<MeResponse>();
        var second = await (await _client.GetMeAsync(secondTokens.AccessToken)).Content.ReadFromJsonAsync<MeResponse>();

        Assert.Equal(firstEmail, first?.Email);
        Assert.Equal(secondEmail, second?.Email);
        Assert.NotEqual(first?.Id, second?.Id);
    }

    [Fact]
    public async Task Refresh_WithValidToken_ReturnsWorkingAccessToken()
    {
        var (email, tokens) = await _client.CreateSignedInUserAsync();

        var response = await _client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = tokens.RefreshToken });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var refreshed = await response.Content.ReadFromJsonAsync<TokenResponse>();
        var me = await (await _client.GetMeAsync(refreshed!.AccessToken)).Content.ReadFromJsonAsync<MeResponse>();
        Assert.Equal(email, me?.Email);
    }

    [Fact]
    public async Task Refresh_WithInvalidToken_ReturnsUnauthorized()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = "not-a-real-token" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_WithAccessToken_IsRejected()
    {
        var (_, tokens) = await _client.CreateSignedInUserAsync();

        var response = await _client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = tokens.AccessToken });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}

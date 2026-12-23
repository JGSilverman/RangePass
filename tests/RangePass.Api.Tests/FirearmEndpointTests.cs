using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using RangePass.Api.Data;
using RangePass.Api.Firearms;
using RangePass.Api.Security;

namespace RangePass.Api.Tests;

public sealed class FirearmEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Firearms = "/api/v1/firearms";

    private readonly HttpClient _client = factory.CreateClient();

    private static readonly object Glock = new { make = "Glock", model = "19 Gen 5", serialNumber = "ABC123", nickname = "Carry 19" };

    // ---- Create and list ----

    [Fact]
    public async Task Create_ReturnsCreatedFirearm_WithLocation()
    {
        var token = await SignInAsync();

        var response = await SendAsync(HttpMethod.Post, Firearms, token, Glock);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<FirearmResponse>();
        Assert.Equal("Glock", created!.Make);
        Assert.Equal("ABC123", created.SerialNumber);
        Assert.Equal($"{Firearms}/{created.Id}", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Create_WithOnlyMakeAndModel_StoresNullOptionalFields()
    {
        var token = await SignInAsync();

        var response = await SendAsync(HttpMethod.Post, Firearms, token,
            new { make = "  Sig Sauer ", model = "P365", serialNumber = "   ", nickname = "" });

        var created = await response.Content.ReadFromJsonAsync<FirearmResponse>();
        Assert.Equal("Sig Sauer", created!.Make);
        Assert.Null(created.SerialNumber);
        Assert.Null(created.Nickname);
    }

    [Theory]
    [InlineData(null, "19", "Make")]
    [InlineData("Glock", "  ", "Model")]
    public async Task Create_WithoutRequiredField_ReturnsValidationProblem(string? make, string? model, string field)
    {
        var token = await SignInAsync();

        var response = await SendAsync(HttpMethod.Post, Firearms, token, new { make, model });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>();
        Assert.True(problem!.Errors!.ContainsKey(field));
    }

    [Fact]
    public async Task Create_WithTooLongSerialNumber_ReturnsValidationProblem()
    {
        var token = await SignInAsync();

        var response = await SendAsync(HttpMethod.Post, Firearms, token,
            new { make = "Glock", model = "19", serialNumber = new string('X', UserFirearm.SerialNumberMaxLength + 1) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>();
        Assert.True(problem!.Errors!.ContainsKey("SerialNumber"));
    }

    [Fact]
    public async Task List_ReturnsOnlyTheCallersFirearms()
    {
        var ownerToken = await SignInAsync();
        var otherToken = await SignInAsync();
        await CreateFirearmAsync(ownerToken);
        await CreateFirearmAsync(ownerToken);
        await CreateFirearmAsync(otherToken);

        var response = await SendAsync(HttpMethod.Get, Firearms, ownerToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = await response.Content.ReadFromJsonAsync<List<FirearmResponse>>();
        Assert.Equal(2, list!.Count);
    }

    // ---- Owner access ----

    [Fact]
    public async Task Owner_CanGetUpdateAndDelete()
    {
        var token = await SignInAsync();
        var firearm = await CreateFirearmAsync(token);

        var get = await SendAsync(HttpMethod.Get, $"{Firearms}/{firearm.Id}", token);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);

        var update = await SendAsync(HttpMethod.Put, $"{Firearms}/{firearm.Id}", token,
            new { make = "Glock", model = "19X", nickname = "Range gun" });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = await update.Content.ReadFromJsonAsync<FirearmResponse>();
        Assert.Equal("19X", updated!.Model);
        Assert.Equal("Range gun", updated.Nickname);
        Assert.Null(updated.SerialNumber);

        var delete = await SendAsync(HttpMethod.Delete, $"{Firearms}/{firearm.Id}", token);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        var afterDelete = await SendAsync(HttpMethod.Get, $"{Firearms}/{firearm.Id}", token);
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Fact]
    public async Task Update_WithInvalidBody_ReturnsValidationProblem_AndChangesNothing()
    {
        var token = await SignInAsync();
        var firearm = await CreateFirearmAsync(token);

        var response = await SendAsync(HttpMethod.Put, $"{Firearms}/{firearm.Id}", token, new { make = "", model = "19" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var unchanged = await (await SendAsync(HttpMethod.Get, $"{Firearms}/{firearm.Id}", token))
            .Content.ReadFromJsonAsync<FirearmResponse>();
        Assert.Equal("Glock", unchanged!.Make);
    }

    [Fact]
    public async Task UnknownFirearm_ReturnsNotFound()
    {
        var token = await SignInAsync();
        var url = $"{Firearms}/{Guid.NewGuid()}";

        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, url, token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Put, url, token, Glock)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Delete, url, token)).StatusCode);
    }

    // ---- Other users ----

    [Fact]
    public async Task OtherUser_CannotGetUpdateOrDelete()
    {
        var ownerToken = await SignInAsync();
        var otherToken = await SignInAsync();
        var firearm = await CreateFirearmAsync(ownerToken);
        var url = $"{Firearms}/{firearm.Id}";

        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, url, otherToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Put, url, otherToken,
            new { make = "Stolen", model = "Edit" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Delete, url, otherToken)).StatusCode);

        var stillThere = await (await SendAsync(HttpMethod.Get, url, ownerToken)).Content.ReadFromJsonAsync<FirearmResponse>();
        Assert.Equal("Glock", stillThere!.Make);
    }

    // ---- Admins ----

    [Fact]
    public async Task Admin_CanGetUpdateAndDeleteAnotherUsersFirearm()
    {
        var ownerToken = await SignInAsync();
        var (adminEmail, adminToken) = await SignInWithEmailAsync();
        await MakeAdminAsync(adminEmail);
        var firearm = await CreateFirearmAsync(ownerToken);
        var url = $"{Firearms}/{firearm.Id}";

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, url, adminToken)).StatusCode);

        var update = await SendAsync(HttpMethod.Put, url, adminToken, new { make = "Glock", model = "45" });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        // The admin's edit doesn't change who owns the firearm.
        var ownerView = await SendAsync(HttpMethod.Get, url, ownerToken);
        Assert.Equal("45", (await ownerView.Content.ReadFromJsonAsync<FirearmResponse>())!.Model);

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(HttpMethod.Delete, url, adminToken)).StatusCode);
    }

    [Fact]
    public async Task Admin_ListWithoutUserId_ShowsOnlyTheirOwnFirearms()
    {
        var ownerToken = await SignInAsync();
        var (adminEmail, adminToken) = await SignInWithEmailAsync();
        await MakeAdminAsync(adminEmail);
        await CreateFirearmAsync(ownerToken);

        var list = await (await SendAsync(HttpMethod.Get, Firearms, adminToken))
            .Content.ReadFromJsonAsync<List<FirearmResponse>>();

        Assert.Empty(list!);
    }

    [Fact]
    public async Task Admin_CanListAnotherUsersFirearms()
    {
        var (ownerEmail, ownerToken) = await SignInWithEmailAsync();
        var (adminEmail, adminToken) = await SignInWithEmailAsync();
        await MakeAdminAsync(adminEmail);
        await CreateFirearmAsync(ownerToken);
        await CreateFirearmAsync(ownerToken);
        var ownerId = await GetUserIdAsync(ownerEmail);

        var response = await SendAsync(HttpMethod.Get, $"{Firearms}?userId={ownerId}", adminToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, (await response.Content.ReadFromJsonAsync<List<FirearmResponse>>())!.Count);
    }

    [Fact]
    public async Task Admin_CanCreateAFirearmForAnotherUser()
    {
        var (ownerEmail, ownerToken) = await SignInWithEmailAsync();
        var (adminEmail, adminToken) = await SignInWithEmailAsync();
        await MakeAdminAsync(adminEmail);
        var ownerId = await GetUserIdAsync(ownerEmail);

        var response = await SendAsync(HttpMethod.Post, $"{Firearms}?userId={ownerId}", adminToken, Glock);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var ownerList = await (await SendAsync(HttpMethod.Get, Firearms, ownerToken))
            .Content.ReadFromJsonAsync<List<FirearmResponse>>();
        Assert.Single(ownerList!);
        var adminList = await (await SendAsync(HttpMethod.Get, Firearms, adminToken))
            .Content.ReadFromJsonAsync<List<FirearmResponse>>();
        Assert.Empty(adminList!);
    }

    [Fact]
    public async Task Admin_ListOrCreateForUnknownUser_ReturnsNotFound()
    {
        var (adminEmail, adminToken) = await SignInWithEmailAsync();
        await MakeAdminAsync(adminEmail);
        var unknown = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.NotFound,
            (await SendAsync(HttpMethod.Get, $"{Firearms}?userId={unknown}", adminToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await SendAsync(HttpMethod.Post, $"{Firearms}?userId={unknown}", adminToken, Glock)).StatusCode);
    }

    [Fact]
    public async Task GeneralUser_ListOrCreateForAnotherUser_IsForbidden()
    {
        var (ownerEmail, ownerToken) = await SignInWithEmailAsync();
        var otherToken = await SignInAsync();
        await CreateFirearmAsync(ownerToken);
        var ownerId = await GetUserIdAsync(ownerEmail);

        var list = await SendAsync(HttpMethod.Get, $"{Firearms}?userId={ownerId}", otherToken);
        var create = await SendAsync(HttpMethod.Post, $"{Firearms}?userId={ownerId}", otherToken, Glock);

        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        var ownerList = await (await SendAsync(HttpMethod.Get, Firearms, ownerToken))
            .Content.ReadFromJsonAsync<List<FirearmResponse>>();
        Assert.Single(ownerList!);
    }

    [Fact]
    public async Task GeneralUser_PassingTheirOwnUserId_Works()
    {
        var (email, token) = await SignInWithEmailAsync();
        var userId = await GetUserIdAsync(email);

        Assert.Equal(HttpStatusCode.Created,
            (await SendAsync(HttpMethod.Post, $"{Firearms}?userId={userId}", token, Glock)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(HttpMethod.Get, $"{Firearms}?userId={userId}", token)).StatusCode);
    }

    [Fact]
    public async Task RemovingAdminRole_TakesEffectWithoutSigningInAgain()
    {
        var ownerToken = await SignInAsync();
        var (adminEmail, adminToken) = await SignInWithEmailAsync();
        await MakeAdminAsync(adminEmail);
        var firearm = await CreateFirearmAsync(ownerToken);
        var url = $"{Firearms}/{firearm.Id}";
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, url, adminToken)).StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var admin = await users.FindByEmailAsync(adminEmail);
            (await users.RemoveFromRoleAsync(admin!, RoleNames.Admin)).ThrowIfFailed();
        }

        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, url, adminToken)).StatusCode);
    }

    // ---- Authentication ----

    [Fact]
    public async Task EveryEndpoint_RequiresSignIn()
    {
        var id = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, Firearms, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Post, Firearms, null, Glock)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, $"{Firearms}/{id}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Put, $"{Firearms}/{id}", null, Glock)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Delete, $"{Firearms}/{id}", null)).StatusCode);
    }

    [Fact]
    public void GetUserId_ReadsTheNameIdentifierClaim()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "user-123")], "Test"));

        Assert.Equal("user-123", principal.GetUserId());
        Assert.Throws<InvalidOperationException>(() => new ClaimsPrincipal(new ClaimsIdentity()).GetUserId());
    }

    // ---- Helpers ----

    private async Task<string> SignInAsync() => (await SignInWithEmailAsync()).Token;

    private async Task<(string Email, string Token)> SignInWithEmailAsync()
    {
        var (email, tokens) = await _client.CreateSignedInUserAsync();
        return (email, tokens.AccessToken);
    }

    private async Task<FirearmResponse> CreateFirearmAsync(string token)
    {
        var response = await SendAsync(HttpMethod.Post, Firearms, token, Glock);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<FirearmResponse>())!;
    }

    private async Task<string> GetUserIdAsync(string email)
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return (await users.FindByEmailAsync(email))!.Id;
    }

    private async Task MakeAdminAsync(string email)
    {
        using var scope = factory.Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        if (!await roles.RoleExistsAsync(RoleNames.Admin))
            (await roles.CreateAsync(new IdentityRole(RoleNames.Admin))).ThrowIfFailed();

        var user = await users.FindByEmailAsync(email);
        (await users.AddToRoleAsync(user!, RoleNames.Admin)).ThrowIfFailed();
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string? token, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return _client.SendAsync(request);
    }
}

internal static class IdentityResultExtensions
{
    public static void ThrowIfFailed(this IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
    }
}

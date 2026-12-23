using System.Net;

namespace RangePass.Api.Tests;

public sealed class RateLimitTests(RateLimitedApiFactory factory) : IClassFixture<RateLimitedApiFactory>
{
    [Fact]
    public async Task AuthEndpoints_OverTheLimit_ReturnTooManyRequests()
    {
        var client = factory.CreateClient();
        var email = ApiClient.NewEmail();

        for (var attempt = 0; attempt < RateLimitedApiFactory.Limit; attempt++)
            Assert.NotEqual(HttpStatusCode.TooManyRequests, (await client.LoginAsync(email)).StatusCode);

        var response = await client.LoginAsync(email);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
    }

    [Fact]
    public async Task NonAuthEndpoints_AreNotRateLimited()
    {
        var client = factory.CreateClient();

        for (var attempt = 0; attempt < RateLimitedApiFactory.Limit * 3; attempt++)
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/health")).StatusCode);
    }
}

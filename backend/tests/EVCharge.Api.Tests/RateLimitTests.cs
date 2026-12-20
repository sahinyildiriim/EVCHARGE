using System.Net;
using EVCharge.Api.Tests.Infrastructure;

namespace EVCharge.Api.Tests;

/// <summary>An API whose auth endpoints allow only three requests a minute.</summary>
public sealed class StrictRateLimitApiFactory : ApiFactory
{
    protected override int AuthPermitsPerMinute => 3;
}

public sealed class RateLimitTests(StrictRateLimitApiFactory factory) : IClassFixture<StrictRateLimitApiFactory>
{
    [Fact]
    public async Task Auth_endpoints_refuse_requests_beyond_the_limit()
    {
        var client = factory.CreateClient();

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            var allowed = await client.LoginAsync(ApiClient.NewEmail(), "yanlis-sifre");
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        await (await client.LoginAsync(ApiClient.NewEmail(), "yanlis-sifre"))
            .ProblemAsync(HttpStatusCode.TooManyRequests, "too_many_requests");

        // Endpoints outside the auth policy are not affected.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
    }
}

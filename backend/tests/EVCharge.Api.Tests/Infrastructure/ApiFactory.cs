using System.Collections.Concurrent;
using System.Security.Cryptography;
using EVCharge.Core.Common;
using EVCharge.Infrastructure.Stations.OpenChargeMap;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace EVCharge.Api.Tests.Infrastructure;

/// <summary>
/// Hosts the API against a throwaway PostgreSQL in Docker. One container serves every test in
/// the collection; tests stay independent by using their own e-mail addresses.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public const string AdminEmail = "admin@evcharge.test";
    public const string AdminPassword = "admin-sifresi-123";

    public CapturingEmailSender Emails { get; } = new();

    /// <summary>Stands in for api.openchargemap.io; tests set the JSON it answers with.</summary>
    public FakeOpenChargeMap OpenChargeMap { get; } = new();

    /// <summary>Requests per minute allowed on the auth endpoints; high, so tests do not trip it.</summary>
    protected virtual int AuthPermitsPerMinute => 10_000;

    public async Task InitializeAsync() => await _database.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // "Testing" keeps the developer's user-secrets and appsettings.Development.json out.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", _database.GetConnectionString());
        builder.UseSetting("Jwt:SigningKey", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("RateLimiting:AuthPermitsPerMinute", AuthPermitsPerMinute.ToString());
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("OpenChargeMap:ApiKey", FakeOpenChargeMap.ApiKey);
        builder.UseSetting("OpenChargeMap:MaxResults", "100");
        // Tests run the housekeeping themselves, at the moment they choose.
        builder.UseSetting("Booking:RunHousekeeping", "false");
        // Most session tests start walk-ins; the rule that needs a booking has its own test.
        builder.UseSetting("Booking:AllowWalkIn", "true");

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IEmailSender>(Emails);
            services.AddHttpClient<OpenChargeMapClient>().ConfigurePrimaryHttpMessageHandler(() => OpenChargeMap);
        });
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}

/// <summary>Keeps e-mails instead of sending them, so tests can read the codes in them.</summary>
public sealed class CapturingEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<(string To, string Subject, string Body)> _sent = new();

    public Task SendAsync(string to, string subject, string body, CancellationToken ct)
    {
        _sent.Enqueue((to, subject, body));
        return Task.CompletedTask;
    }

    public IReadOnlyList<(string To, string Subject, string Body)> SentTo(string to) =>
        _sent.Where(m => string.Equals(m.To, to, StringComparison.OrdinalIgnoreCase)).ToList();
}

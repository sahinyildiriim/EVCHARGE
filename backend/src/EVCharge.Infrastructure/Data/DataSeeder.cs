using EVCharge.Core.Auth;
using EVCharge.Core.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EVCharge.Infrastructure.Data;

/// <summary>Brings the database up to date and adds the rows every installation needs.</summary>
public static class DataSeeder
{
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var config = provider.GetRequiredService<IConfiguration>();
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DataSeeder));

        if (config.GetValue("Database:MigrateOnStartup", false))
        {
            await provider.GetRequiredService<AppDbContext>().Database.MigrateAsync(ct);
        }

        var roles = provider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var role in Roles.All)
        {
            if (!await roles.RoleExistsAsync(role))
            {
                await roles.CreateAsync(new IdentityRole<Guid>(role));
            }
        }

        await SeedAdminAsync(provider, config, logger);
        await SeedCampaignsAsync(provider, ct);
    }

    /// <summary>
    /// The campaign the app shows out of the box. Added once; later changes made through the
    /// admin API are kept, and a deleted code is not brought back while another row has it.
    /// </summary>
    private static async Task SeedCampaignsAsync(IServiceProvider provider, CancellationToken ct)
    {
        var db = provider.GetRequiredService<AppDbContext>();
        if (await db.Campaigns.AnyAsync(c => c.Code == "YESIL15", ct))
        {
            return;
        }

        db.Campaigns.Add(new Campaign
        {
            Code = "YESIL15",
            Title = "Yeşil istasyonlarda %15 indirim",
            Description = "Yeşil enerji ile şarj eden istasyonlarda tüm DC şarjlarda geçerli. Şarj başına en fazla 100 ₺.",
            DiscountPercent = 15,
            MaxDiscountAmount = 100m,
            GreenStationsOnly = true,
            Current = CurrentType.DC,
            // 31 January 2027, end of the day in Istanbul. Stored in UTC, as PostgreSQL's timestamptz requires.
            EndsAt = new DateTimeOffset(2027, 1, 31, 23, 59, 59, TimeSpan.FromHours(3)).ToUniversalTime(),
            CreatedAt = provider.GetRequiredService<TimeProvider>().GetUtcNow(),
        });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Creates the first admin from <c>Seed:AdminEmail</c> and <c>Seed:AdminPassword</c> (kept in
    /// user-secrets, never in appsettings) when no account has that e-mail yet.
    /// </summary>
    private static async Task SeedAdminAsync(IServiceProvider provider, IConfiguration config, ILogger logger)
    {
        var email = config["Seed:AdminEmail"];
        var password = config["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        var users = provider.GetRequiredService<UserManager<AppUser>>();
        if (await users.FindByEmailAsync(email) is not null)
        {
            return;
        }

        var clock = provider.GetRequiredService<TimeProvider>();
        var admin = new AppUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = "EVCharge Yönetici",
            CreatedAt = clock.GetUtcNow(),
            TermsAcceptedAt = clock.GetUtcNow(),
        };

        var created = await users.CreateAsync(admin, password);
        if (!created.Succeeded)
        {
            logger.LogError("Could not create the seed admin: {Errors}",
                string.Join(", ", created.Errors.Select(e => e.Description)));
            return;
        }

        await users.AddToRolesAsync(admin, [Roles.Admin, Roles.Driver]);
        logger.LogInformation("Created the seed admin account");
    }
}

using EVCharge.Core.Accounts;
using EVCharge.Core.Auth;
using EVCharge.Core.Bookings;
using EVCharge.Core.Campaigns;
using EVCharge.Core.Common;
using EVCharge.Core.Entities;
using EVCharge.Core.Payments;
using EVCharge.Core.Stations;
using EVCharge.Core.Vehicles;
using EVCharge.Infrastructure.Accounts;
using EVCharge.Infrastructure.Auth;
using EVCharge.Infrastructure.Bookings;
using EVCharge.Infrastructure.Campaigns;
using EVCharge.Infrastructure.Data;
using EVCharge.Infrastructure.Email;
using EVCharge.Infrastructure.Payments;
using EVCharge.Infrastructure.Payments.Iyzico;
using EVCharge.Infrastructure.Stations;
using EVCharge.Infrastructure.Stations.OpenChargeMap;
using EVCharge.Infrastructure.Vehicles;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EVCharge.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var connectionString = config.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:Default is missing. Set it with 'dotnet user-secrets' (see backend/README.md).");
        }

        services.AddDbContext<AppDbContext>(options => options
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention());

        services.TryAddSingletonTimeProvider();

        services
            .AddIdentityCore<AppUser>(options =>
            {
                // Same rule as the mobile app: at least 8 characters, no composition rules.
                options.Password.RequiredLength = PasswordRules.MinLength;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredUniqueChars = 1;

                options.User.RequireUniqueEmail = true;
                // The user name is the e-mail, which may contain any character.
                options.User.AllowedUserNameCharacters = string.Empty;

                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);

                // Reset codes are 6 digits, typed from the e-mail into the app.
                options.Tokens.PasswordResetTokenProvider = TokenOptions.DefaultEmailProvider;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddErrorDescriber<TurkishIdentityErrorDescriber>()
            .AddDefaultTokenProviders();

        services.AddOptions<JwtOptions>()
            .Bind(config.GetSection(JwtOptions.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<TokenService>();
        services.AddScoped<SessionService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddSingleton<IEmailSender, LoggingEmailSender>();

        services.AddScoped<IStationService, StationService>();
        services.AddScoped<IVehicleService, VehicleService>();

        services.Configure<PricingOptions>(config.GetSection(PricingOptions.Section));
        services.Configure<OpenChargeMapOptions>(config.GetSection(OpenChargeMapOptions.Section));
        services.AddHttpClient<OpenChargeMapClient>((provider, http) =>
        {
            var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<OpenChargeMapOptions>>().Value;
            http.BaseAddress = new Uri(options.BaseUrl);
            http.Timeout = TimeSpan.FromSeconds(100);
            // A generic client name: nothing about the developer or the user goes out.
            http.DefaultRequestHeaders.UserAgent.ParseAdd("EVCharge/1.0");
        });
        services.AddScoped<IStationImporter, OpenChargeMapImporter>();

        // Payments:Provider picks who takes the money: "Iyzico", or "Fake" (no money moves).
        var paymentProvider = config["Payments:Provider"] ?? "Fake";
        if (string.Equals(paymentProvider, "Iyzico", StringComparison.OrdinalIgnoreCase))
        {
            services.AddOptions<IyzicoOptions>()
                .Bind(config.GetSection(IyzicoOptions.Section))
                .Validate(o => o.IsConfigured,
                    "Iyzico:ApiKey and Iyzico:SecretKey are missing. Set them with 'dotnet user-secrets' (see backend/README.md).")
                .ValidateOnStart();
            services.AddHttpClient<IPaymentProvider, IyzicoPaymentProvider>((provider, http) =>
            {
                var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<IyzicoOptions>>().Value;
                http.BaseAddress = new Uri(options.BaseUrl.EndsWith('/') ? options.BaseUrl : options.BaseUrl + "/");
                http.Timeout = TimeSpan.FromSeconds(60);
            });
            services.AddScoped<IyzicoSandboxCheck>();
        }
        else if (string.Equals(paymentProvider, "Fake", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IPaymentProvider, FakePaymentProvider>();
        }
        else
        {
            throw new InvalidOperationException($"Payments:Provider must be 'Iyzico' or 'Fake', not '{paymentProvider}'.");
        }

        services.AddScoped<PaymentRecorder>();
        services.AddScoped<IPaymentCardService, PaymentCardService>();
        services.AddScoped<IPaymentHistoryService, PaymentHistoryService>();

        services.Configure<BookingOptions>(config.GetSection(BookingOptions.Section));
        services.AddScoped<IAppointmentService, AppointmentService>();
        services.AddScoped<ChargingSessionService>();
        services.AddScoped<IChargingSessionService>(sp => sp.GetRequiredService<ChargingSessionService>());
        services.AddScoped<IBookingHousekeeping, BookingHousekeeping>();
        services.AddScoped<ICampaignService, CampaignService>();
        services.AddScoped<IAdminCampaignService, AdminCampaignService>();
        services.AddScoped<IRfidCardService, RfidCardService>();
        services.AddScoped<ISupportRequestService, SupportRequestService>();
        services.AddScoped<IBillingProfileService, BillingProfileService>();
        services.AddScoped<IStatisticsService, StatisticsService>();

        if (config.GetValue(BookingOptions.Section + ":" + nameof(BookingOptions.RunHousekeeping), true))
        {
            services.AddHostedService<BookingHousekeepingWorker>();
        }

        return services;
    }

    private static void TryAddSingletonTimeProvider(this IServiceCollection services)
    {
        if (services.All(d => d.ServiceType != typeof(TimeProvider)))
        {
            services.AddSingleton(TimeProvider.System);
        }
    }
}

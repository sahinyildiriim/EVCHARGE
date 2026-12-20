using EVCharge.Core.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EVCharge.Infrastructure.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Operator> Operators => Set<Operator>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Station> Stations => Set<Station>();
    public DbSet<Connector> Connectors => Set<Connector>();
    public DbSet<FavoriteStation> FavoriteStations => Set<FavoriteStation>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<ChargingSession> ChargingSessions => Set<ChargingSession>();
    public DbSet<PaymentCard> PaymentCards => Set<PaymentCard>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<DriverCampaign> DriverCampaigns => Set<DriverCampaign>();
    public DbSet<RfidCard> RfidCards => Set<RfidCard>();
    public DbSet<SupportRequest> SupportRequests => Set<SupportRequest>();
    public DbSet<BillingProfile> BillingProfiles => Set<BillingProfile>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Plain table names instead of Identity's AspNet* ones; snake_case comes from the
        // naming convention set up in AddInfrastructure.
        builder.Entity<AppUser>().ToTable("users");
        builder.Entity<IdentityRole<Guid>>().ToTable("roles");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("user_roles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims");

        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        // Enums are stored by name, so the database stays readable and reordering is safe.
        configuration.Properties<Enum>().HaveConversion<string>().HaveMaxLength(32);
    }
}

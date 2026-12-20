using EVCharge.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EVCharge.Infrastructure.Data.Configurations;

internal sealed class StationConfiguration : IEntityTypeConfiguration<Station>
{
    public void Configure(EntityTypeBuilder<Station> station)
    {
        station.Property(s => s.Name).HasMaxLength(200).IsRequired();
        station.Property(s => s.Address).HasMaxLength(400).IsRequired();
        station.Property(s => s.City).HasMaxLength(100);
        station.Property(s => s.NetworkName).HasMaxLength(150);
        station.Property(s => s.ExternalId).HasMaxLength(64);
        station.Property(s => s.DataProvider).HasMaxLength(200);
        station.Property(s => s.DataLicense).HasMaxLength(200);

        // Nearby and map-area searches start from a latitude/longitude box.
        station.HasIndex(s => new { s.Latitude, s.Longitude });

        // One row per station at its source, so a re-import updates instead of duplicating.
        station.HasIndex(s => new { s.Source, s.ExternalId })
            .IsUnique()
            .HasFilter("external_id IS NOT NULL");

        station.HasOne(s => s.Operator)
            .WithMany()
            .HasForeignKey(s => s.OperatorId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class ConnectorConfiguration : IEntityTypeConfiguration<Connector>
{
    public void Configure(EntityTypeBuilder<Connector> connector)
    {
        connector.Property(c => c.PowerKw).HasPrecision(6, 1);
        connector.Property(c => c.PricePerKwh).HasPrecision(8, 2);
        connector.Property(c => c.ExternalId).HasMaxLength(64);

        // Restrict, not cascade: appointments and sessions will point at connectors.
        connector.HasOne(c => c.Station)
            .WithMany(s => s.Connectors)
            .HasForeignKey(c => c.StationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class FavoriteStationConfiguration : IEntityTypeConfiguration<FavoriteStation>
{
    public void Configure(EntityTypeBuilder<FavoriteStation> favorite)
    {
        favorite.HasKey(f => new { f.UserId, f.StationId });

        favorite.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(f => f.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        favorite.HasOne(f => f.Station)
            .WithMany(s => s.Favorites)
            .HasForeignKey(f => f.StationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class VehicleConfiguration : IEntityTypeConfiguration<Vehicle>
{
    public void Configure(EntityTypeBuilder<Vehicle> vehicle)
    {
        vehicle.Property(v => v.Name).HasMaxLength(60).IsRequired();
        vehicle.Property(v => v.BatteryKwh).HasPrecision(6, 1);
        vehicle.Property(v => v.MaxAcKw).HasPrecision(6, 1);
        vehicle.Property(v => v.MaxDcKw).HasPrecision(6, 1);

        // A text[] column such as {type2,ccs2}, readable in the database.
        vehicle.PrimitiveCollection(v => v.ConnectorTypes)
            .ElementType(element => element.HasConversion<string>());

        // At most one default vehicle per driver, enforced by the database.
        vehicle.HasIndex(v => v.UserId, "ix_vehicles_user_id_default")
            .HasDatabaseName("ix_vehicles_user_id_default")
            .IsUnique()
            .HasFilter("is_default");
        vehicle.HasIndex(v => v.UserId, "ix_vehicles_user_id").HasDatabaseName("ix_vehicles_user_id");

        vehicle.HasOne(v => v.User)
            .WithMany()
            .HasForeignKey(v => v.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

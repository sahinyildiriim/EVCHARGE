using EVCharge.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EVCharge.Infrastructure.Data.Configurations;

internal sealed class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
{
    /// <summary>
    /// Added by hand in the migration (EF Core cannot express it): no two confirmed appointments
    /// on one connector may overlap, enforced by PostgreSQL even for simultaneous requests.
    /// </summary>
    public const string OverlapConstraint = "ex_appointments_connector_overlap";

    public void Configure(EntityTypeBuilder<Appointment> appointment)
    {
        appointment.Property(a => a.VehicleName).HasMaxLength(60).IsRequired();
        appointment.Property(a => a.ReservationFee).HasPrecision(10, 2);

        appointment.HasIndex(a => new { a.UserId, a.StartsAt });
        appointment.HasIndex(a => new { a.ConnectorId, a.StartsAt });
        appointment.HasIndex(a => new { a.Status, a.StartsAt });

        appointment.HasOne<AppUser>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
        appointment.HasOne(a => a.Station).WithMany().HasForeignKey(a => a.StationId).OnDelete(DeleteBehavior.Restrict);
        appointment.HasOne(a => a.Connector).WithMany().HasForeignKey(a => a.ConnectorId).OnDelete(DeleteBehavior.Restrict);
        appointment.HasOne<Vehicle>().WithMany().HasForeignKey(a => a.VehicleId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class ChargingSessionConfiguration : IEntityTypeConfiguration<ChargingSession>
{
    public void Configure(EntityTypeBuilder<ChargingSession> session)
    {
        session.Property(s => s.VehicleName).HasMaxLength(60).IsRequired();
        session.Property(s => s.PowerKw).HasPrecision(6, 1);
        session.Property(s => s.MaxEnergyKwh).HasPrecision(8, 3);
        session.Property(s => s.PricePerKwh).HasPrecision(8, 2);
        session.Property(s => s.EnergyKwh).HasPrecision(8, 3);
        session.Property(s => s.Amount).HasPrecision(10, 2);
        session.Property(s => s.GrossAmount).HasPrecision(10, 2);
        session.Property(s => s.DiscountAmount).HasPrecision(10, 2);
        session.Property(s => s.CampaignCode).HasMaxLength(32);
        session.Property(s => s.HoldReference).HasMaxLength(200);
        session.Property(s => s.HoldAmount).HasPrecision(10, 2);

        // One car on a socket at a time, and one charge at a time per driver.
        session.HasIndex(s => s.ConnectorId, "ix_charging_sessions_active_connector")
            .HasDatabaseName("ix_charging_sessions_active_connector")
            .IsUnique()
            .HasFilter("status = 'Active'");
        session.HasIndex(s => s.UserId, "ix_charging_sessions_active_user")
            .HasDatabaseName("ix_charging_sessions_active_user")
            .IsUnique()
            .HasFilter("status = 'Active'");
        session.HasIndex(s => new { s.UserId, s.StartedAt }, "ix_charging_sessions_user_started")
            .HasDatabaseName("ix_charging_sessions_user_started");
        session.HasIndex(s => s.AppointmentId).IsUnique().HasFilter("appointment_id IS NOT NULL");

        session.HasOne<AppUser>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        session.HasOne(s => s.Station).WithMany().HasForeignKey(s => s.StationId).OnDelete(DeleteBehavior.Restrict);
        session.HasOne(s => s.Connector).WithMany().HasForeignKey(s => s.ConnectorId).OnDelete(DeleteBehavior.Restrict);
        session.HasOne<Appointment>().WithMany().HasForeignKey(s => s.AppointmentId).OnDelete(DeleteBehavior.SetNull);
        session.HasOne<Vehicle>().WithMany().HasForeignKey(s => s.VehicleId).OnDelete(DeleteBehavior.SetNull);
        session.HasOne<PaymentCard>().WithMany().HasForeignKey(s => s.CardId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class PaymentCardConfiguration : IEntityTypeConfiguration<PaymentCard>
{
    public void Configure(EntityTypeBuilder<PaymentCard> card)
    {
        card.Property(c => c.Holder).HasMaxLength(60).IsRequired();
        card.Property(c => c.Last4).HasMaxLength(4).IsFixedLength().IsRequired();
        card.Property(c => c.ProviderToken).HasMaxLength(200).IsRequired();
        card.Property(c => c.ProviderCustomerKey).HasMaxLength(200);

        card.HasIndex(c => c.UserId, "ix_payment_cards_user_default")
            .HasDatabaseName("ix_payment_cards_user_default")
            .IsUnique()
            .HasFilter("is_default");
        card.HasIndex(c => c.UserId, "ix_payment_cards_user_id").HasDatabaseName("ix_payment_cards_user_id");

        card.HasOne<AppUser>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> payment)
    {
        payment.Property(p => p.Amount).HasPrecision(10, 2);
        payment.Property(p => p.DiscountAmount).HasPrecision(10, 2);
        payment.Property(p => p.CampaignCode).HasMaxLength(32);
        payment.Property(p => p.Currency).HasMaxLength(3).IsFixedLength();
        payment.Property(p => p.Description).HasMaxLength(250);
        payment.Property(p => p.CardLast4).HasMaxLength(4).IsFixedLength();
        payment.Property(p => p.Provider).HasMaxLength(40);
        payment.Property(p => p.ProviderReference).HasMaxLength(200);
        payment.Property(p => p.FailureReason).HasMaxLength(250);

        payment.HasIndex(p => new { p.UserId, p.CreatedAt });

        // A session is paid for once, however many times the driver retries.
        payment.HasIndex(p => p.SessionId, "ix_payments_session_succeeded")
            .HasDatabaseName("ix_payments_session_succeeded")
            .IsUnique()
            .HasFilter("session_id IS NOT NULL AND status = 'Succeeded'");
        payment.HasIndex(p => p.AppointmentId);

        // Financial records outlive the account, the card and the booking.
        payment.HasOne<AppUser>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.SetNull);
        payment.HasOne<PaymentCard>().WithMany().HasForeignKey(p => p.CardId).OnDelete(DeleteBehavior.SetNull);
        payment.HasOne<Appointment>().WithMany().HasForeignKey(p => p.AppointmentId).OnDelete(DeleteBehavior.SetNull);
        payment.HasOne<ChargingSession>().WithMany().HasForeignKey(p => p.SessionId).OnDelete(DeleteBehavior.SetNull);
    }
}

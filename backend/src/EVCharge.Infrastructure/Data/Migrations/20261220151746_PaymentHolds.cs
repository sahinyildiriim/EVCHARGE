using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EVCharge.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class PaymentHolds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "provider_customer_key",
                table: "payment_cards",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "hold_amount",
                table: "charging_sessions",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "hold_reference",
                table: "charging_sessions",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "hold_status",
                table: "charging_sessions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "None"); // existing sessions had no hold
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "provider_customer_key",
                table: "payment_cards");

            migrationBuilder.DropColumn(
                name: "hold_amount",
                table: "charging_sessions");

            migrationBuilder.DropColumn(
                name: "hold_reference",
                table: "charging_sessions");

            migrationBuilder.DropColumn(
                name: "hold_status",
                table: "charging_sessions");
        }
    }
}

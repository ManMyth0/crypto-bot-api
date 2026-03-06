using crypto_bot_api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace crypto_bot_api.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260305130000_AddCurrencySpentColumns")]
    public partial class AddCurrencySpentColumns : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "currency_spent",
                schema: "public",
                table: "Position_Records",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "currency_spent",
                schema: "public",
                table: "Opening_Trades",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "currency_spent",
                schema: "public",
                table: "Closing_Trades",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "currency_spent",
                schema: "public",
                table: "Trade_Executions",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 0m);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "currency_spent",
                schema: "public",
                table: "Position_Records");

            migrationBuilder.DropColumn(
                name: "currency_spent",
                schema: "public",
                table: "Opening_Trades");

            migrationBuilder.DropColumn(
                name: "currency_spent",
                schema: "public",
                table: "Closing_Trades");

            migrationBuilder.DropColumn(
                name: "currency_spent",
                schema: "public",
                table: "Trade_Executions");
        }
    }
}

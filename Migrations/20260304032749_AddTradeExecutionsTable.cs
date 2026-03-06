using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace crypto_bot_api.Migrations
{
    /// <inheritdoc />
    public partial class AddTradeExecutionsTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Trade_Executions",
                schema: "public",
                columns: table => new
                {
                    trade_execution_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position_type = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    asset_pair = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    acquired_price = table.Column<decimal>(type: "numeric(18,8)", precision: 18, scale: 8, nullable: false),
                    acquired_quantity = table.Column<decimal>(type: "numeric(18,8)", precision: 18, scale: 8, nullable: false),
                    commission_paid = table.Column<decimal>(type: "numeric(18,8)", precision: 18, scale: 8, nullable: false),
                    trade_time = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Trade_Executions", x => x.trade_execution_id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Trade_Executions",
                schema: "public");
        }
    }
}

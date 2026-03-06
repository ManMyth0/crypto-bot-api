using crypto_bot_api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace crypto_bot_api.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260304041000_RenameTradeExecutionPositionTypeToSide")]
    /// <inheritdoc />
    public partial class RenameTradeExecutionPositionTypeToSide : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "position_type",
                schema: "public",
                table: "Trade_Executions",
                newName: "side");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "side",
                schema: "public",
                table: "Trade_Executions",
                newName: "position_type");
        }
    }
}

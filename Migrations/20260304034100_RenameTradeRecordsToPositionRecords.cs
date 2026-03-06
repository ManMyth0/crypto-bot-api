using crypto_bot_api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace crypto_bot_api.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260304034100_RenameTradeRecordsToPositionRecords")]
    public class RenameTradeRecordsToPositionRecords : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Closing_Trades_Trade_Records_position_uuid",
                schema: "public",
                table: "Closing_Trades");

            migrationBuilder.DropForeignKey(
                name: "FK_Opening_Trades_Trade_Records_position_uuid",
                schema: "public",
                table: "Opening_Trades");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Trade_Records",
                schema: "public",
                table: "Trade_Records");

            migrationBuilder.RenameTable(
                name: "Trade_Records",
                schema: "public",
                newName: "Position_Records",
                newSchema: "public");

            migrationBuilder.RenameIndex(
                name: "IX_Trade_Records_asset_pair_is_position_closed_leftover_quantity",
                schema: "public",
                table: "Position_Records",
                newName: "IX_Position_Records_asset_pair_is_position_closed_leftover_quantity");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Position_Records",
                schema: "public",
                table: "Position_Records",
                column: "position_uuid");

            migrationBuilder.AddForeignKey(
                name: "FK_Closing_Trades_Position_Records_position_uuid",
                schema: "public",
                table: "Closing_Trades",
                column: "position_uuid",
                principalSchema: "public",
                principalTable: "Position_Records",
                principalColumn: "position_uuid",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Opening_Trades_Position_Records_position_uuid",
                schema: "public",
                table: "Opening_Trades",
                column: "position_uuid",
                principalSchema: "public",
                principalTable: "Position_Records",
                principalColumn: "position_uuid",
                onDelete: ReferentialAction.Cascade);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Closing_Trades_Position_Records_position_uuid",
                schema: "public",
                table: "Closing_Trades");

            migrationBuilder.DropForeignKey(
                name: "FK_Opening_Trades_Position_Records_position_uuid",
                schema: "public",
                table: "Opening_Trades");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Position_Records",
                schema: "public",
                table: "Position_Records");

            migrationBuilder.RenameTable(
                name: "Position_Records",
                schema: "public",
                newName: "Trade_Records",
                newSchema: "public");

            migrationBuilder.RenameIndex(
                name: "IX_Position_Records_asset_pair_is_position_closed_leftover_quantity",
                schema: "public",
                table: "Trade_Records",
                newName: "IX_Trade_Records_asset_pair_is_position_closed_leftover_quantity");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Trade_Records",
                schema: "public",
                table: "Trade_Records",
                column: "position_uuid");

            migrationBuilder.AddForeignKey(
                name: "FK_Closing_Trades_Trade_Records_position_uuid",
                schema: "public",
                table: "Closing_Trades",
                column: "position_uuid",
                principalSchema: "public",
                principalTable: "Trade_Records",
                principalColumn: "position_uuid",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Opening_Trades_Trade_Records_position_uuid",
                schema: "public",
                table: "Opening_Trades",
                column: "position_uuid",
                principalSchema: "public",
                principalTable: "Trade_Records",
                principalColumn: "position_uuid",
                onDelete: ReferentialAction.Cascade);
        }
    }
}

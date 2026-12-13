using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RetailPOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OptimizeQueryIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_SourceType_SourceId",
                table: "StockMovements",
                columns: new[] { "SourceType", "SourceId" });

            migrationBuilder.CreateIndex(
                name: "IX_Sales_StoreId_SaleStatus_SoldAt",
                table: "Sales",
                columns: new[] { "StoreId", "SaleStatus", "SoldAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Sales_StoreId_SoldAt",
                table: "Sales",
                columns: new[] { "StoreId", "SoldAt" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryBalances_StoreId_QuantityOnHand",
                table: "InventoryBalances",
                columns: new[] { "StoreId", "QuantityOnHand" });

            migrationBuilder.CreateIndex(
                name: "IX_CashierShifts_StoreId_OpenedAt",
                table: "CashierShifts",
                columns: new[] { "StoreId", "OpenedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_StoreId_ActionCode_OccurredAt",
                table: "AuditLogs",
                columns: new[] { "StoreId", "ActionCode", "OccurredAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockMovements_SourceType_SourceId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_Sales_StoreId_SaleStatus_SoldAt",
                table: "Sales");

            migrationBuilder.DropIndex(
                name: "IX_Sales_StoreId_SoldAt",
                table: "Sales");

            migrationBuilder.DropIndex(
                name: "IX_InventoryBalances_StoreId_QuantityOnHand",
                table: "InventoryBalances");

            migrationBuilder.DropIndex(
                name: "IX_CashierShifts_StoreId_OpenedAt",
                table: "CashierShifts");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_StoreId_ActionCode_OccurredAt",
                table: "AuditLogs");
        }
    }
}

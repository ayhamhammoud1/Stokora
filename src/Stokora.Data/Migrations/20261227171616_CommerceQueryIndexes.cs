using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Stokora.Data.Migrations
{
    /// <inheritdoc />
    public partial class CommerceQueryIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_Day_Id",
                table: "StockMovements",
                columns: new[] { "Day", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_SourceDocumentType_SourceDocumentId_Kind",
                table: "StockMovements",
                columns: new[] { "SourceDocumentType", "SourceDocumentId", "Kind" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturns_CreatedAt",
                table: "SalesReturns",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoices_CreatedAt_Id",
                table: "SalesInvoices",
                columns: new[] { "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_OrderedAt_Id",
                table: "PurchaseOrders",
                columns: new[] { "OrderedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Products_Archived_Name",
                table: "Products",
                columns: new[] { "Archived", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_Day_Id",
                table: "Expenses",
                columns: new[] { "Day", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_Action",
                table: "AuditLogs",
                column: "Action");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_OccurredAt_Id",
                table: "AuditLogs",
                columns: new[] { "OccurredAt", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockMovements_Day_Id",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_SourceDocumentType_SourceDocumentId_Kind",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_SalesReturns_CreatedAt",
                table: "SalesReturns");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoices_CreatedAt_Id",
                table: "SalesInvoices");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseOrders_OrderedAt_Id",
                table: "PurchaseOrders");

            migrationBuilder.DropIndex(
                name: "IX_Products_Archived_Name",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Expenses_Day_Id",
                table: "Expenses");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_Action",
                table: "AuditLogs");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_OccurredAt_Id",
                table: "AuditLogs");
        }
    }
}

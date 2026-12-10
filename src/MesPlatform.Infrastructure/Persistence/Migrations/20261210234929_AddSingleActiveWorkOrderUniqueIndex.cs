using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MesPlatform.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSingleActiveWorkOrderUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "UX_WorkOrders_MachineId_InProgress",
                table: "WorkOrders",
                column: "MachineId",
                unique: true,
                filter: "[Status] = 2 AND [IsDeleted] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_WorkOrders_MachineId_InProgress",
                table: "WorkOrders");
        }
    }
}

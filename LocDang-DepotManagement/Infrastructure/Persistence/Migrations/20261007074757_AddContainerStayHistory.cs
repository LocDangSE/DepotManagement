using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LocDang_DepotManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddContainerStayHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ContainerStays_ContainerId",
                table: "ContainerStays");

            migrationBuilder.CreateIndex(
                name: "UX_ContainerStays_OneOpenStay",
                table: "ContainerStays",
                column: "ContainerId",
                unique: true,
                filter: "[Status] <> N'Released'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_ContainerStays_OneOpenStay",
                table: "ContainerStays");

            migrationBuilder.CreateIndex(
                name: "IX_ContainerStays_ContainerId",
                table: "ContainerStays",
                column: "ContainerId",
                unique: true);
        }
    }
}

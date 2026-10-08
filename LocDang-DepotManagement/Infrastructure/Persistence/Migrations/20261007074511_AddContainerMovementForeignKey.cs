using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LocDang_DepotManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddContainerMovementForeignKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_ContainerMovements_ContainerId",
                table: "ContainerMovements",
                column: "ContainerId");

            migrationBuilder.AddForeignKey(
                name: "FK_ContainerMovements_Containers_ContainerId",
                table: "ContainerMovements",
                column: "ContainerId",
                principalTable: "Containers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ContainerMovements_Containers_ContainerId",
                table: "ContainerMovements");

            migrationBuilder.DropIndex(
                name: "IX_ContainerMovements_ContainerId",
                table: "ContainerMovements");
        }
    }
}

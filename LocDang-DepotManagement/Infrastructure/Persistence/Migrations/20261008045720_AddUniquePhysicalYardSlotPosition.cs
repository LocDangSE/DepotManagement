using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LocDang_DepotManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUniquePhysicalYardSlotPosition : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "UX_YardSlots_BlockPosition",
                table: "YardSlots",
                columns: new[] { "Position_BlockCode", "Position_Bay", "Position_Row", "Position_Tier" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_YardSlots_BlockPosition",
                table: "YardSlots");
        }
    }
}

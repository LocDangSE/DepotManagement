using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LocDang_DepotManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Blocks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Type = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    OddBayCount = table.Column<int>(type: "int", nullable: false),
                    RowCount = table.Column<int>(type: "int", nullable: false),
                    MaxTier = table.Column<int>(type: "int", nullable: false),
                    IsVirtual = table.Column<bool>(type: "bit", nullable: false),
                    VirtualCapacity = table.Column<int>(type: "int", nullable: true),
                    VirtualContainerIds = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Blocks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LineOperators",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LineOperators", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "YardSlots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position_BlockCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Position_Bay = table.Column<int>(type: "int", nullable: false),
                    Position_Row = table.Column<int>(type: "int", nullable: false),
                    Position_Tier = table.Column<int>(type: "int", nullable: false),
                    Position_IsVirtual = table.Column<bool>(type: "bit", nullable: false),
                    IsOccupied = table.Column<bool>(type: "bit", nullable: false),
                    ContainerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OccupiedSize = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    BlockId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YardSlots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_YardSlots_Blocks_BlockId",
                        column: x => x.BlockId,
                        principalTable: "Blocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Containers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContainerNumber = table.Column<string>(type: "nvarchar(11)", maxLength: 11, nullable: false),
                    Type = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IsoCode = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: false),
                    Size = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    MaxWeightKg = table.Column<decimal>(type: "decimal(10,3)", nullable: false),
                    TareWeightKg = table.Column<decimal>(type: "decimal(10,3)", nullable: false),
                    DateOfManufacture = table.Column<DateOnly>(type: "date", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Condition = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Containers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Containers_LineOperators_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "LineOperators",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryOrders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Customer_TaxCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Customer_Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    OrderNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    LineOperatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ExportVessel = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ExportVoyage = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryOrders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DeliveryOrders_LineOperators_LineOperatorId",
                        column: x => x.LineOperatorId,
                        principalTable: "LineOperators",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ContainerStays",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineOperatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Grade = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                    Condition = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Inbound_Kind = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    Inbound_Reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Inbound_OccurredOn = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Outbound_Kind = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: true),
                    Outbound_Reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Outbound_OccurredOn = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CurrentPosition_BlockCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    CurrentPosition_Bay = table.Column<int>(type: "int", nullable: true),
                    CurrentPosition_Row = table.Column<int>(type: "int", nullable: true),
                    CurrentPosition_Tier = table.Column<int>(type: "int", nullable: true),
                    CurrentPosition_IsVirtual = table.Column<bool>(type: "bit", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    ContainerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContainerStays", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContainerStays_Containers_ContainerId",
                        column: x => x.ContainerId,
                        principalTable: "Containers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ContainerStays_LineOperators_LineOperatorId",
                        column: x => x.LineOperatorId,
                        principalTable: "LineOperators",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryOrderItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContainerType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ContainerSize = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    ReleasedQuantity = table.Column<int>(type: "int", nullable: false),
                    DeliveryOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryOrderItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DeliveryOrderItems_DeliveryOrders_DeliveryOrderId",
                        column: x => x.DeliveryOrderId,
                        principalTable: "DeliveryOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ContainerStayPositionHistory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BlockCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Bay = table.Column<int>(type: "int", nullable: false),
                    Row = table.Column<int>(type: "int", nullable: false),
                    Tier = table.Column<int>(type: "int", nullable: false),
                    IsVirtual = table.Column<bool>(type: "bit", nullable: false),
                    ContainerStayId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContainerStayPositionHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContainerStayPositionHistory_ContainerStays_ContainerStayId",
                        column: x => x.ContainerStayId,
                        principalTable: "ContainerStays",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "UX_Blocks_Code",
                table: "Blocks",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Containers_OwnerId",
                table: "Containers",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "UX_Containers_Number",
                table: "Containers",
                column: "ContainerNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ContainerStayPositionHistory_ContainerStayId",
                table: "ContainerStayPositionHistory",
                column: "ContainerStayId");

            migrationBuilder.CreateIndex(
                name: "IX_ContainerStays_ContainerId",
                table: "ContainerStays",
                column: "ContainerId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ContainerStays_LineOperatorId",
                table: "ContainerStays",
                column: "LineOperatorId");

            migrationBuilder.CreateIndex(
                name: "UX_DeliveryOrderItems_OrderTypeSize",
                table: "DeliveryOrderItems",
                columns: new[] { "DeliveryOrderId", "ContainerType", "ContainerSize" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryOrders_LineOperatorId",
                table: "DeliveryOrders",
                column: "LineOperatorId");

            migrationBuilder.CreateIndex(
                name: "UX_DeliveryOrders_OrderNumber",
                table: "DeliveryOrders",
                column: "OrderNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_LineOperators_Code",
                table: "LineOperators",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_YardSlots_BlockId",
                table: "YardSlots",
                column: "BlockId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContainerStayPositionHistory");

            migrationBuilder.DropTable(
                name: "DeliveryOrderItems");

            migrationBuilder.DropTable(
                name: "YardSlots");

            migrationBuilder.DropTable(
                name: "ContainerStays");

            migrationBuilder.DropTable(
                name: "DeliveryOrders");

            migrationBuilder.DropTable(
                name: "Blocks");

            migrationBuilder.DropTable(
                name: "Containers");

            migrationBuilder.DropTable(
                name: "LineOperators");
        }
    }
}

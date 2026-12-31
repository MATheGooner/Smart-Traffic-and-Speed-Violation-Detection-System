using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Traffic_Control_System.Migrations
{
    public partial class ViolationEventsAndDeviceStatus : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<double>(
                name: "Speed",
                table: "Violations",
                type: "double",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<string>(
                name: "ImageUrl",
                table: "Violations",
                type: "longtext",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "longtext")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "EventId",
                table: "Violations",
                type: "varchar(40)",
                maxLength: 40,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "SpeedLimit",
                table: "Violations",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VehicleNumber",
                table: "Violations",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<bool>(
                name: "ViolationTimeFromDevice",
                table: "Violations",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<string>(
                name: "traffic_status",
                table: "TrafficDensity",
                type: "longtext",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "longtext")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<int>(
                name: "density_percentage",
                table: "TrafficDensity",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "Arrivals",
                table: "TrafficDensity",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CycleId",
                table: "TrafficDensity",
                type: "varchar(40)",
                maxLength: 40,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<bool>(
                name: "DateFromDevice",
                table: "TrafficDensity",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<double>(
                name: "IntervalSeconds",
                table: "TrafficDensity",
                type: "double",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PriorityRank",
                table: "TrafficDensity",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DeviceStatuses",
                columns: table => new
                {
                    DeviceId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    LastSeenAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    StatusJson = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeviceStatuses", x => x.DeviceId);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ViolationImages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    ViolationId = table.Column<int>(type: "int", nullable: false),
                    ImageIndex = table.Column<int>(type: "int", nullable: false),
                    ImageUrl = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CapturedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    ReceivedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ViolationImages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ViolationImages_Violations_ViolationId",
                        column: x => x.ViolationId,
                        principalTable: "Violations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Violations_EventId",
                table: "Violations",
                column: "EventId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Violations_ViolationTime",
                table: "Violations",
                column: "ViolationTime");

            migrationBuilder.CreateIndex(
                name: "IX_TrafficDensity_CycleId_LaneId",
                table: "TrafficDensity",
                columns: new[] { "CycleId", "LaneId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TrafficDensity_Date",
                table: "TrafficDensity",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_ViolationImages_ViolationId_ImageIndex",
                table: "ViolationImages",
                columns: new[] { "ViolationId", "ImageIndex" },
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DeviceStatuses");

            migrationBuilder.DropTable(
                name: "ViolationImages");

            migrationBuilder.DropIndex(
                name: "IX_Violations_EventId",
                table: "Violations");

            migrationBuilder.DropIndex(
                name: "IX_Violations_ViolationTime",
                table: "Violations");

            migrationBuilder.DropIndex(
                name: "IX_TrafficDensity_CycleId_LaneId",
                table: "TrafficDensity");

            migrationBuilder.DropIndex(
                name: "IX_TrafficDensity_Date",
                table: "TrafficDensity");

            migrationBuilder.DropColumn(
                name: "EventId",
                table: "Violations");

            migrationBuilder.DropColumn(
                name: "SpeedLimit",
                table: "Violations");

            migrationBuilder.DropColumn(
                name: "VehicleNumber",
                table: "Violations");

            migrationBuilder.DropColumn(
                name: "ViolationTimeFromDevice",
                table: "Violations");

            migrationBuilder.DropColumn(
                name: "Arrivals",
                table: "TrafficDensity");

            migrationBuilder.DropColumn(
                name: "CycleId",
                table: "TrafficDensity");

            migrationBuilder.DropColumn(
                name: "DateFromDevice",
                table: "TrafficDensity");

            migrationBuilder.DropColumn(
                name: "IntervalSeconds",
                table: "TrafficDensity");

            migrationBuilder.DropColumn(
                name: "PriorityRank",
                table: "TrafficDensity");

            migrationBuilder.AlterColumn<int>(
                name: "Speed",
                table: "Violations",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(double),
                oldType: "double",
                oldNullable: true);

            migrationBuilder.UpdateData(
                table: "Violations",
                keyColumn: "ImageUrl",
                keyValue: null,
                column: "ImageUrl",
                value: "");

            migrationBuilder.AlterColumn<string>(
                name: "ImageUrl",
                table: "Violations",
                type: "longtext",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "longtext",
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.UpdateData(
                table: "TrafficDensity",
                keyColumn: "traffic_status",
                keyValue: null,
                column: "traffic_status",
                value: "");

            migrationBuilder.AlterColumn<string>(
                name: "traffic_status",
                table: "TrafficDensity",
                type: "longtext",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "longtext",
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<int>(
                name: "density_percentage",
                table: "TrafficDensity",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}

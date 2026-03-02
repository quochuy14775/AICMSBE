using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AIECMSApi.Migrations
{
    /// <inheritdoc />
    public partial class UpdateRoom : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Room",
                table: "Schedules");

            migrationBuilder.AlterColumn<long>(
                name: "RoomId",
                table: "Schedules",
                type: "bigint",
                nullable: false,
                defaultValue: 0L,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true);

            migrationBuilder.AddColumn<long>(
                name: "RoomId1",
                table: "Schedules",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "RoomId2",
                table: "Schedules",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateIndex(
                name: "IX_Schedules_RoomId1",
                table: "Schedules",
                column: "RoomId1");

            migrationBuilder.AddForeignKey(
                name: "FK_Schedules_Rooms_RoomId1",
                table: "Schedules",
                column: "RoomId1",
                principalTable: "Rooms",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Schedules_Rooms_RoomId1",
                table: "Schedules");

            migrationBuilder.DropIndex(
                name: "IX_Schedules_RoomId1",
                table: "Schedules");

            migrationBuilder.DropColumn(
                name: "RoomId1",
                table: "Schedules");

            migrationBuilder.DropColumn(
                name: "RoomId2",
                table: "Schedules");

            migrationBuilder.AlterColumn<long>(
                name: "RoomId",
                table: "Schedules",
                type: "bigint",
                nullable: true,
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.AddColumn<string>(
                name: "Room",
                table: "Schedules",
                type: "nvarchar(max)",
                nullable: true);
        }
    }
}

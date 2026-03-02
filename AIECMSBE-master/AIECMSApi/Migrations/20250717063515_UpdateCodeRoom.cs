using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AIECMSApi.Migrations
{
    /// <inheritdoc />
    public partial class UpdateCodeRoom : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AttendanceCode",
                table: "Rooms",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AttendanceCode",
                table: "Rooms");
        }
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AIECMSApi.Migrations
{
    /// <inheritdoc />
    public partial class UpdateMark : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Type",
                table: "Marks");

            migrationBuilder.DropColumn(
                name: "Value",
                table: "Marks");

            migrationBuilder.AddColumn<double>(
                name: "FinalExam",
                table: "Marks",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Grammar",
                table: "Marks",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Listening",
                table: "Marks",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "MidtermExam",
                table: "Marks",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Reading",
                table: "Marks",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Speaking",
                table: "Marks",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Vocabulary",
                table: "Marks",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Writing",
                table: "Marks",
                type: "float",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FinalExam",
                table: "Marks");

            migrationBuilder.DropColumn(
                name: "Grammar",
                table: "Marks");

            migrationBuilder.DropColumn(
                name: "Listening",
                table: "Marks");

            migrationBuilder.DropColumn(
                name: "MidtermExam",
                table: "Marks");

            migrationBuilder.DropColumn(
                name: "Reading",
                table: "Marks");

            migrationBuilder.DropColumn(
                name: "Speaking",
                table: "Marks");

            migrationBuilder.DropColumn(
                name: "Vocabulary",
                table: "Marks");

            migrationBuilder.DropColumn(
                name: "Writing",
                table: "Marks");

            migrationBuilder.AddColumn<int>(
                name: "Type",
                table: "Marks",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<double>(
                name: "Value",
                table: "Marks",
                type: "float",
                nullable: false,
                defaultValue: 0.0);
        }
    }
}

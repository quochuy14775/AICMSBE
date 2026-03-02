using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AIECMSApi.Migrations
{
    /// <inheritdoc />
    public partial class AddMarkType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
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

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Marks",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<long>(
                name: "MarkColumnId",
                table: "Marks",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<double>(
                name: "Score",
                table: "Marks",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.CreateTable(
                name: "MarkTypes",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PassPercentage = table.Column<double>(type: "float", nullable: false),
                    SubjectId = table.Column<long>(type: "bigint", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarkTypes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MarkTypes_Subjects_SubjectId",
                        column: x => x.SubjectId,
                        principalTable: "Subjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MarkColumns",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Weight = table.Column<double>(type: "float", nullable: false),
                    MaxScore = table.Column<double>(type: "float", nullable: false),
                    MarkTypeId = table.Column<long>(type: "bigint", nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarkColumns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MarkColumns_MarkTypes_MarkTypeId",
                        column: x => x.MarkTypeId,
                        principalTable: "MarkTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Marks_MarkColumnId",
                table: "Marks",
                column: "MarkColumnId");

            migrationBuilder.CreateIndex(
                name: "IX_MarkColumns_MarkTypeId",
                table: "MarkColumns",
                column: "MarkTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_MarkTypes_SubjectId",
                table: "MarkTypes",
                column: "SubjectId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Marks_MarkColumns_MarkColumnId",
                table: "Marks",
                column: "MarkColumnId",
                principalTable: "MarkColumns",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Marks_MarkColumns_MarkColumnId",
                table: "Marks");

            migrationBuilder.DropTable(
                name: "MarkColumns");

            migrationBuilder.DropTable(
                name: "MarkTypes");

            migrationBuilder.DropIndex(
                name: "IX_Marks_MarkColumnId",
                table: "Marks");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Marks");

            migrationBuilder.DropColumn(
                name: "MarkColumnId",
                table: "Marks");

            migrationBuilder.DropColumn(
                name: "Score",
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
    }
}

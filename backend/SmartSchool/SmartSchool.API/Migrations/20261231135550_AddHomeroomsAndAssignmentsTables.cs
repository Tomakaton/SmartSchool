using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SmartSchool.API.Migrations
{
    /// <inheritdoc />
    public partial class AddHomeroomsAndAssignmentsTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Homerooms",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AcademicYearId = table.Column<long>(type: "bigint", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    GradeLevel = table.Column<int>(type: "integer", nullable: false),
                    RoomId = table.Column<long>(type: "bigint", nullable: true),
                    EducatorUserId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Homerooms", x => x.Id);
                    table.CheckConstraint("CK_Homerooms_GradeLevel", "\"GradeLevel\" >= 1 AND \"GradeLevel\" <= 13");
                    table.ForeignKey(
                        name: "FK_Homerooms_AcademicYears_AcademicYearId",
                        column: x => x.AcademicYearId,
                        principalTable: "AcademicYears",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Homerooms_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Homerooms_Users_EducatorUserId",
                        column: x => x.EducatorUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HomeroomAssignments",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    HomeroomId = table.Column<long>(type: "bigint", nullable: false),
                    StudentUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssignedFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    AssignedTo = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HomeroomAssignments", x => x.Id);
                    table.CheckConstraint("CK_HomeroomAssignments_ValidDates", "\"AssignedTo\" IS NULL OR \"AssignedTo\" >= \"AssignedFrom\"");
                    table.ForeignKey(
                        name: "FK_HomeroomAssignments_Homerooms_HomeroomId",
                        column: x => x.HomeroomId,
                        principalTable: "Homerooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HomeroomAssignments_Users_StudentUserId",
                        column: x => x.StudentUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_HomeroomAssignments_HomeroomId_StudentUserId_Active",
                table: "HomeroomAssignments",
                columns: new[] { "HomeroomId", "StudentUserId" },
                unique: true,
                filter: "\"AssignedTo\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_HomeroomAssignments_StudentUserId_AssignedTo",
                table: "HomeroomAssignments",
                columns: new[] { "StudentUserId", "AssignedTo" });

            migrationBuilder.CreateIndex(
                name: "IX_Homerooms_AcademicYearId_Name",
                table: "Homerooms",
                columns: new[] { "AcademicYearId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Homerooms_EducatorUserId",
                table: "Homerooms",
                column: "EducatorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Homerooms_RoomId",
                table: "Homerooms",
                column: "RoomId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HomeroomAssignments");

            migrationBuilder.DropTable(
                name: "Homerooms");
        }
    }
}

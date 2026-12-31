using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSchool.API.Migrations
{
    /// <inheritdoc />
    public partial class AddPendingJustificationUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EventJustificationRequests_LessonEventId",
                table: "EventJustificationRequests");

            migrationBuilder.CreateIndex(
                name: "IX_EventJustificationRequests_LessonEventId_Pending",
                table: "EventJustificationRequests",
                column: "LessonEventId",
                unique: true,
                filter: "\"WasHandled\" = FALSE");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EventJustificationRequests_LessonEventId_Pending",
                table: "EventJustificationRequests");

            migrationBuilder.CreateIndex(
                name: "IX_EventJustificationRequests_LessonEventId",
                table: "EventJustificationRequests",
                column: "LessonEventId");
        }
    }
}

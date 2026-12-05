using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSchool.API.Migrations
{
    /// <inheritdoc />
    public partial class ConvertGenderToEnum : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "UPDATE \"UserInfos\" SET \"Gender\" = UPPER(BTRIM(\"Gender\")) WHERE \"Gender\" IS NOT NULL;");
            migrationBuilder.Sql(
                "UPDATE \"InstitutionRegistrationRequests\" SET \"Gender\" = UPPER(BTRIM(\"Gender\")) WHERE \"Gender\" IS NOT NULL;");

            migrationBuilder.AlterColumn<string>(
                name: "Gender",
                table: "UserInfos",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Gender",
                table: "InstitutionRegistrationRequests",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_UserInfos_Gender",
                table: "UserInfos",
                sql: "\"Gender\" IN ('MALE', 'FEMALE', 'OTHER')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_InstitutionRegistrationRequests_Gender",
                table: "InstitutionRegistrationRequests",
                sql: "\"Gender\" IN ('MALE', 'FEMALE', 'OTHER')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_UserInfos_Gender",
                table: "UserInfos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_InstitutionRegistrationRequests_Gender",
                table: "InstitutionRegistrationRequests");

            migrationBuilder.AlterColumn<string>(
                name: "Gender",
                table: "UserInfos",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Gender",
                table: "InstitutionRegistrationRequests",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldNullable: true);
        }
    }
}

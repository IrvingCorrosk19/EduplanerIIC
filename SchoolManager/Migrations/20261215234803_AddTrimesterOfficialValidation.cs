using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolManager.Migrations
{
    /// <inheritdoc />
    public partial class AddTrimesterOfficialValidation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "trimester_official_validations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    school_id = table.Column<Guid>(type: "uuid", nullable: false),
                    academic_year_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    trimester = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    origin_group_id = table.Column<Guid>(type: "uuid", nullable: true),
                    destination_group_id = table.Column<Guid>(type: "uuid", nullable: true),
                    origin_group_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    destination_group_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    origin_grade = table.Column<decimal>(type: "numeric(4,1)", nullable: true),
                    destination_grade = table.Column<decimal>(type: "numeric(4,1)", nullable: true),
                    official_grade = table.Column<decimal>(type: "numeric(4,1)", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    validated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    reason = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_trimester_official_validations", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_trimester_official_validations_school_id_academic_year_id_s~",
                table: "trimester_official_validations",
                columns: new[] { "school_id", "academic_year_id", "student_id", "subject_name", "trimester" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "trimester_official_validations");
        }
    }
}

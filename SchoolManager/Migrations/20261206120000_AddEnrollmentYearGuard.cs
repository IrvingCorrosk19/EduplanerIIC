using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolManager.Migrations
{
    /// <inheritdoc />
    public partial class AddEnrollmentYearGuard : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "closed_at",
                table: "academic_years",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_academic_years_school_name",
                table: "academic_years",
                columns: new[] { "school_id", "name" },
                unique: true);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX IF NOT EXISTS ux_student_assignments_student_year_active
                ON student_assignments (student_id, academic_year_id)
                WHERE is_active = true AND academic_year_id IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS ux_student_assignments_student_year_active;");

            migrationBuilder.DropIndex(
                name: "ux_academic_years_school_name",
                table: "academic_years");

            migrationBuilder.DropColumn(
                name: "closed_at",
                table: "academic_years");
        }
    }
}

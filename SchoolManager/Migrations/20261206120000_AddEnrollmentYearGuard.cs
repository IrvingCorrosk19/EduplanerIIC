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
            migrationBuilder.Sql("""
                ALTER TABLE academic_years ADD COLUMN IF NOT EXISTS closed_at timestamp with time zone;
                CREATE UNIQUE INDEX IF NOT EXISTS ux_academic_years_school_name
                    ON academic_years (school_id, name);
                DO $do$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM pg_indexes
                        WHERE indexname = 'ux_student_assignments_student_year_active') THEN
                        RETURN;
                    END IF;
                    IF EXISTS (
                        SELECT 1
                        FROM student_assignments
                        WHERE is_active = true AND academic_year_id IS NOT NULL
                        GROUP BY student_id, academic_year_id
                        HAVING count(*) > 1) THEN
                        RAISE EXCEPTION 'ux_student_assignments_student_year_active pendiente: hay más de una matrícula activa para el mismo estudiante y año, y no hay una regla para elegir cuál queda activa';
                    END IF;
                    CREATE UNIQUE INDEX ux_student_assignments_student_year_active
                        ON student_assignments (student_id, academic_year_id)
                        WHERE is_active = true AND academic_year_id IS NOT NULL;
                END
                $do$;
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

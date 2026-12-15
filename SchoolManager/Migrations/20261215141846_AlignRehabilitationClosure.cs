using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolManager.Migrations
{
    /// <inheritdoc />
    public partial class AlignRehabilitationClosure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE rehabilitation_policies
                    ADD COLUMN IF NOT EXISTS annual_basis character varying(40) NOT NULL DEFAULT 'Pendiente';
                ALTER TABLE rehabilitation_policies
                    ADD COLUMN IF NOT EXISTS missing_record_outcome character varying(40) NULL;

                CREATE TABLE IF NOT EXISTS enrollment_events (
                    id uuid NOT NULL DEFAULT uuid_generate_v4(),
                    school_id uuid NOT NULL REFERENCES schools(id) ON DELETE CASCADE,
                    student_id uuid NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
                    academic_year_id uuid NULL REFERENCES academic_years(id) ON DELETE SET NULL,
                    assignment_id uuid NULL REFERENCES student_assignments(id) ON DELETE SET NULL,
                    batch_id uuid NULL,
                    event_type character varying(40) NOT NULL,
                    reason text NULL,
                    effective_on date NULL,
                    operator_user_id uuid NULL REFERENCES users(id) ON DELETE SET NULL,
                    created_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    payload text NULL,
                    CONSTRAINT "PK_enrollment_events" PRIMARY KEY (id)
                );
                CREATE INDEX IF NOT EXISTS ix_enrollment_events_batch ON enrollment_events (batch_id);
                CREATE INDEX IF NOT EXISTS ix_enrollment_events_student ON enrollment_events (school_id, student_id);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE rehabilitation_policies DROP COLUMN IF EXISTS missing_record_outcome;
                ALTER TABLE rehabilitation_policies DROP COLUMN IF EXISTS annual_basis;
                """);
        }
    }
}

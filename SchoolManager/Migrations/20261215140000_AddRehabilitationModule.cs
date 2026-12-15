using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SchoolManager.Models;

#nullable disable

namespace SchoolManager.Migrations
{
    [DbContext(typeof(SchoolDbContext))]
    [Migration("20261215140000_AddRehabilitationModule")]
    public class AddRehabilitationModule : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TABLE IF NOT EXISTS rehabilitation_policies (
                    id uuid NOT NULL PRIMARY KEY,
                    school_id uuid NOT NULL REFERENCES schools(id),
                    academic_year_id uuid NOT NULL REFERENCES academic_years(id),
                    version integer NOT NULL,
                    status character varying(20) NOT NULL,
                    eligible_counts character varying(80) NOT NULL,
                    out_of_range_outcome character varying(40) NOT NULL,
                    all_grades boolean NOT NULL,
                    grade_names character varying(400) NULL,
                    all_shifts boolean NOT NULL,
                    shift_names character varying(400) NULL,
                    attempts_per_subject integer NOT NULL,
                    attempt_windows_json text NULL,
                    partial_mode character varying(40) NOT NULL,
                    max_pending_to_promote integer NOT NULL,
                    carry_pending boolean NOT NULL,
                    passing_grade numeric(4,1) NOT NULL,
                    official_mode character varying(40) NOT NULL,
                    published_cap numeric(4,1) NULL,
                    created_at timestamp with time zone NOT NULL,
                    created_by uuid NULL,
                    updated_at timestamp with time zone NULL,
                    updated_by uuid NULL,
                    activated_at timestamp with time zone NULL,
                    activated_by uuid NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ux_rehab_policy_year_version
                    ON rehabilitation_policies (school_id, academic_year_id, version);
                CREATE UNIQUE INDEX IF NOT EXISTS ux_rehab_policy_one_active
                    ON rehabilitation_policies (school_id, academic_year_id)
                    WHERE status = 'Activa';

                CREATE TABLE IF NOT EXISTS rehabilitation_cases (
                    id uuid NOT NULL PRIMARY KEY,
                    school_id uuid NOT NULL,
                    academic_year_id uuid NOT NULL,
                    student_id uuid NOT NULL REFERENCES users(id),
                    policy_id uuid NOT NULL REFERENCES rehabilitation_policies(id),
                    policy_version integer NOT NULL,
                    status character varying(80) NOT NULL,
                    failed_count integer NOT NULL,
                    state_version integer NOT NULL,
                    reason character varying(2000) NULL,
                    transferred boolean NOT NULL,
                    created_at timestamp with time zone NOT NULL,
                    created_by uuid NULL,
                    closed_at timestamp with time zone NULL,
                    closed_by uuid NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ux_rehab_case_student_year
                    ON rehabilitation_cases (school_id, academic_year_id, student_id);

                CREATE TABLE IF NOT EXISTS rehabilitation_subjects (
                    id uuid NOT NULL PRIMARY KEY,
                    case_id uuid NOT NULL REFERENCES rehabilitation_cases(id),
                    subject_id uuid NULL,
                    subject_name character varying(120) NOT NULL,
                    original_grade numeric(4,1) NULL,
                    official_grade numeric(4,1) NULL,
                    passed boolean NOT NULL,
                    carried boolean NOT NULL
                );

                CREATE TABLE IF NOT EXISTS rehabilitation_attempts (
                    id uuid NOT NULL PRIMARY KEY,
                    subject_line_id uuid NOT NULL REFERENCES rehabilitation_subjects(id),
                    attempt_number integer NOT NULL,
                    score numeric(4,1) NULL,
                    recorded_at timestamp with time zone NOT NULL,
                    recorded_by uuid NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ux_rehab_attempt_number
                    ON rehabilitation_attempts (subject_line_id, attempt_number);

                CREATE TABLE IF NOT EXISTS rehabilitation_corrections (
                    id uuid NOT NULL PRIMARY KEY,
                    attempt_id uuid NOT NULL REFERENCES rehabilitation_attempts(id),
                    previous_score numeric(4,1) NULL,
                    new_score numeric(4,1) NULL,
                    actor_id uuid NULL,
                    at timestamp with time zone NOT NULL,
                    reason character varying(400) NOT NULL
                );

                CREATE TABLE IF NOT EXISTS rehabilitation_audits (
                    id uuid NOT NULL PRIMARY KEY,
                    school_id uuid NOT NULL,
                    policy_id uuid NULL,
                    case_id uuid NULL,
                    actor_id uuid NULL,
                    at timestamp with time zone NOT NULL,
                    action character varying(80) NOT NULL,
                    detail character varying(2000) NOT NULL
                );
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TABLE IF EXISTS rehabilitation_audits;
                DROP TABLE IF EXISTS rehabilitation_corrections;
                DROP TABLE IF EXISTS rehabilitation_attempts;
                DROP TABLE IF EXISTS rehabilitation_subjects;
                DROP TABLE IF EXISTS rehabilitation_cases;
                DROP TABLE IF EXISTS rehabilitation_policies;
                """);
        }
    }
}

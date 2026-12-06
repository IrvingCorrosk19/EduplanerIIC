-- Fase 1 matrícula. Solo ADD COLUMN e índices únicos.
-- Impacto: 0 filas QA con duplicado activo (student, year). academic_years 2026 permanece igual.

ALTER TABLE academic_years
    ADD COLUMN IF NOT EXISTS closed_at timestamp with time zone NULL;

CREATE UNIQUE INDEX IF NOT EXISTS ux_academic_years_school_name
    ON academic_years (school_id, name);

CREATE UNIQUE INDEX IF NOT EXISTS ux_student_assignments_student_year_active
    ON student_assignments (student_id, academic_year_id)
    WHERE is_active = true AND academic_year_id IS NOT NULL;

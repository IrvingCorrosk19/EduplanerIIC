-- Fase 2 Prematrícula. Aditivo. QA 0 solicitudes. No reescribe notas ni asignaciones.
-- Reversión: DROP TABLE guardian_student_links; DROP INDEX ux_prematriculations_student_period_open;
-- ALTER TABLE prematriculation_periods DROP COLUMN academic_year_id;
-- ALTER TABLE prematriculations DROP COLUMN student_assignment_id, DROP COLUMN approved_by, DROP COLUMN approved_at;

ALTER TABLE prematriculation_periods
    ADD COLUMN IF NOT EXISTS academic_year_id uuid NULL;

ALTER TABLE prematriculations
    ADD COLUMN IF NOT EXISTS student_assignment_id uuid NULL,
    ADD COLUMN IF NOT EXISTS approved_by uuid NULL,
    ADD COLUMN IF NOT EXISTS approved_at timestamptz NULL;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'prematriculation_periods_academic_year_id_fkey')
    THEN
        ALTER TABLE prematriculation_periods
            ADD CONSTRAINT prematriculation_periods_academic_year_id_fkey
            FOREIGN KEY (academic_year_id) REFERENCES academic_years(id) ON DELETE RESTRICT;
    END IF;
END $$;

CREATE INDEX IF NOT EXISTS ix_prematriculation_periods_academic_year_id
    ON prematriculation_periods (academic_year_id);

CREATE TABLE IF NOT EXISTS guardian_student_links (
    id uuid PRIMARY KEY DEFAULT uuid_generate_v4(),
    school_id uuid NOT NULL REFERENCES schools(id) ON DELETE CASCADE,
    guardian_user_id uuid NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    student_user_id uuid NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    is_active boolean NOT NULL DEFAULT true,
    created_at timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
    created_by uuid NULL REFERENCES users(id) ON DELETE SET NULL,
    updated_at timestamptz NULL,
    updated_by uuid NULL REFERENCES users(id) ON DELETE SET NULL,
    deactivated_at timestamptz NULL,
    deactivated_by uuid NULL REFERENCES users(id) ON DELETE SET NULL,
    reason text NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_guardian_student_links_active
    ON guardian_student_links (school_id, guardian_user_id, student_user_id)
    WHERE is_active = true;

CREATE INDEX IF NOT EXISTS ix_guardian_student_links_guardian
    ON guardian_student_links (guardian_user_id);

CREATE UNIQUE INDEX IF NOT EXISTS ux_prematriculations_student_period_open
    ON prematriculations (student_id, prematriculation_period_id)
    WHERE status <> 'Cancelado' AND status <> 'Rechazado';

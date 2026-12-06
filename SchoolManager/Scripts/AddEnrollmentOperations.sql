-- Bloque 3: retiro y renovación masiva. Aditivo. No reescribe notas ni asignaciones activas.
-- Reversión:
--   DROP TABLE IF EXISTS enrollment_events;
--   -- Las asignaciones ya retiradas permanecen inactivas; restaurar con:
--   -- UPDATE student_assignments SET is_active = true, end_date = NULL
--   -- WHERE id IN (...ids respaldados...);

CREATE TABLE IF NOT EXISTS enrollment_events (
    id uuid PRIMARY KEY DEFAULT uuid_generate_v4(),
    school_id uuid NOT NULL REFERENCES schools(id) ON DELETE CASCADE,
    student_id uuid NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    academic_year_id uuid NULL REFERENCES academic_years(id) ON DELETE SET NULL,
    assignment_id uuid NULL REFERENCES student_assignments(id) ON DELETE SET NULL,
    batch_id uuid NULL,
    event_type varchar(40) NOT NULL,
    reason text NULL,
    effective_on date NULL,
    operator_user_id uuid NULL REFERENCES users(id) ON DELETE SET NULL,
    created_at timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP,
    payload text NULL
);

CREATE INDEX IF NOT EXISTS ix_enrollment_events_student
    ON enrollment_events (school_id, student_id, created_at DESC);

CREATE INDEX IF NOT EXISTS ix_enrollment_events_year
    ON enrollment_events (academic_year_id, event_type);

CREATE INDEX IF NOT EXISTS ix_enrollment_events_batch
    ON enrollment_events (batch_id);

-- Datos sintéticos adicionales para reprueba. 2026 permanece activo en KS-QA-001.
UPDATE academic_years
SET is_active = true, closed_at = NULL
WHERE id = '22222222-2222-4222-8222-222222222222'
  AND school_id = '11111111-1111-4111-8111-111111111111'
  AND name = '2026';

UPDATE academic_years
SET is_active = false
WHERE school_id = '11111111-1111-4111-8111-111111111111'
  AND name = '2027';

-- Grupo 7° B (jornada distinta) para cambio de turno.
INSERT INTO groups (id, school_id, name, grade, shift, shift_id, created_at)
SELECT 'b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0g7b',
       '11111111-1111-4111-8111-111111111111',
       'B', '7°', s.name, s.id, NOW()
FROM shifts s
WHERE s.school_id = '11111111-1111-4111-8111-111111111111'
  AND s.name ILIKE '%tarde%'
  AND NOT EXISTS (
      SELECT 1 FROM groups g
      WHERE g.school_id = '11111111-1111-4111-8111-111111111111'
        AND g.name = 'B' AND g.grade = '7°'
  )
LIMIT 1;

INSERT INTO groups (id, school_id, name, grade, shift, shift_id, created_at)
SELECT 'b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0g7b',
       '11111111-1111-4111-8111-111111111111',
       'B', '7°', s.name, s.id, NOW()
FROM shifts s
WHERE s.school_id = '11111111-1111-4111-8111-111111111111'
  AND NOT EXISTS (
      SELECT 1 FROM groups g
      WHERE g.school_id = '11111111-1111-4111-8111-111111111111'
        AND g.name = 'B' AND g.grade = '7°'
  )
LIMIT 1;

INSERT INTO users (
  id, name, last_name, email, document_id, role, status, password_hash,
  school_id, created_at, two_factor_enabled, date_of_birth, cellphone_primary
)
SELECT v.id, v.name, v.last_name, v.email, v.document_id, 'estudiante', 'active',
       u.password_hash, u.school_id, NOW(), false, '2014-05-01 00:00:00+00', '60001011'
FROM users u
CROSS JOIN (VALUES
  ('b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0e11'::uuid, 'Invalido', 'Reprueba', 'qa.est.rf.inv02@kronoschool.test', '8-RF-INV02'),
  ('b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0e12'::uuid, 'Turno', 'Reprueba', 'qa.est.rf.tur01@kronoschool.test', '8-RF-TUR01'),
  ('b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0e13'::uuid, 'Pago', 'Reprueba', 'qa.est.rf.pay01@kronoschool.test', '8-RF-PAY01'),
  ('b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0e14'::uuid, 'Carnet', 'Reprueba', 'qa.est.rf.car01@kronoschool.test', '8-RF-CAR01')
) AS v(id, name, last_name, email, document_id)
WHERE u.email = 'qa.est02@kronoschool.test'
  AND NOT EXISTS (SELECT 1 FROM users WHERE document_id = v.document_id);

INSERT INTO student_assignments (id, student_id, grade_id, group_id, shift_id, academic_year_id, is_active, created_at)
SELECT gen_random_uuid(), u.id, gl.id, g.id, g.shift_id, ay.id, true, NOW()
FROM users u
JOIN academic_years ay ON ay.school_id = u.school_id AND ay.name = '2026'
JOIN grade_levels gl ON gl.school_id = u.school_id AND gl.name = '7°'
JOIN groups g ON g.school_id = u.school_id AND g.name = 'A' AND g.grade = '7°'
WHERE u.document_id IN ('8-RF-INV02','8-RF-TUR01','8-RF-CAR01')
  AND NOT EXISTS (
      SELECT 1 FROM student_assignments sa
      WHERE sa.student_id = u.id AND sa.academic_year_id = ay.id
  );

INSERT INTO student_payment_access (id, student_id, school_id, carnet_status, platform_access_status, created_at)
SELECT gen_random_uuid(), u.id, u.school_id, 'Pagado', 'Activo', NOW()
FROM users u
WHERE u.document_id IN ('8-RF-CAR01','8-OP-PEER1')
  AND NOT EXISTS (
      SELECT 1 FROM student_payment_access spa
      WHERE spa.student_id = u.id AND spa.school_id = u.school_id
  );

UPDATE student_payment_access spa
SET carnet_status = 'Pagado', platform_access_status = 'Activo', updated_at = NOW()
FROM users u
WHERE spa.student_id = u.id AND u.document_id IN ('8-RF-CAR01','8-OP-PEER1');

INSERT INTO prematriculations (
  id, school_id, student_id, grade_id, group_id, prematriculation_period_id,
  status, prematriculation_code, created_at, academic_condition_valid, failed_subjects_count
)
SELECT 'b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0p01',
       u.school_id, u.id, gl.id, g.id, pp.id,
       'Aprobado', 'PRE-RF-PAY01-20261206', NOW(), true, 0
FROM users u
JOIN grade_levels gl ON gl.school_id = u.school_id AND gl.name = '7°'
JOIN groups g ON g.school_id = u.school_id AND g.name = 'A' AND g.grade = '7°'
JOIN prematriculation_periods pp ON pp.school_id = u.school_id
WHERE u.document_id = '8-RF-PAY01'
  AND NOT EXISTS (SELECT 1 FROM prematriculations p WHERE p.prematriculation_code = 'PRE-RF-PAY01-20261206')
ORDER BY pp.is_active DESC, pp.start_date DESC
LIMIT 1;

SELECT 'seed_users' AS k, document_id FROM users WHERE document_id LIKE '8-RF-%' ORDER BY document_id;
SELECT 'seed_pay' AS k, prematriculation_code, status FROM prematriculations WHERE prematriculation_code = 'PRE-RF-PAY01-20261206';
SELECT 'seed_group_b' AS k, name, grade, coalesce(shift,'') FROM groups
WHERE school_id = '11111111-1111-4111-8111-111111111111' AND name = 'B' AND grade = '7°';

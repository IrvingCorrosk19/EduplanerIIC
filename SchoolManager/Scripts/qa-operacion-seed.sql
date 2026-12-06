-- Datos sintéticos reutilizables para bloque 3. KS-QA-001 permanece con 2026 activo.
-- No toca KS-QA-002 salvo comprobación de aislamiento.

INSERT INTO academic_years (id, school_id, name, start_date, end_date, is_active, created_at)
SELECT '22222222-2222-4222-8222-222222222227',
       '11111111-1111-4111-8111-111111111111',
       '2027',
       '2027-03-01 00:00:00+00',
       '2027-12-15 23:59:59+00',
       false,
       NOW()
WHERE NOT EXISTS (
    SELECT 1 FROM academic_years
    WHERE school_id = '11111111-1111-4111-8111-111111111111' AND name = '2027'
);

-- No activar 2027 en KS-QA-001.
UPDATE academic_years
SET is_active = true, closed_at = NULL
WHERE id = '22222222-2222-4222-8222-222222222222'
  AND school_id = '11111111-1111-4111-8111-111111111111'
  AND name = '2026';

INSERT INTO users (
  id, name, last_name, email, document_id, role, status, password_hash,
  school_id, created_at, two_factor_enabled, date_of_birth, cellphone_primary
)
SELECT v.id, v.name, v.last_name, v.email, v.document_id, 'estudiante', 'active',
       u.password_hash, u.school_id, NOW(), false, '2014-04-01 00:00:00+00', '60001000'
FROM users u
CROSS JOIN (VALUES
  ('b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0e01'::uuid, 'Retiro', 'Notas', 'qa.est.op.ret01@kronoschool.test', '8-OP-RET01'),
  ('b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0e02'::uuid, 'Promo', 'Masiva', 'qa.est.op.pro01@kronoschool.test', '8-OP-PRO01'),
  ('b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0e03'::uuid, 'Repite', 'Masiva', 'qa.est.op.rep01@kronoschool.test', '8-OP-REP01'),
  ('b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0e04'::uuid, 'Retirado', 'Lote', 'qa.est.op.wth01@kronoschool.test', '8-OP-WTH01'),
  ('b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0e05'::uuid, 'YaDestino', 'Lote', 'qa.est.op.yad01@kronoschool.test', '8-OP-YAD01'),
  ('b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0e06'::uuid, 'Invalido', 'Grupo', 'qa.est.op.inv01@kronoschool.test', '8-OP-INV01'),
  ('b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0e07'::uuid, 'Companero', 'Retiro', 'qa.est.op.peer01@kronoschool.test', '8-OP-PEER1')
) AS v(id, name, last_name, email, document_id)
WHERE u.email = 'qa.est02@kronoschool.test'
  AND NOT EXISTS (SELECT 1 FROM users WHERE document_id = v.document_id);

INSERT INTO student_assignments (id, student_id, grade_id, group_id, shift_id, academic_year_id, is_active, created_at)
SELECT gen_random_uuid(), u.id, gl.id, g.id, g.shift_id, ay.id, true, NOW()
FROM users u
JOIN academic_years ay ON ay.school_id = u.school_id AND ay.name = '2026'
JOIN grade_levels gl ON gl.school_id = u.school_id AND gl.name = '7°'
JOIN groups g ON g.school_id = u.school_id AND g.name = 'A' AND g.grade = '7°'
WHERE u.document_id IN ('8-OP-RET01','8-OP-PRO01','8-OP-REP01','8-OP-YAD01','8-OP-INV01','8-OP-PEER1')
  AND NOT EXISTS (
      SELECT 1 FROM student_assignments sa
      WHERE sa.student_id = u.id AND sa.academic_year_id = ay.id
  );

INSERT INTO student_assignments (id, student_id, grade_id, group_id, shift_id, academic_year_id, is_active, end_date, created_at)
SELECT gen_random_uuid(), u.id, gl.id, g.id, g.shift_id, ay.id, false, CURRENT_DATE, NOW()
FROM users u
JOIN academic_years ay ON ay.school_id = u.school_id AND ay.name = '2026'
JOIN grade_levels gl ON gl.school_id = u.school_id AND gl.name = '7°'
JOIN groups g ON g.school_id = u.school_id AND g.name = 'A' AND g.grade = '7°'
WHERE u.document_id = '8-OP-WTH01'
  AND NOT EXISTS (
      SELECT 1 FROM student_assignments sa
      WHERE sa.student_id = u.id AND sa.academic_year_id = ay.id
  );

INSERT INTO student_assignments (id, student_id, grade_id, group_id, shift_id, academic_year_id, is_active, created_at)
SELECT gen_random_uuid(), u.id, gl.id, g.id, g.shift_id, ay.id, true, NOW()
FROM users u
JOIN academic_years ay ON ay.school_id = u.school_id AND ay.name = '2027'
JOIN grade_levels gl ON gl.school_id = u.school_id AND gl.name = '8°'
JOIN groups g ON g.school_id = u.school_id AND g.name = 'A' AND g.grade = '8°'
WHERE u.document_id = '8-OP-YAD01'
  AND NOT EXISTS (
      SELECT 1 FROM student_assignments sa
      WHERE sa.student_id = u.id AND sa.academic_year_id = ay.id AND sa.is_active
  );

INSERT INTO attendance (id, school_id, student_id, teacher_id, group_id, grade_id, academic_year_id, date, status, created_at)
SELECT gen_random_uuid(), u.school_id, u.id, t.id, sa.group_id, sa.grade_id, sa.academic_year_id, CURRENT_DATE, 'Presente', NOW()
FROM users u
JOIN student_assignments sa ON sa.student_id = u.id AND sa.is_active
JOIN users t ON t.email = 'qa.docente@kronoschool.test'
WHERE u.document_id = '8-OP-RET01'
  AND NOT EXISTS (SELECT 1 FROM attendance a WHERE a.student_id = u.id);

INSERT INTO activities (id, school_id, subject_id, teacher_id, group_id, grade_level_id, name, type, created_at)
SELECT v.id, s.school_id, s.id, t.id, g.id, gl.id, v.nm, 'tarea', NOW()
FROM (VALUES
  ('b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0a01'::uuid, 'OP-FAIL-1'),
  ('b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0a02'::uuid, 'OP-FAIL-2'),
  ('b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0a03'::uuid, 'OP-FAIL-3'),
  ('b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0a04'::uuid, 'OP-FAIL-4'),
  ('b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0a05'::uuid, 'OP-PASS-1')
) AS v(id, nm)
CROSS JOIN LATERAL (
    SELECT sub.id, sub.school_id
    FROM subjects sub
    WHERE sub.school_id = '11111111-1111-4111-8111-111111111111'
    ORDER BY sub.name
    LIMIT 1 OFFSET (CASE v.nm
        WHEN 'OP-FAIL-1' THEN 0 WHEN 'OP-FAIL-2' THEN 1 WHEN 'OP-FAIL-3' THEN 2
        WHEN 'OP-FAIL-4' THEN 3 ELSE 4 END)
) s
JOIN users t ON t.email = 'qa.docente@kronoschool.test'
JOIN grade_levels gl ON gl.school_id = s.school_id AND gl.name = '7°'
JOIN groups g ON g.school_id = s.school_id AND g.name = 'A' AND g.grade = '7°'
WHERE NOT EXISTS (SELECT 1 FROM activities a WHERE a.id = v.id);

INSERT INTO student_activity_scores (id, school_id, student_id, activity_id, score, created_at, academic_year_id)
SELECT gen_random_uuid(), u.school_id, u.id, a.id, 1.0, NOW(), ay.id
FROM users u
JOIN academic_years ay ON ay.school_id = u.school_id AND ay.name = '2026'
JOIN activities a ON a.id IN (
  'b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0a01',
  'b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0a02',
  'b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0a03',
  'b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0a04'
)
WHERE u.document_id = '8-OP-REP01'
  AND NOT EXISTS (
      SELECT 1 FROM student_activity_scores s
      WHERE s.student_id = u.id AND s.activity_id = a.id
  );

INSERT INTO student_activity_scores (id, school_id, student_id, activity_id, score, created_at, academic_year_id)
SELECT gen_random_uuid(), u.school_id, u.id, a.id, 4.5, NOW(), ay.id
FROM users u
JOIN academic_years ay ON ay.school_id = u.school_id AND ay.name = '2026'
JOIN activities a ON a.id = 'b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee0a05'
WHERE u.document_id IN ('8-OP-RET01','8-OP-PRO01','8-OP-PEER1')
  AND NOT EXISTS (
      SELECT 1 FROM student_activity_scores s
      WHERE s.student_id = u.id AND s.activity_id = a.id
  );

SELECT 's1_2026' AS k, name, is_active::text, (closed_at IS NULL)::text AS open
FROM academic_years
WHERE school_id = '11111111-1111-4111-8111-111111111111' AND name = '2026';

SELECT 'op_users' AS k, document_id, email
FROM users
WHERE document_id LIKE '8-OP-%'
ORDER BY document_id;

-- Completa asignaciones sintéticas evitando duplicar el índice único activo.

INSERT INTO student_assignments (id, student_id, grade_id, group_id, shift_id, academic_year_id, is_active, created_at)
SELECT gen_random_uuid(), x.student_id, x.grade_id, x.group_id, x.shift_id, x.year_id, true, NOW()
FROM (
  SELECT DISTINCT ON (u.id)
         u.id AS student_id, gl.id AS grade_id, g.id AS group_id, g.shift_id, ay.id AS year_id
  FROM users u
  JOIN academic_years ay ON ay.school_id = u.school_id AND ay.name = '2026' AND ay.id = '22222222-2222-4222-8222-222222222222'
  JOIN grade_levels gl ON gl.school_id = u.school_id AND gl.name = '7°'
  JOIN groups g ON g.school_id = u.school_id AND g.name = 'A' AND g.grade = '7°'
  WHERE u.document_id IN ('8-OP-RET01','8-OP-PRO01','8-OP-REP01','8-OP-YAD01','8-OP-INV01','8-OP-PEER1')
  ORDER BY u.id, g.id
) x
WHERE NOT EXISTS (
  SELECT 1 FROM student_assignments sa
  WHERE sa.student_id = x.student_id AND sa.academic_year_id = x.year_id
);

INSERT INTO student_assignments (id, student_id, grade_id, group_id, shift_id, academic_year_id, is_active, end_date, created_at)
SELECT gen_random_uuid(), x.student_id, x.grade_id, x.group_id, x.shift_id, x.year_id, false, CURRENT_DATE, NOW()
FROM (
  SELECT DISTINCT ON (u.id)
         u.id AS student_id, gl.id AS grade_id, g.id AS group_id, g.shift_id, ay.id AS year_id
  FROM users u
  JOIN academic_years ay ON ay.school_id = u.school_id AND ay.name = '2026'
  JOIN grade_levels gl ON gl.school_id = u.school_id AND gl.name = '7°'
  JOIN groups g ON g.school_id = u.school_id AND g.name = 'A' AND g.grade = '7°'
  WHERE u.document_id = '8-OP-WTH01'
  ORDER BY u.id, g.id
) x
WHERE NOT EXISTS (
  SELECT 1 FROM student_assignments sa
  WHERE sa.student_id = x.student_id AND sa.academic_year_id = x.year_id
);

INSERT INTO student_assignments (id, student_id, grade_id, group_id, shift_id, academic_year_id, is_active, created_at)
SELECT gen_random_uuid(), x.student_id, x.grade_id, x.group_id, x.shift_id, x.year_id, true, NOW()
FROM (
  SELECT DISTINCT ON (u.id)
         u.id AS student_id, gl.id AS grade_id, g.id AS group_id, g.shift_id, ay.id AS year_id
  FROM users u
  JOIN academic_years ay ON ay.school_id = u.school_id AND ay.name = '2027' AND ay.is_active = false
  JOIN grade_levels gl ON gl.school_id = u.school_id AND gl.name = '8°'
  JOIN groups g ON g.school_id = u.school_id AND g.name = 'A' AND g.grade = '8°'
  WHERE u.document_id = '8-OP-YAD01'
  ORDER BY u.id, g.id
) x
WHERE NOT EXISTS (
  SELECT 1 FROM student_assignments sa
  WHERE sa.student_id = x.student_id AND sa.academic_year_id = x.year_id AND sa.is_active
);

INSERT INTO attendance (id, school_id, student_id, teacher_id, group_id, grade_id, academic_year_id, date, status, created_at)
SELECT gen_random_uuid(), u.school_id, u.id, t.id, sa.group_id, sa.grade_id, sa.academic_year_id, CURRENT_DATE, 'Presente', NOW()
FROM users u
JOIN student_assignments sa ON sa.student_id = u.id AND sa.is_active
JOIN users t ON t.email = 'qa.docente@kronoschool.test'
WHERE u.document_id = '8-OP-RET01'
  AND NOT EXISTS (SELECT 1 FROM attendance a WHERE a.student_id = u.id);

WITH subj AS (
  SELECT id, school_id, row_number() OVER (ORDER BY name) AS rn
  FROM subjects
  WHERE school_id = '11111111-1111-4111-8111-111111111111'
)
INSERT INTO activities (id, school_id, subject_id, teacher_id, group_id, grade_level_id, name, type, created_at)
SELECT v.id, s.school_id, s.id, t.id, g.id, gl.id, v.nm, 'tarea', NOW()
FROM (VALUES
  ('c1c1c1c1-bbbb-4ccc-8ddd-eeeeeeee0a01'::uuid, 'OP-FAIL-1', 1),
  ('c1c1c1c1-bbbb-4ccc-8ddd-eeeeeeee0a02'::uuid, 'OP-FAIL-2', 2),
  ('c1c1c1c1-bbbb-4ccc-8ddd-eeeeeeee0a03'::uuid, 'OP-FAIL-3', 3),
  ('c1c1c1c1-bbbb-4ccc-8ddd-eeeeeeee0a04'::uuid, 'OP-FAIL-4', 4),
  ('c1c1c1c1-bbbb-4ccc-8ddd-eeeeeeee0a05'::uuid, 'OP-PASS-1', 1)
) AS v(id, nm, rn)
JOIN subj s ON s.rn = v.rn
JOIN users t ON t.email = 'qa.docente@kronoschool.test'
JOIN grade_levels gl ON gl.school_id = s.school_id AND gl.name = '7°'
JOIN groups g ON g.school_id = s.school_id AND g.name = 'A' AND g.grade = '7°'
WHERE NOT EXISTS (SELECT 1 FROM activities a WHERE a.id = v.id);

INSERT INTO student_activity_scores (id, school_id, student_id, activity_id, score, created_at, academic_year_id)
SELECT gen_random_uuid(), u.school_id, u.id, a.id, 1.0, NOW(), ay.id
FROM users u
JOIN academic_years ay ON ay.school_id = u.school_id AND ay.name = '2026' AND ay.id = '22222222-2222-4222-8222-222222222222'
JOIN activities a ON a.id IN (
  'c1c1c1c1-bbbb-4ccc-8ddd-eeeeeeee0a01',
  'c1c1c1c1-bbbb-4ccc-8ddd-eeeeeeee0a02',
  'c1c1c1c1-bbbb-4ccc-8ddd-eeeeeeee0a03',
  'c1c1c1c1-bbbb-4ccc-8ddd-eeeeeeee0a04'
)
WHERE u.document_id = '8-OP-REP01'
  AND NOT EXISTS (SELECT 1 FROM student_activity_scores s WHERE s.student_id = u.id AND s.activity_id = a.id);

INSERT INTO student_activity_scores (id, school_id, student_id, activity_id, score, created_at, academic_year_id)
SELECT gen_random_uuid(), u.school_id, u.id, a.id, 4.5, NOW(), ay.id
FROM users u
JOIN academic_years ay ON ay.school_id = u.school_id AND ay.name = '2026' AND ay.id = '22222222-2222-4222-8222-222222222222'
JOIN activities a ON a.id = 'c1c1c1c1-bbbb-4ccc-8ddd-eeeeeeee0a05'
WHERE u.document_id IN ('8-OP-RET01','8-OP-PRO01','8-OP-PEER1')
  AND NOT EXISTS (SELECT 1 FROM student_activity_scores s WHERE s.student_id = u.id AND s.activity_id = a.id);

SELECT 'assign' AS k, u.document_id, sa.is_active::text, ay.name AS year_name, gl.name AS grade, g.name AS grp
FROM users u
JOIN student_assignments sa ON sa.student_id = u.id
JOIN academic_years ay ON ay.id = sa.academic_year_id
JOIN grade_levels gl ON gl.id = sa.grade_id
JOIN groups g ON g.id = sa.group_id
WHERE u.document_id LIKE '8-OP-%'
ORDER BY u.document_id, ay.name;

SELECT 's1_2026' AS k, name, is_active::text, (closed_at IS NULL)::text AS open
FROM academic_years WHERE id = '22222222-2222-4222-8222-222222222222';

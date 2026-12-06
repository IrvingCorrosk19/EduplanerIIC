WITH subj AS (
  SELECT id, school_id, row_number() OVER (ORDER BY name) AS rn
  FROM subjects
  WHERE school_id = '11111111-1111-4111-8111-111111111111'
), grp AS (
  SELECT DISTINCT ON (g.school_id) g.id, g.school_id, gl.id AS grade_id
  FROM groups g
  JOIN grade_levels gl ON gl.school_id = g.school_id AND gl.name = '7°'
  WHERE g.school_id = '11111111-1111-4111-8111-111111111111' AND g.name = 'A' AND g.grade = '7°'
  ORDER BY g.school_id, g.id
)
INSERT INTO activities (id, school_id, subject_id, teacher_id, group_id, grade_level_id, name, type, created_at)
SELECT v.id, s.school_id, s.id, t.id, grp.id, grp.grade_id, v.nm, 'tarea', NOW()
FROM (VALUES
  ('c1c1c1c1-bbbb-4ccc-8ddd-eeeeeeee0a01'::uuid, 'OP-FAIL-1', 1),
  ('c1c1c1c1-bbbb-4ccc-8ddd-eeeeeeee0a02'::uuid, 'OP-FAIL-2', 2),
  ('c1c1c1c1-bbbb-4ccc-8ddd-eeeeeeee0a03'::uuid, 'OP-FAIL-3', 3),
  ('c1c1c1c1-bbbb-4ccc-8ddd-eeeeeeee0a04'::uuid, 'OP-FAIL-4', 4),
  ('c1c1c1c1-bbbb-4ccc-8ddd-eeeeeeee0a05'::uuid, 'OP-PASS-1', 1)
) AS v(id, nm, rn)
JOIN subj s ON s.rn = v.rn
JOIN users t ON t.email = 'qa.docente@kronoschool.test'
JOIN grp ON true
ON CONFLICT (id) DO NOTHING;

INSERT INTO student_activity_scores (id, school_id, student_id, activity_id, score, created_at, academic_year_id)
SELECT gen_random_uuid(), u.school_id, u.id, a.id, 1.0, NOW(), ay.id
FROM users u
JOIN academic_years ay ON ay.school_id = u.school_id AND ay.id = '22222222-2222-4222-8222-222222222222'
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
JOIN academic_years ay ON ay.school_id = u.school_id AND ay.id = '22222222-2222-4222-8222-222222222222'
JOIN activities a ON a.id = 'c1c1c1c1-bbbb-4ccc-8ddd-eeeeeeee0a05'
WHERE u.document_id IN ('8-OP-RET01','8-OP-PRO01','8-OP-PEER1')
  AND NOT EXISTS (SELECT 1 FROM student_activity_scores s WHERE s.student_id = u.id AND s.activity_id = a.id);

SELECT 'assign' AS k, u.document_id, sa.is_active::text, ay.name, gl.name AS grade
FROM users u
JOIN student_assignments sa ON sa.student_id = u.id
JOIN academic_years ay ON ay.id = sa.academic_year_id
JOIN grade_levels gl ON gl.id = sa.grade_id
WHERE u.document_id LIKE '8-OP-%'
ORDER BY 2,4;

SELECT 'scores_rep' AS k, count(*)::text FROM student_activity_scores s JOIN users u ON u.id = s.student_id WHERE u.document_id = '8-OP-REP01';
SELECT 'att_ret' AS k, count(*)::text FROM attendance a JOIN users u ON u.id = a.student_id WHERE u.document_id = '8-OP-RET01';
SELECT 's1_2026' AS k, is_active::text, (closed_at IS NULL)::text FROM academic_years WHERE id = '22222222-2222-4222-8222-222222222222';
SELECT 's2_peer' AS k, count(*)::text FROM student_assignments sa JOIN users u ON u.id = sa.student_id WHERE u.email = 'qa.est.b@kronoschool.test' AND sa.is_active;

-- UUIDs válidos. Prematrícula Aprobado para caja. 2026 sigue activo.
UPDATE academic_years
SET is_active = true, closed_at = NULL
WHERE school_id = '11111111-1111-4111-8111-111111111111' AND name = '2026';

INSERT INTO student_assignments (id, student_id, grade_id, group_id, shift_id, academic_year_id, is_active, created_at)
SELECT gen_random_uuid(), u.id, gl.id, g.id, g.shift_id, ay.id, true, NOW()
FROM users u
JOIN academic_years ay ON ay.school_id = u.school_id AND ay.name = '2026'
JOIN grade_levels gl ON gl.school_id = u.school_id AND gl.name = '7°'
JOIN groups g ON g.school_id = u.school_id AND g.name = 'A' AND g.grade = '7°'
  AND coalesce(g.shift, '') ILIKE '%matut%'
WHERE u.document_id IN ('8-RF-INV02','8-RF-TUR01','8-RF-CAR01')
  AND NOT EXISTS (
      SELECT 1 FROM student_assignments sa
      WHERE sa.student_id = u.id AND sa.academic_year_id = ay.id
  )
LIMIT 3;

INSERT INTO prematriculations (
  id, school_id, student_id, grade_id, group_id, prematriculation_period_id,
  status, prematriculation_code, created_at, academic_condition_valid, failed_subjects_count
)
SELECT 'b0b0b0b0-bbbb-4ccc-8ddd-eeeeeeee00a1'::uuid,
       u.school_id, u.id, gl.id, g.id, pp.id,
       'Aprobado', 'PRE-RF-PAY01-20261206', NOW(), true, 0
FROM users u
JOIN grade_levels gl ON gl.school_id = u.school_id AND gl.name = '7°'
JOIN groups g ON g.school_id = u.school_id AND g.name = 'A' AND g.grade = '7°'
JOIN prematriculation_periods pp ON pp.school_id = u.school_id
WHERE u.document_id = '8-RF-PAY01'
  AND NOT EXISTS (SELECT 1 FROM prematriculations p WHERE p.prematriculation_code = 'PRE-RF-PAY01-20261206')
ORDER BY pp.is_active DESC NULLS LAST, pp.start_date DESC
LIMIT 1;

INSERT INTO student_payment_access (id, student_id, school_id, carnet_status, platform_access_status, created_at)
SELECT gen_random_uuid(), u.id, u.school_id, 'Pagado', 'Activo', NOW()
FROM users u
WHERE u.document_id IN ('8-RF-CAR01','8-OP-PEER1')
  AND NOT EXISTS (
      SELECT 1 FROM student_payment_access spa
      WHERE spa.student_id = u.id AND spa.school_id = u.school_id
  );

SELECT 'pay' AS k, prematriculation_code, status FROM prematriculations WHERE prematriculation_code = 'PRE-RF-PAY01-20261206';
SELECT 'asg' AS k, u.document_id, g.name, g.shift
FROM users u
JOIN student_assignments sa ON sa.student_id = u.id AND sa.is_active
JOIN groups g ON g.id = sa.group_id
WHERE u.document_id LIKE '8-RF-%';

SELECT 'health_year' AS k, name, is_active::text, (closed_at IS NULL)::text AS open
FROM academic_years WHERE id = '22222222-2222-4222-8222-222222222222';

SELECT 'ret_assign' AS k, u.document_id, sa.is_active::text, sa.end_date::text, ay.name
FROM users u
JOIN student_assignments sa ON sa.student_id = u.id
JOIN academic_years ay ON ay.id = sa.academic_year_id
WHERE u.document_id IN ('8-OP-RET01','8-OP-PEER1')
ORDER BY 2,5;

SELECT 'ret_event' AS k, u.document_id, e.event_type, e.reason, e.effective_on::text, (e.operator_user_id IS NOT NULL)::text AS has_operator
FROM enrollment_events e
JOIN users u ON u.id = e.student_id
WHERE u.document_id = '8-OP-RET01'
ORDER BY e.created_at;

SELECT 'bulk_dest' AS k, u.document_id, count(*)::text AS active_rows
FROM users u
JOIN student_assignments sa ON sa.student_id = u.id AND sa.is_active
JOIN academic_years ay ON ay.id = sa.academic_year_id AND ay.name = '2027'
WHERE u.document_id LIKE '8-OP-%'
GROUP BY u.document_id
ORDER BY 2;

SELECT 'uniq_dest' AS k, count(*)::text AS duplicate_groups
FROM (
  SELECT student_id, academic_year_id
  FROM student_assignments
  WHERE is_active AND academic_year_id IS NOT NULL
  GROUP BY student_id, academic_year_id
  HAVING count(*) > 1
) d;

SELECT 'origin_hist' AS k, u.document_id, sa.is_active::text, ay.name, gl.name AS grade
FROM users u
JOIN student_assignments sa ON sa.student_id = u.id
JOIN academic_years ay ON ay.id = sa.academic_year_id
JOIN grade_levels gl ON gl.id = sa.grade_id
WHERE u.document_id IN ('8-OP-PRO01','8-OP-REP01','8-OP-YAD01','8-OP-INV01')
ORDER BY 2,4;

SELECT 's2_intact' AS k, u.email, sa.is_active::text, ay.name
FROM users u
JOIN student_assignments sa ON sa.student_id = u.id
LEFT JOIN academic_years ay ON ay.id = sa.academic_year_id
WHERE u.email = 'qa.est.b@kronoschool.test';

SELECT 'events_bulk' AS k, u.document_id, e.event_type, e.batch_id::text
FROM enrollment_events e
JOIN users u ON u.id = e.student_id
WHERE u.document_id LIKE '8-OP-%' AND e.event_type LIKE 'Bulk%'
ORDER BY e.created_at;

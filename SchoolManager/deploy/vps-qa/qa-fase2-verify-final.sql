SELECT 's1_2026' AS k, is_active::text, (closed_at IS NULL)::text
FROM academic_years
WHERE school_id = '11111111-1111-4111-8111-111111111111' AND name = '2026';

SELECT 's2_2026' AS k, is_active::text, (closed_at IS NOT NULL)::text
FROM academic_years
WHERE school_id = '21111111-1111-4111-8111-111111111111' AND name = '2026';

SELECT 'nuevo_assign' AS k, count(*)::text
FROM student_assignments sa
JOIN users u ON u.id = sa.student_id
WHERE u.document_id = '8-PRE-0002' AND sa.is_active;

SELECT 'dup_active' AS k, count(*)::text FROM (
  SELECT student_id, academic_year_id
  FROM student_assignments
  WHERE is_active AND academic_year_id IS NOT NULL
  GROUP BY student_id, academic_year_id
  HAVING count(*) > 1
) d;

SELECT 'pre_status' AS k, p.status, count(*)::text
FROM prematriculations p
GROUP BY p.status
ORDER BY 1;

SELECT 'ux_open' AS k, indexname FROM pg_indexes WHERE indexname = 'ux_prematriculations_student_period_open';
SELECT 'ux_year' AS k, indexname FROM pg_indexes WHERE indexname = 'ux_student_assignments_student_year_active';

SELECT 's1_years' AS k, name, is_active::text, (closed_at IS NOT NULL)::text
FROM academic_years
WHERE school_id = '11111111-1111-4111-8111-111111111111'
ORDER BY name;

SELECT 's2_years' AS k, name, is_active::text, (closed_at IS NOT NULL)::text
FROM academic_years
WHERE school_id = '21111111-1111-4111-8111-111111111111'
ORDER BY name;

SELECT 'uniq' AS k, indexname
FROM pg_indexes
WHERE tablename = 'student_assignments' AND indexdef ILIKE '%is_active%';

SELECT 'pre_count' AS k, count(*)::text FROM prematriculations;
SELECT 'link_count' AS k, count(*) FROM guardian_student_links;
SELECT 's1_active_assign' AS k, count(*) FROM student_assignments sa
  JOIN academic_years y ON y.id = sa.academic_year_id
 WHERE y.school_id = '11111111-1111-4111-8111-111111111111' AND sa.is_active;
SELECT 's2_active_assign' AS k, count(*) FROM student_assignments sa
  JOIN academic_years y ON y.id = sa.academic_year_id
 WHERE y.school_id = '21111111-1111-4111-8111-111111111111' AND sa.is_active;
SELECT 'open_pre_by_student' AS k, count(*) FROM (
  SELECT student_id, prematriculation_period_id
  FROM prematriculations
  WHERE status NOT IN ('Cancelado','Rechazado')
  GROUP BY student_id, prematriculation_period_id
  HAVING count(*) > 1
) d;
SELECT 'dup_active_assign' AS k, count(*) FROM (
  SELECT student_id, academic_year_id
  FROM student_assignments
  WHERE is_active AND academic_year_id IS NOT NULL
  GROUP BY student_id, academic_year_id
  HAVING count(*) > 1
) d;

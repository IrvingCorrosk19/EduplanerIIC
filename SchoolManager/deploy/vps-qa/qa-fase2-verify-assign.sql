SELECT 'nuevo_assign' AS k, count(*)::text AS v
FROM student_assignments sa
JOIN users u ON u.id = sa.student_id
WHERE u.document_id = '8-PRE-0002';

SELECT 'nuevo_active' AS k, sa.is_active::text, ay.name
FROM student_assignments sa
JOIN users u ON u.id = sa.student_id
JOIN academic_years ay ON ay.id = sa.academic_year_id
WHERE u.document_id = '8-PRE-0002';

SELECT 'pre_status' AS k, status, (student_assignment_id IS NOT NULL)::text
FROM prematriculations p
JOIN users u ON u.id = p.student_id
WHERE u.document_id = '8-PRE-0002';

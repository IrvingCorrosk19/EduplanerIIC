SELECT 'year' AS k, name, is_active::text, (closed_at IS NULL)::text AS open
FROM academic_years
WHERE school_id = '11111111-1111-4111-8111-111111111111' AND name IN ('2026','2027')
ORDER BY name;

SELECT 'tri' AS k, name, is_active::text, "order"::text, start_date::text, end_date::text
FROM trimesters
WHERE school_id = '11111111-1111-4111-8111-111111111111'
ORDER BY "order";

SELECT 'smtp_count' AS k, count(*)::text
FROM email_configurations
WHERE school_id = '11111111-1111-4111-8111-111111111111';

SELECT 'turno' AS k, u.document_id, gl.name AS grade, g.name AS grp, coalesce(s.name, g.shift) AS jornada, sa.is_active::text
FROM users u
JOIN student_assignments sa ON sa.student_id = u.id AND sa.is_active
JOIN academic_years ay ON ay.id = sa.academic_year_id AND ay.name = '2026'
LEFT JOIN grade_levels gl ON gl.id = sa.grade_id
LEFT JOIN groups g ON g.id = sa.group_id
LEFT JOIN shifts s ON s.id = sa.shift_id
WHERE u.document_id = '8-RF-TUR01';

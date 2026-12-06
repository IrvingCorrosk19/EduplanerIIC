-- Diagnóstico reprueba. Sin secretos.
SELECT 'health_year' AS k, name, is_active::text, (closed_at IS NULL)::text AS open
FROM academic_years
WHERE school_id = '11111111-1111-4111-8111-111111111111' AND name IN ('2026','2027')
ORDER BY name;

SELECT 'smtp' AS k, smtp_server, smtp_port::text, smtp_use_ssl::text, is_active::text,
       CASE WHEN coalesce(smtp_username,'') = '' THEN 'empty' ELSE 'set' END AS user_set,
       CASE WHEN length(coalesce(smtp_password,'')) = 0 THEN 'empty' ELSE 'set' END AS pwd_set
FROM email_configurations
WHERE school_id = '11111111-1111-4111-8111-111111111111';

SELECT 'pre_status' AS k, status, count(*)::text
FROM prematriculations
WHERE school_id = '11111111-1111-4111-8111-111111111111'
GROUP BY status
ORDER BY status;

SELECT 'pre_codes' AS k, prematriculation_code, status, document_id
FROM prematriculations p
JOIN users u ON u.id = p.student_id
WHERE p.school_id = '11111111-1111-4111-8111-111111111111'
  AND p.status IN ('Aprobado','Pagado','Prematriculado')
ORDER BY p.created_at DESC
LIMIT 8;

SELECT 'slots' AS k, count(*)::text FROM time_slots WHERE school_id = '11111111-1111-4111-8111-111111111111';
SELECT 'plans' AS k, count(*)::text FROM teacher_work_plans WHERE school_id = '11111111-1111-4111-8111-111111111111';
SELECT 'ret01' AS k, u.document_id, sa.is_active::text, sa.end_date::text
FROM users u
LEFT JOIN student_assignments sa ON sa.student_id = u.id
LEFT JOIN academic_years ay ON ay.id = sa.academic_year_id AND ay.name = '2026'
WHERE u.document_id = '8-OP-RET01';
SELECT 'ret01_scores' AS k, count(*)::text FROM student_activity_scores s
JOIN users u ON u.id = s.student_id WHERE u.document_id = '8-OP-RET01';
SELECT 'ret01_att' AS k, count(*)::text FROM attendance a
JOIN users u ON u.id = a.student_id WHERE u.document_id = '8-OP-RET01';
SELECT 'groups7' AS k, g.name, g.grade, coalesce(s.name, g.shift) AS jornada
FROM groups g
LEFT JOIN shifts s ON s.id = g.shift_id
WHERE g.school_id = '11111111-1111-4111-8111-111111111111' AND g.grade = '7°';

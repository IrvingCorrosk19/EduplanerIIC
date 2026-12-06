SELECT 'score' AS k, u.document_id, a.trimester, a.type, a.name AS activity, s.score::text, s.created_at::timestamptz::text
FROM student_activity_scores s
JOIN users u ON u.id = s.student_id
JOIN activities a ON a.id = s.activity_id
WHERE u.document_id = '8-PRE-RF01'
ORDER BY a.trimester, s.created_at DESC
LIMIT 25;

SELECT 'cnt_iii' AS k, count(*)::text
FROM student_activity_scores s
JOIN activities a ON a.id = s.activity_id
WHERE a.trimester = 'III' AND a.teacher_id = 'ffffffff-ffff-4fff-8fff-ffffffffffff';

SELECT 'score' AS k, u.document_id, s.trimester, s.type, s.activity_name, s.score::text, s.created_at::text
FROM student_activity_scores s
JOIN users u ON u.id = s.student_id
WHERE u.document_id = '8-PRE-RF01'
ORDER BY s.trimester, s.created_at DESC
LIMIT 20;

SELECT 'act' AS k, a.name, a.type, a.trimester, a.created_at::text
FROM activities a
WHERE a.teacher_id = 'ffffffff-ffff-4fff-8fff-ffffffffffff'
  AND a.trimester IN ('I','II','III')
ORDER BY a.trimester, a.created_at DESC
LIMIT 30;

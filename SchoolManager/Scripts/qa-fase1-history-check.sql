SELECT u.email, ay.name AS year, gl.name AS grade, g.name AS grp, COALESCE(s.name,'') AS shift, sa.is_active
FROM student_assignments sa
JOIN users u ON u.id = sa.student_id
LEFT JOIN academic_years ay ON ay.id = sa.academic_year_id
JOIN grade_levels gl ON gl.id = sa.grade_id
JOIN groups g ON g.id = sa.group_id
LEFT JOIN shifts s ON s.id = sa.shift_id
WHERE u.email IN ('qa.est02@kronoschool.test','qa.est03@kronoschool.test','qa.est.fase1@kronoschool.test')
ORDER BY u.email, ay.name, sa.is_active DESC;

SELECT 'scores_est02_2026' AS k, COUNT(*) 
FROM student_activity_scores s
JOIN users u ON u.id = s.student_id
WHERE u.email = 'qa.est02@kronoschool.test'
  AND s.academic_year_id = '22222222-2222-4222-8222-222222222222';

SELECT 'attendance_est02_2026' AS k, COUNT(*)
FROM attendance a
JOIN users u ON u.id = a.student_id
WHERE u.email = 'qa.est02@kronoschool.test'
  AND a.academic_year_id = '22222222-2222-4222-8222-222222222222';

SELECT student_id, academic_year_id, COUNT(*) FILTER (WHERE is_active)
FROM student_assignments sa
JOIN users u ON u.id = sa.student_id
WHERE u.email IN ('qa.est02@kronoschool.test','qa.est03@kronoschool.test','qa.est.fase1@kronoschool.test')
  AND sa.is_active
GROUP BY student_id, academic_year_id;

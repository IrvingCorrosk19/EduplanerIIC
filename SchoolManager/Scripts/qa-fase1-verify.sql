SELECT name, is_active, closed_at IS NULL AS open FROM academic_years ORDER BY start_date;

SELECT u.email, ay.name AS year, gl.name AS grade, g.name AS grp, COALESCE(s.name,'') AS shift, sa.is_active, sa.end_date
FROM student_assignments sa
JOIN users u ON u.id = sa.student_id
LEFT JOIN academic_years ay ON ay.id = sa.academic_year_id
JOIN grade_levels gl ON gl.id = sa.grade_id
JOIN groups g ON g.id = sa.group_id
LEFT JOIN shifts s ON s.id = sa.shift_id
WHERE u.email IN (
  'qa.est.fase1@kronoschool.test',
  'qa.est02@kronoschool.test',
  'qa.est03@kronoschool.test'
)
ORDER BY u.email, sa.created_at;

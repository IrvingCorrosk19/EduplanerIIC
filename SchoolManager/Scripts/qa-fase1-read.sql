SELECT name, is_active, closed_at, start_date::date, end_date::date FROM academic_years;

SELECT gl.name AS grade, g.name AS grp, g.id AS group_id, gl.id AS grade_id, COALESCE(s.name,'') AS shift, s.id AS shift_id
FROM groups g
JOIN grade_levels gl ON gl.school_id = g.school_id AND gl.name = g.grade
LEFT JOIN shifts s ON s.id = g.shift_id
WHERE g.school_id = '11111111-1111-4111-8111-111111111111'
ORDER BY gl.name, g.name
LIMIT 24;

SELECT u.email, gl.name AS grade, g.name AS grp, COALESCE(sh.name,'') AS shift, sa.academic_year_id
FROM student_assignments sa
JOIN users u ON u.id = sa.student_id
JOIN grade_levels gl ON gl.id = sa.grade_id
JOIN groups g ON g.id = sa.group_id
LEFT JOIN shifts sh ON sh.id = sa.shift_id
WHERE u.email IN ('qa.est02@kronoschool.test','qa.est03@kronoschool.test') AND sa.is_active;

SELECT u.email, gl.name, g.name
FROM teacher_assignments ta
JOIN users u ON u.id = ta.teacher_id
JOIN subject_assignments sua ON sua.id = ta.subject_assignment_id
JOIN grade_levels gl ON gl.id = sua.grade_level_id
JOIN groups g ON g.id = sua.group_id
WHERE u.email LIKE 'qa.docente%'
ORDER BY u.email
LIMIT 15;

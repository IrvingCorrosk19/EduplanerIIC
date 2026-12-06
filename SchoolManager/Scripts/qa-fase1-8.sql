SELECT gl.name, g.name AS grp, g.id, s.name AS shift
FROM groups g
JOIN grade_levels gl ON gl.school_id = g.school_id AND gl.name = g.grade
LEFT JOIN shifts s ON s.id = g.shift_id
WHERE gl.name LIKE '8%'
ORDER BY g.name, s.name;

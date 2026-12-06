INSERT INTO schools (id, name, address, phone, is_active, created_at)
SELECT '21111111-1111-4111-8111-111111111111', 'Colegio KronoSchool QA 2', 'QA 2', '000', true, NOW()
WHERE NOT EXISTS (SELECT 1 FROM schools WHERE id = '21111111-1111-4111-8111-111111111111');

INSERT INTO academic_years (id, school_id, name, start_date, end_date, is_active, created_at)
SELECT '22222222-aaaa-4222-8222-222222222226', '21111111-1111-4111-8111-111111111111', '2026',
       '2026-03-01 00:00:00+00', '2026-12-15 23:59:59+00', true, NOW()
WHERE NOT EXISTS (SELECT 1 FROM academic_years WHERE id = '22222222-aaaa-4222-8222-222222222226');

INSERT INTO academic_years (id, school_id, name, start_date, end_date, is_active, created_at)
SELECT '22222222-aaaa-4222-8222-222222222227', '21111111-1111-4111-8111-111111111111', '2027',
       '2027-03-01 00:00:00+00', '2027-12-15 23:59:59+00', false, NOW()
WHERE NOT EXISTS (SELECT 1 FROM academic_years WHERE id = '22222222-aaaa-4222-8222-222222222227');

INSERT INTO grade_levels (id, school_id, name, created_at)
SELECT '31111111-1111-4111-8111-111111111117', '21111111-1111-4111-8111-111111111111', '7° Isolado', NOW()
WHERE NOT EXISTS (SELECT 1 FROM grade_levels WHERE id = '31111111-1111-4111-8111-111111111117');

INSERT INTO shifts (id, school_id, name, is_active, display_order, created_at)
SELECT '41111111-1111-4111-8111-111111111111', '21111111-1111-4111-8111-111111111111', 'Matutina QA2', true, 1, NOW()
WHERE NOT EXISTS (SELECT 1 FROM shifts WHERE id = '41111111-1111-4111-8111-111111111111');

INSERT INTO groups (id, school_id, name, grade, shift_id, created_at)
SELECT '51111111-1111-4111-8111-111111111111', '21111111-1111-4111-8111-111111111111', 'A', '7° Isolado',
       '41111111-1111-4111-8111-111111111111', NOW()
WHERE NOT EXISTS (SELECT 1 FROM groups WHERE id = '51111111-1111-4111-8111-111111111111');

INSERT INTO users (id, name, last_name, email, document_id, role, status, password_hash, school_id, created_at, two_factor_enabled)
SELECT 'a1111111-bbbb-4ccc-8ddd-eeeeeeee0001', 'Admin', 'QA2', 'qa.admin.b@kronoschool.test', 'QA2-ADM', 'admin', 'active',
       u.password_hash, '21111111-1111-4111-8111-111111111111', NOW(), false
FROM users u WHERE u.email = 'qa.admin@kronoschool.test'
  AND NOT EXISTS (SELECT 1 FROM users WHERE email = 'qa.admin.b@kronoschool.test');

INSERT INTO users (id, name, last_name, email, document_id, role, status, password_hash, school_id, created_at, two_factor_enabled)
SELECT 'a1111111-bbbb-4ccc-8ddd-eeeeeeee0002', 'Secretaria', 'QA2', 'qa.sec.b@kronoschool.test', 'QA2-SEC', 'secretaria', 'active',
       u.password_hash, '21111111-1111-4111-8111-111111111111', NOW(), false
FROM users u WHERE u.email = 'qa.admin@kronoschool.test'
  AND NOT EXISTS (SELECT 1 FROM users WHERE email = 'qa.sec.b@kronoschool.test');

INSERT INTO users (id, name, last_name, email, document_id, role, status, password_hash, school_id, created_at, two_factor_enabled)
SELECT 'a1111111-bbbb-4ccc-8ddd-eeeeeeee0003', 'Estudiante', 'QA2', 'qa.est.b@kronoschool.test', 'QA2-EST', 'estudiante', 'active',
       u.password_hash, '21111111-1111-4111-8111-111111111111', NOW(), false
FROM users u WHERE u.email = 'qa.admin@kronoschool.test'
  AND NOT EXISTS (SELECT 1 FROM users WHERE email = 'qa.est.b@kronoschool.test');

INSERT INTO users (id, name, last_name, email, document_id, role, status, password_hash, school_id, created_at, two_factor_enabled)
SELECT 'a1111111-bbbb-4ccc-8ddd-eeeeeeee0004', 'Acudiente', 'QA2', 'qa.padre.b@kronoschool.test', 'QA2-ACU', 'acudiente', 'active',
       u.password_hash, '21111111-1111-4111-8111-111111111111', NOW(), false
FROM users u WHERE u.email = 'qa.admin@kronoschool.test'
  AND NOT EXISTS (SELECT 1 FROM users WHERE email = 'qa.padre.b@kronoschool.test');

INSERT INTO users (id, name, last_name, email, document_id, role, status, password_hash, school_id, created_at, two_factor_enabled)
SELECT 'a1111111-bbbb-4ccc-8ddd-eeeeeeee0005', 'Acudiente', 'SinVinculo', 'qa.padre.nolink@kronoschool.test', 'QA2-NL', 'acudiente', 'active',
       u.password_hash, '21111111-1111-4111-8111-111111111111', NOW(), false
FROM users u WHERE u.email = 'qa.admin@kronoschool.test'
  AND NOT EXISTS (SELECT 1 FROM users WHERE email = 'qa.padre.nolink@kronoschool.test');

INSERT INTO users (id, name, last_name, email, document_id, role, status, password_hash, school_id, created_at, two_factor_enabled, date_of_birth, cellphone_primary)
SELECT 'aaaaaaaa-bbbb-4ccc-8ddd-eeeeeeee0002', 'Prematricula', 'Nuevo', 'qa.est.pre.nuevo@kronoschool.test', '8-PRE-0002', 'estudiante', 'active',
       u.password_hash, u.school_id, NOW(), false, '2014-03-01 00:00:00+00', '60000000'
FROM users u WHERE u.email = 'qa.est02@kronoschool.test'
  AND NOT EXISTS (SELECT 1 FROM users WHERE email = 'qa.est.pre.nuevo@kronoschool.test');

INSERT INTO student_assignments (id, student_id, grade_id, group_id, shift_id, academic_year_id, is_active, created_at)
SELECT '61111111-1111-4111-8111-111111111111', 'a1111111-bbbb-4ccc-8ddd-eeeeeeee0003',
       '31111111-1111-4111-8111-111111111117', '51111111-1111-4111-8111-111111111111',
       '41111111-1111-4111-8111-111111111111', '22222222-aaaa-4222-8222-222222222226', true, NOW()
WHERE NOT EXISTS (SELECT 1 FROM student_assignments WHERE id = '61111111-1111-4111-8111-111111111111');

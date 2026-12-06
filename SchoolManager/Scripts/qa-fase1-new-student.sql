INSERT INTO users (
  id, name, last_name, email, document_id, role, status, password_hash,
  school_id, created_at, two_factor_enabled
)
SELECT
  'aaaaaaaa-bbbb-4ccc-8ddd-eeeeeeee0001',
  'Fase1',
  'Nuevo',
  'qa.est.fase1@kronoschool.test',
  '8-FASE-0001',
  'estudiante',
  'active',
  password_hash,
  school_id,
  NOW(),
  false
FROM users
WHERE email = 'qa.est02@kronoschool.test'
  AND NOT EXISTS (SELECT 1 FROM users WHERE email = 'qa.est.fase1@kronoschool.test');

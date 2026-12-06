SELECT id::text, prematriculation_code, status
FROM prematriculations
WHERE prematriculation_code = 'PRE-RF-PAY01-20261206';
SELECT id::text, name, start_time::text
FROM time_slots
WHERE school_id = '11111111-1111-4111-8111-111111111111'
ORDER BY created_at DESC NULLS LAST
LIMIT 8;

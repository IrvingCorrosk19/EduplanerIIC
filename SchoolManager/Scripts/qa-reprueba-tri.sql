SELECT name, is_active::text, "order"::text, start_date::date::text, end_date::date::text
FROM trimester
WHERE school_id = '11111111-1111-4111-8111-111111111111'
ORDER BY "order";

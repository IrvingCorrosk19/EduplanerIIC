SELECT column_name FROM information_schema.columns WHERE table_name = 'schools' ORDER BY 1;
SELECT column_name FROM information_schema.columns WHERE table_name = 'grade_levels' ORDER BY 1;
SELECT conname, pg_get_constraintdef(oid) FROM pg_constraint WHERE conrelid = 'grade_levels'::regclass;

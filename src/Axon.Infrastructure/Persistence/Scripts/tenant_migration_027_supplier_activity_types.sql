-- 027: Agregar columna activity_types (JSONB) a suppliers (REQ-04)
ALTER TABLE suppliers ADD COLUMN IF NOT EXISTS activity_types jsonb NOT NULL DEFAULT '[]';

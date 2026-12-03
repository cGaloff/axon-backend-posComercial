-- 028: Agregar columna document_type a service_customers (REQ-05)
ALTER TABLE service_customers ADD COLUMN IF NOT EXISTS document_type varchar(10);

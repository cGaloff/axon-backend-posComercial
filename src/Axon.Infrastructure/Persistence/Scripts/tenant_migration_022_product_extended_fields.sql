-- Migración 022: campos extendidos de producto (UI inventario v2).
-- Todos los campos son opcionales (NULL o default) → no afecta productos existentes.
ALTER TABLE {SCHEMA_NAME}.products
    ADD COLUMN IF NOT EXISTS reference           VARCHAR(100),
    ADD COLUMN IF NOT EXISTS custom1             VARCHAR(300),
    ADD COLUMN IF NOT EXISTS custom2             VARCHAR(300),
    ADD COLUMN IF NOT EXISTS is_packaged         BOOLEAN      NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS is_internal         BOOLEAN      NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS commission_percentage NUMERIC(5,2),
    ADD COLUMN IF NOT EXISTS shelf               VARCHAR(100),
    ADD COLUMN IF NOT EXISTS shelf_row           VARCHAR(100),
    ADD COLUMN IF NOT EXISTS supplier_id         UUID         REFERENCES {SCHEMA_NAME}.suppliers(id) ON DELETE SET NULL,
    ADD COLUMN IF NOT EXISTS discount_price      NUMERIC(12,2),
    ADD COLUMN IF NOT EXISTS discount_percentage NUMERIC(5,2),
    ADD COLUMN IF NOT EXISTS discount_price2     NUMERIC(12,2),
    ADD COLUMN IF NOT EXISTS is_infinite_stock   BOOLEAN      NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS expiration_date     DATE;

-- Índice útil para alertas de vencimiento (filtrar por fecha).
CREATE INDEX IF NOT EXISTS idx_products_expiration ON {SCHEMA_NAME}.products (expiration_date)
    WHERE expiration_date IS NOT NULL;

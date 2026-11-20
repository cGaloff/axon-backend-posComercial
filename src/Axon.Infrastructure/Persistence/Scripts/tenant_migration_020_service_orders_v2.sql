-- Migración 020: ampliaciones del módulo de servicios (v2 features).
--
-- Nuevas columnas en service_orders: warranty_days, linked_order_id,
-- purchase_order_id. Nuevas tablas: service_order_refunds (reembolsos al
-- cancelar) y service_catalog_items (catálogo de mano de obra frecuente).
--
-- Es IDEMPOTENTE: columnas con IF NOT EXISTS, tablas con IF NOT EXISTS.

-- 1. Columnas nuevas en service_orders.
ALTER TABLE {SCHEMA_NAME}.service_orders
    ADD COLUMN IF NOT EXISTS warranty_days INT;

ALTER TABLE {SCHEMA_NAME}.service_orders
    ADD COLUMN IF NOT EXISTS linked_order_id UUID REFERENCES {SCHEMA_NAME}.service_orders(id);

ALTER TABLE {SCHEMA_NAME}.service_orders
    ADD COLUMN IF NOT EXISTS purchase_order_id UUID;

ALTER TABLE {SCHEMA_NAME}.service_orders
    ADD COLUMN IF NOT EXISTS technician_notes TEXT;

CREATE INDEX IF NOT EXISTS idx_service_orders_linked
    ON {SCHEMA_NAME}.service_orders (linked_order_id)
    WHERE linked_order_id IS NOT NULL;

-- 2. Reembolsos al cancelar órdenes con abonos.
CREATE TABLE IF NOT EXISTS {SCHEMA_NAME}.service_order_refunds (
    id UUID PRIMARY KEY,
    service_order_id UUID NOT NULL REFERENCES {SCHEMA_NAME}.service_orders(id) ON DELETE CASCADE,
    method VARCHAR(50) NOT NULL,
    amount DECIMAL(12, 2) NOT NULL,
    note VARCHAR(300),
    created_by UUID NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS idx_service_order_refunds_order
    ON {SCHEMA_NAME}.service_order_refunds (service_order_id);

-- 3. Catálogo de servicios frecuentes / mano de obra.
CREATE TABLE IF NOT EXISTS {SCHEMA_NAME}.service_catalog_items (
    id UUID PRIMARY KEY,
    name VARCHAR(200) NOT NULL,
    description VARCHAR(500),
    default_price DECIMAL(12, 2) NOT NULL DEFAULT 0,
    tax_rate DECIMAL(9, 4) NOT NULL DEFAULT 0,
    category VARCHAR(100),
    is_active BOOLEAN NOT NULL DEFAULT true,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at TIMESTAMPTZ
);
CREATE INDEX IF NOT EXISTS idx_service_catalog_active
    ON {SCHEMA_NAME}.service_catalog_items (is_active);

-- 4. Permiso services:reports (solo Propietario / Administrador).
INSERT INTO {SCHEMA_NAME}.permissions (id, module, action)
VALUES (gen_random_uuid(), 'services', 'reports')
ON CONFLICT (module, action) DO NOTHING;

INSERT INTO {SCHEMA_NAME}.role_permissions (role_id, permission_id)
SELECT r.id, p.id
FROM {SCHEMA_NAME}.roles r
CROSS JOIN {SCHEMA_NAME}.permissions p
WHERE p.module = 'services' AND p.action = 'reports'
  AND r.name IN ('Propietario', 'Administrador')
ON CONFLICT (role_id, permission_id) DO NOTHING;

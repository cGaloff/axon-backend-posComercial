-- Migración 019: módulo de órdenes de servicio (servicios técnicos).
--
-- Agrega al schema de cada tenant: la capability services_enabled, el directorio
-- de clientes, las órdenes con sus líneas/ficha/historial, la secuencia de
-- numeración (OS-xxxxxx) y los permisos + rol Técnico del módulo.
--
-- Es IDEMPOTENTE: tablas/columnas con IF NOT EXISTS, permisos/rol con
-- ON CONFLICT. Se puede correr varias veces sin duplicar nada. Reutiliza lo que
-- ya existe (productos como repuestos, facturación al entregar) — ver
-- REQUISITOS-servicios-tecnicos y DESIGN-service-orders.

-- 1. Capability: enciende/apaga el módulo por tenant.
ALTER TABLE {SCHEMA_NAME}.tenant_config
    ADD COLUMN IF NOT EXISTS services_enabled BOOLEAN NOT NULL DEFAULT false;

-- 2. Directorio de clientes (nuevo: el POS no tenía uno).
CREATE TABLE IF NOT EXISTS {SCHEMA_NAME}.service_customers (
    id UUID PRIMARY KEY,
    name VARCHAR(200) NOT NULL,
    document_number VARCHAR(30),
    email VARCHAR(200),
    phone VARCHAR(50),
    is_active BOOLEAN NOT NULL DEFAULT true,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at TIMESTAMPTZ
);

-- 3. Órdenes de servicio.
CREATE TABLE IF NOT EXISTS {SCHEMA_NAME}.service_orders (
    id UUID PRIMARY KEY,
    order_number VARCHAR(30) NOT NULL UNIQUE,
    status VARCHAR(30) NOT NULL,
    customer_id UUID REFERENCES {SCHEMA_NAME}.service_customers(id),
    customer_name VARCHAR(200) NOT NULL,
    customer_email VARCHAR(200),
    customer_phone VARCHAR(50),
    reported_problem TEXT NOT NULL,
    diagnosis TEXT,
    equipment_type VARCHAR(50),
    equipment_brand VARCHAR(100),
    equipment_model VARCHAR(100),
    equipment_serial VARCHAR(100),
    received_accessories TEXT,
    unlock_code VARCHAR(100),
    service_address VARCHAR(500),
    notes TEXT,
    assigned_user_id UUID,
    received_at TIMESTAMPTZ NOT NULL,
    promised_at TIMESTAMPTZ,
    delivered_at TIMESTAMPTZ,
    subtotal DECIMAL(12, 2) NOT NULL DEFAULT 0,
    tax_total DECIMAL(12, 2) NOT NULL DEFAULT 0,
    total DECIMAL(12, 2) NOT NULL DEFAULT 0,
    sale_id UUID,
    rejection_reason TEXT,
    cancel_reason TEXT,
    created_by UUID NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at TIMESTAMPTZ
,
    version INT NOT NULL DEFAULT 0
);
CREATE INDEX IF NOT EXISTS idx_service_orders_status ON {SCHEMA_NAME}.service_orders (status);
CREATE INDEX IF NOT EXISTS idx_service_orders_customer ON {SCHEMA_NAME}.service_orders (customer_id);
CREATE INDEX IF NOT EXISTS idx_service_orders_assigned ON {SCHEMA_NAME}.service_orders (assigned_user_id);

-- 4. Líneas (repuestos / mano de obra).
CREATE TABLE IF NOT EXISTS {SCHEMA_NAME}.service_order_items (
    id UUID PRIMARY KEY,
    service_order_id UUID NOT NULL REFERENCES {SCHEMA_NAME}.service_orders(id) ON DELETE CASCADE,
    item_type VARCHAR(20) NOT NULL,
    product_id UUID,
    description VARCHAR(300) NOT NULL,
    unit_price DECIMAL(12, 2) NOT NULL,
    quantity INT NOT NULL,
    tax_rate DECIMAL(9, 4) NOT NULL DEFAULT 0,
    line_subtotal DECIMAL(12, 2) NOT NULL,
    line_tax DECIMAL(12, 2) NOT NULL,
    line_total DECIMAL(12, 2) NOT NULL,
    show_on_report BOOLEAN NOT NULL DEFAULT true,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS idx_service_order_items_order ON {SCHEMA_NAME}.service_order_items (service_order_id);

-- 5. Ficha de inspección (ingreso vs entrega).
CREATE TABLE IF NOT EXISTS {SCHEMA_NAME}.service_order_inspection_points (
    id UUID PRIMARY KEY,
    service_order_id UUID NOT NULL REFERENCES {SCHEMA_NAME}.service_orders(id) ON DELETE CASCADE,
    key VARCHAR(50) NOT NULL,
    label VARCHAR(100) NOT NULL,
    sort_order INT NOT NULL,
    ingreso_result VARCHAR(20) NOT NULL,
    ingreso_observation VARCHAR(300),
    entrega_result VARCHAR(20) NOT NULL,
    entrega_observation VARCHAR(300)
);
CREATE INDEX IF NOT EXISTS idx_service_inspection_order ON {SCHEMA_NAME}.service_order_inspection_points (service_order_id);

-- 6. Historial de estados.
CREATE TABLE IF NOT EXISTS {SCHEMA_NAME}.service_order_status_history (
    id UUID PRIMARY KEY,
    service_order_id UUID NOT NULL REFERENCES {SCHEMA_NAME}.service_orders(id) ON DELETE CASCADE,
    from_status VARCHAR(30),
    to_status VARCHAR(30) NOT NULL,
    changed_by_user_id UUID NOT NULL,
    note TEXT,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS idx_service_history_order ON {SCHEMA_NAME}.service_order_status_history (service_order_id);

-- 6b. Abonos/anticipos sobre la orden (saldo a la entrega).
CREATE TABLE IF NOT EXISTS {SCHEMA_NAME}.service_order_payments (
    id UUID PRIMARY KEY,
    service_order_id UUID NOT NULL REFERENCES {SCHEMA_NAME}.service_orders(id) ON DELETE CASCADE,
    method VARCHAR(50) NOT NULL,
    amount DECIMAL(12, 2) NOT NULL,
    note VARCHAR(300),
    created_by UUID NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS idx_service_order_payments_order ON {SCHEMA_NAME}.service_order_payments (service_order_id);

-- 7. Consecutivo de orden (OS-xxxxxx), atómico por tenant.
ALTER TABLE {SCHEMA_NAME}.service_orders ADD COLUMN IF NOT EXISTS version INT NOT NULL DEFAULT 0;

CREATE SEQUENCE IF NOT EXISTS {SCHEMA_NAME}.service_order_number_seq START 1;

-- 8. Permisos del módulo (idempotente por UNIQUE(module, action)).
INSERT INTO {SCHEMA_NAME}.permissions (id, module, action)
VALUES
    (gen_random_uuid(), 'services', 'read'),
    (gen_random_uuid(), 'services', 'write'),
    (gen_random_uuid(), 'services', 'approve'),
    (gen_random_uuid(), 'services', 'deliver')
ON CONFLICT (module, action) DO NOTHING;

-- 9. Rol Técnico (idempotente por name UNIQUE).
INSERT INTO {SCHEMA_NAME}.roles (id, name, is_system, description, max_discount_percentage)
VALUES (gen_random_uuid(), 'Técnico', true, 'Registra y trabaja órdenes de servicio', NULL)
ON CONFLICT (name) DO NOTHING;

-- 10. Asignaciones:
--   Propietario y Administrador -> todos los services:*
--   Técnico -> services:read, services:write (no entrega/cobra ni aprueba) + inventory:read
INSERT INTO {SCHEMA_NAME}.role_permissions (role_id, permission_id)
SELECT r.id, p.id
FROM {SCHEMA_NAME}.roles r
CROSS JOIN {SCHEMA_NAME}.permissions p
WHERE
    (r.name IN ('Propietario', 'Administrador') AND p.module = 'services')
    OR (r.name = 'Técnico' AND p.module = 'services' AND p.action IN ('read', 'write'))
    OR (r.name = 'Técnico' AND p.module = 'inventory' AND p.action = 'read')
ON CONFLICT (role_id, permission_id) DO NOTHING;

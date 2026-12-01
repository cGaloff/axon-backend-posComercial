-- Migración 023: descuento por línea en órdenes de servicio.
--
-- Permite registrar descuentos (por monto fijo o porcentaje) en cada línea
-- de una orden de servicio, para cubrir regateos y negociaciones sin dejar
-- huecos contables.
--
-- Reemplazar {SCHEMA_NAME} por el schema del tenant antes de ejecutar.

ALTER TABLE {SCHEMA_NAME}.service_order_items
    ADD COLUMN IF NOT EXISTS discount DECIMAL(12, 2) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS discount_percentage DECIMAL(9, 4);

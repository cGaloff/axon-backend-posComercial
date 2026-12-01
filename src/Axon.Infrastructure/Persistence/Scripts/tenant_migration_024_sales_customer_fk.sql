-- Migración 024: FK de ventas a directorio de clientes.
--
-- Vincula sales.customer_id al directorio unificado de clientes
-- (service_customers). Las ventas existentes tienen customer_id = NULL
-- (consumidor final), lo cual es compatible con la FK nullable.
--
-- Reemplazar {SCHEMA_NAME} por el schema del tenant antes de ejecutar.

ALTER TABLE {SCHEMA_NAME}.sales
    ADD CONSTRAINT sales_customer_id_fkey
    FOREIGN KEY (customer_id) REFERENCES {SCHEMA_NAME}.service_customers(id)
    ON DELETE SET NULL;

CREATE INDEX IF NOT EXISTS idx_sales_customer ON {SCHEMA_NAME}.sales (customer_id)
    WHERE customer_id IS NOT NULL;

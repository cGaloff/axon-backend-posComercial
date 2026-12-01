-- Migración 025: Plantilla personalizable de mensaje WhatsApp por tenant.
--
-- Permite a cada negocio editar el mensaje que se envía al cliente cuando
-- su orden de servicio está lista. Placeholders: {nombre}, {orden}, {negocio}.
-- NULL = usa la plantilla por defecto del sistema.
--
-- Reemplazar {SCHEMA_NAME} por el schema del tenant antes de ejecutar.

ALTER TABLE {SCHEMA_NAME}.tenant_config
    ADD COLUMN IF NOT EXISTS whatsapp_message_template VARCHAR(1000) NULL;

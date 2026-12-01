-- Migration 026: Ensure Administrador role has inventory:approve_movements
-- For tenants created before migration 009, or where the seed didn't include it.

INSERT INTO {SCHEMA_NAME}.role_permissions (role_id, permission_id)
SELECT r.id, p.id
FROM {SCHEMA_NAME}.roles r
CROSS JOIN {SCHEMA_NAME}.permissions p
WHERE r.name = 'Administrador'
  AND p.module = 'inventory'
  AND p.action = 'approve_movements'
  AND NOT EXISTS (
      SELECT 1 FROM {SCHEMA_NAME}.role_permissions rp
      WHERE rp.role_id = r.id AND rp.permission_id = p.id
  );

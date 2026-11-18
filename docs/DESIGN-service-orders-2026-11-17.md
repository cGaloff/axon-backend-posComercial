# Módulo de Órdenes de Servicio — Contrato de API v1 (borrador) — 2026-11-17

Diseño del nuevo módulo de **servicios técnicos** (reparación de equipos y
servicios generales: fumigación, carpintería, etc.) sobre el backend actual.

Decisiones ya tomadas:
- **No es un microservicio aparte.** Es un módulo dentro de este backend, en el
  mismo schema del tenant, encendido por una capability. Reutiliza inventario,
  clientes, auth, roles, ventas e impuestos.
- **Sujeto flexible:** descripción libre + campos de equipo opcionales.
- **Entregar genera una venta** con el motor actual (ventas/impuestos/pagos/PDF).
- **Máquina de estados fija en v1**, configurable en v2.

Shape de siempre: `{ "success", "message", "data", "errors" }`. Todo autenticado
lleva `Authorization: Bearer` + `X-Tenant-Slug`. Los 403 traen `code`
(`FORBIDDEN` por permiso; `TENANT_SUSPENDED`/`SUBSCRIPTION_EXPIRED` por bloqueo).

> Estado: **borrador para revisión**. Nada de esto está construido todavía.
>
> ⚠️ **Pendiente de actualizar (2026-11-17):** los requerimientos crecieron
> (ver `REQUISITOS-servicios-tecnicos-2026-11-17.md`). Faltan reflejar en este
> contrato: ficha de inspección con estados ingreso/entrega y plantillas por tipo
> de equipo; contacto del cliente en la orden; precio/descripción editables por
> línea y bandera "mostrar en informe"; marca del repuesto; endpoint de **informe
> PDF**; y **notificación** al cliente (correo/WhatsApp) al quedar lista. Se
> incorpora al aprobar los requerimientos.

---

## 1. Activación del módulo (capability)

- Nueva columna en el schema del tenant: `tenant_config.services_enabled BOOLEAN NOT NULL DEFAULT false`.
- Un negocio solo-retail la deja en `false`; uno de servicios la pone en `true`;
  uno mixto también `true`. Una "empresa solo de servicios" es lo mismo con los
  módulos de retail ocultos en el frontend (el backend no cambia).
- Se expone para que el frontend sepa qué mostrar:
  - en `GET /api/tenants/profile` → nuevo campo `servicesEnabled`.
  - en el login → se refleja en `permissions` (si no tiene `services:*`, no hay módulo).
- Quién la activa (owner manual vs add-on pagado en `axon_payments`) es decisión
  comercial posterior; **no bloquea** este contrato. Por ahora: la enciende el
  Propietario desde configuración (permiso `configuration:write`).

## 2. Permisos y rol nuevos

Siguiendo el patrón de `tenant_seed.sql` (módulo/acción + `isAssignable`):

| Permiso | Para qué |
|---|---|
| `services:read` | Ver órdenes, su detalle e historial |
| `services:write` | Crear/editar órdenes, agregar líneas, diagnosticar, asignar técnico, mover estados operativos |
| `services:approve` | Registrar la aprobación/rechazo de la cotización por el cliente |
| `services:deliver` | Entregar la orden (genera la venta) |

Rol nuevo **Técnico** (`isAssignable: true`): `services:read`, `services:write`,
`inventory:read`, `customers:read`. Propietario y Administrador reciben todos los
`services:*`. (Ajustable; es el default propuesto.)

## 3. Máquina de estados

Estados:
`recibido → en_diagnostico → cotizado → aprobado | rechazado`
`aprobado → en_reparacion ⇄ espera_repuesto → listo → entregado → cerrado`
`cancelado` (desde cualquier estado anterior a `entregado`).

| Desde | A | Permiso | Guarda / efecto |
|---|---|---|---|
| recibido | en_diagnostico | services:write | — |
| en_diagnostico | cotizado | services:write | exige diagnóstico + al menos una línea |
| cotizado | aprobado | services:approve | registra quién aprobó y cuándo |
| cotizado | rechazado | services:approve | motivo obligatorio |
| aprobado | en_reparacion | services:write | — |
| en_reparacion | espera_repuesto | services:write | nota obligatoria |
| espera_repuesto | en_reparacion | services:write | — |
| en_reparacion | listo | services:write | — |
| listo | entregado | services:deliver | **genera la venta**; exige método de pago |
| entregado | cerrado | services:write | — |
| (cualquiera < entregado) | cancelado | services:write | motivo obligatorio; libera stock reservado |

Reglas en el dominio (`ServiceOrder`), no en el controlador. Toda transición
queda en `service_order_status_history` (quién, cuándo, de→a, nota).

`GET /api/service-orders/statuses` devuelve el catálogo de estados y transiciones
válidas desde cada uno, para que el frontend pinte los botones sin hardcodear.

## 4. Entidades (schema del tenant, script 0xx idempotente)

```
service_orders
  id, order_number (correlativo legible por tenant), customer_id (FK clientes, opcional),
  status, reported_problem, diagnosis (null),
  -- equipo opcional
  equipment_type, equipment_brand, equipment_model, equipment_serial, received_accessories,
  -- servicio general
  service_address (null), notes (null),
  assigned_user_id (técnico, FK users, null),
  received_at, promised_at (null), delivered_at (null),
  subtotal, tax_total, total,            -- calculados desde las líneas
  sale_id (null),                        -- venta generada al entregar
  rejection_reason (null), created_at, updated_at

service_order_items
  id, service_order_id (FK),
  item_type ('part' | 'labor'),
  product_id (null si labor), description, quantity, unit_price, tax_rate, line_total,
  created_at

service_order_status_history
  id, service_order_id (FK), from_status (null en creación), to_status,
  changed_by_user_id, note (null), created_at
```

- Las líneas `part` referencian `products`: descuentan stock al **entregar** (no al
  agregarlas), heredan costo e impuesto del producto.
- Totales se recalculan desde las líneas; impuestos reutilizan la lógica actual.
- No se crea tabla de "equipo": en v1 van columnas opcionales en la orden.

## 5. Endpoints

Base: `/api/service-orders`. Todos exigen el tenant con `services_enabled = true`
(si no, 403 `FORBIDDEN`).

| Método | Ruta | Permiso | Qué hace |
|---|---|---|---|
| GET | `/api/service-orders` | services:read | Lista con filtros: `status`, `assignedUserId`, `customerId`, `from`, `to`, `q`, paginado |
| POST | `/api/service-orders` | services:write | Crea la orden (estado `recibido`) |
| GET | `/api/service-orders/{id}` | services:read | Detalle con líneas e historial |
| PATCH | `/api/service-orders/{id}` | services:write | Edita cabecera (solo en `recibido`/`en_diagnostico`) |
| POST | `/api/service-orders/{id}/diagnosis` | services:write | Fija diagnóstico |
| POST | `/api/service-orders/{id}/items` | services:write | Agrega línea (part/labor) |
| DELETE | `/api/service-orders/{id}/items/{itemId}` | services:write | Quita línea (antes de entregar) |
| POST | `/api/service-orders/{id}/assign` | services:write | Asigna técnico |
| POST | `/api/service-orders/{id}/transition` | según tabla §3 | Cambia de estado: `{ toStatus, note? }` |
| POST | `/api/service-orders/{id}/deliver` | services:deliver | Entrega → genera la venta: `{ paymentMethod, payments? }` |
| GET | `/api/service-orders/{id}/history` | services:read | Historial de estados |
| GET | `/api/service-orders/statuses` | services:read | Catálogo de estados y transiciones |

Aprobar/rechazar la cotización se hacen con `/transition` (`toStatus: "aprobado"`
o `"rechazado"`), que exige `services:approve` por la tabla §3.

## 6. DTOs principales

**Crear orden** — `POST /api/service-orders`
```jsonc
{
  "customerId": "uuid | null",
  "reportedProblem": "No enciende",
  "equipment": {                       // todo opcional
    "type": "Celular", "brand": "Samsung", "model": "A54",
    "serial": "IMEI...", "receivedAccessories": "Cargador y funda"
  },
  "serviceAddress": null,              // para servicios sin equipo
  "promisedAt": "2026-11-20T00:00:00Z",
  "assignedUserId": "uuid | null",
  "notes": null
}
```

**Agregar línea** — `POST /api/service-orders/{id}/items`
```jsonc
// Repuesto (descuenta stock al entregar)
{ "itemType": "part",  "productId": "uuid", "quantity": 1, "unitPrice": 85000 }
// Mano de obra (sin inventario)
{ "itemType": "labor", "description": "Cambio de pantalla", "quantity": 1, "unitPrice": 40000 }
```

**Entregar** — `POST /api/service-orders/{id}/deliver`
```jsonc
{ "paymentMethod": "efectivo", "payments": [ { "method": "efectivo", "amount": 125000 } ] }
// Respuesta: la orden pasa a "entregado", se descuenta stock y data.saleId apunta
// a la venta/factura creada con el motor actual.
```

**Detalle** — `GET /api/service-orders/{id}` → `data`
```jsonc
{
  "id": "uuid", "orderNumber": "OS-000123", "status": "en_reparacion",
  "customer": { "id": "uuid", "name": "Juan Pérez" } ,
  "reportedProblem": "...", "diagnosis": "...",
  "equipment": { "type": "...", "brand": "...", "model": "...", "serial": "...", "receivedAccessories": "..." },
  "serviceAddress": null, "assignedUser": { "id": "uuid", "fullName": "..." },
  "receivedAt": "...", "promisedAt": "...", "deliveredAt": null,
  "items": [ { "id": "uuid", "itemType": "part", "productId": "uuid", "description": "Pantalla A54", "quantity": 1, "unitPrice": 85000, "taxRate": 19, "lineTotal": 101150 } ],
  "subtotal": 125000, "taxTotal": 23750, "total": 148750,
  "saleId": null,
  "allowedTransitions": [ "espera_repuesto", "listo", "cancelado" ]
}
```

## 7. Reutilización (no se reconstruye)

| Ya existe | Cómo lo usa el módulo |
|---|---|
| `products` / inventario / stock / costo | Líneas `part`; descuento de stock al entregar |
| Clientes | `customerId` de la orden |
| Ventas / impuestos / pagos / ticket-PDF | `deliver` crea la venta; `saleId` la vincula |
| Roles/permisos + seed + `isAssignable` | `services:*` y rol Técnico |
| Auditoría, auth, refresh, resolución de tenant | Sin cambios |
| Migración master EF (auto) + tenant 0xx (manual) | Tablas nuevas y `services_enabled` van en script 0xx |

## 8. Fuera de alcance en v1 (anotado para v2)

- Máquina de estados configurable por tenant.
- Fotos/adjuntos de la orden.
- Firma del cliente y comprobante de recepción.
- SLA / alertas por `promisedAt` vencido.
- Portal público de seguimiento ("¿cómo va mi reparación?").

## 9. Orden de construcción propuesto (cuando se dé luz verde)

1. Dominio: `ServiceOrder` (agregado + máquina de estados) y value objects, con tests.
2. Script 0xx del schema + actualización de `tenant_schema_template.sql` + seed de permisos/rol.
3. Application: commands/queries + validators.
4. API: controllers + DTOs de §5/§6.
5. Integración con ventas en `deliver`.
6. Capability en `tenant_config` y exposición en profile/login.
```

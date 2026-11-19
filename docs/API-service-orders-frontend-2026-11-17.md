# API de Órdenes de Servicio — Contrato para Frontend — 2026-11-17

Contrato de los endpoints del módulo de **servicios técnicos**. Pensado para que
el frontend empiece a construir contra algo fijo. Requisitos funcionales en
`REQUISITOS-servicios-tecnicos-2026-11-17.md`.

> Estado: **backend en construcción**. Los contratos de abajo (rutas, campos,
> valores) son los definitivos; la implementación se está terminando. Si algo
> cambia, se avisa aquí.

---

## 0. Convenciones

- Envelope de siempre: `{ "success", "message", "data", "errors" }`. Campos en
  **camelCase**.
- Todo requiere `Authorization: Bearer <accessToken>` + `X-Tenant-Slug: <slug>`.
- **Enums en el wire:** se serializan por su **nombre** tal cual (PascalCase),
  igual que el resto del API (p. ej. el estado de una venta es `"Completed"`).
  Los valores exactos están en §2.
- **Errores de validación:** `400` con `message` = primer error legible y la
  lista en `errors`.
- **Conflicto de concurrencia:** `409` si dos operaciones tocan la misma orden
  a la vez (p. ej. doble clic en entregar). Mostrar el `message` y recargar.
- **403 con `code`** (ya implementado en el backend):
  - `TENANT_SUSPENDED` / `SUBSCRIPTION_EXPIRED` → negocio bloqueado (ir a `/bloqueado`).
  - `FORBIDDEN` → sin permiso **o** módulo de servicios apagado para el negocio
    (mostrar el `message`, no redirigir).

## 1. Activación del módulo

El módulo puede estar apagado para un negocio. El frontend sabe si mostrarlo por:
- `GET /api/tenants/profile` → `data.servicesEnabled` (bool).
- Los `permissions` del login: si no hay `services:*`, no hay módulo.

Si el módulo está apagado, los endpoints de abajo responden `403 FORBIDDEN`
(con `code: "FORBIDDEN"` y el mensaje "El módulo de servicios no está activo
para este negocio.").

**Activar/desactivar** (solo Propietario, permiso `configuration:write`):
```
PUT /api/tenants/services-module
{ "enabled": true }
```

**Permisos** (vienen en `permissions` del login):
`services:read` (ver) · `services:write` (operar) · `services:approve` (aprobar
o rechazar la cotización) · `services:deliver` (entregar y cobrar).

## 2. Enums (valores exactos del wire)

**Estado de la orden** (`status`):
`"Recibido"` · `"EnDiagnostico"` · `"Cotizado"` · `"Aprobado"` · `"Rechazado"` ·
`"EnReparacion"` · `"EsperaRepuesto"` · `"Listo"` · `"Entregado"` · `"Cerrado"` ·
`"Cancelado"`

**Tipo de línea** (`itemType`): `"Part"` (repuesto) · `"Labor"` (mano de obra).

**Resultado de inspección** (`ingresoResult` / `entregaResult`):
`"SinProbar"` · `"Correcto"` · `"ConFalla"`.

**Tipos de equipo con plantilla:** `"celular"`, `"computador"`, `"tv"`,
`"consola"`, `"generico"` (ver §7).

## 3. Máquina de estados

El avance entre estados es controlado; solo se permiten estas transiciones.
`POST /api/service-orders/{id}/transition` las ejecuta (menos la entrega, que es
su propio endpoint).

| Desde | A | Permiso | Requiere |
|---|---|---|---|
| Recibido | EnDiagnostico | services:write | — |
| EnDiagnostico | Cotizado | services:write | diagnóstico + ≥1 línea |
| Cotizado | Aprobado | services:approve | — |
| Cotizado | Rechazado | services:approve | `note` (motivo) |
| Aprobado | EnReparacion | services:write | — |
| EnReparacion | EsperaRepuesto | services:write | `note` |
| EsperaRepuesto | EnReparacion | services:write | — |
| EnReparacion | Listo | services:write | — |
| Listo | **Entregado** | services:deliver | usar `/deliver` (ver §6) |
| Rechazado | **Entregado** | services:deliver | usar `/deliver` |
| Entregado | Cerrado | services:write | — |
| (cualquiera < Entregado) | Cancelado | services:write | `note` (motivo) |

Al pasar a **Listo** se dispara la notificación al cliente (§6.3).
`GET /api/service-orders/statuses` devuelve este catálogo; cada orden trae además
`allowedTransitions` con los estados válidos desde su estado actual.

## 4. Clientes (directorio)

| Método | Ruta | Permiso | Qué hace |
|---|---|---|---|
| GET | `/api/service-customers?q=&includeInactive=` | services:read | Lista/busca clientes |
| POST | `/api/service-customers` | services:write | Crea cliente |
| GET | `/api/service-customers/{id}` | services:read | Detalle + sus órdenes |
| PUT | `/api/service-customers/{id}` | services:write | Edita contacto |

**Cliente (`data`)**
```jsonc
{ "id": "uuid", "name": "Juan Pérez", "documentNumber": "123456", 
  "email": "juan@correo.com", "phone": "+57 300 000 0000", "isActive": true,
  "createdAt": "2026-11-17T10:00:00Z" }
```
`documentNumber`, `email`, `phone` pueden venir `null`.

**Crear/editar** — body: `{ "name", "documentNumber?", "email?", "phone?" }`.
`name` obligatorio.

## 5. Órdenes — consulta y edición

| Método | Ruta | Permiso | Qué hace |
|---|---|---|---|
| GET | `/api/service-orders` | services:read | Lista con filtros (§5.1) |
| GET | `/api/service-orders/summary` | services:read | Conteos por estado + vencidas (tablero) |
| POST | `/api/service-orders` | services:write | Crea la orden (§5.2) |
| GET | `/api/service-orders/{id}` | services:read | Detalle completo (§5.3) |
| PATCH | `/api/service-orders/{id}` | services:write | Edita cabecera: `customerName` (oblig.), `customerEmail`, `customerPhone`, `equipment{}`, `serviceAddress`, `notes`, `promisedAt` (solo antes de entregar) |
| POST | `/api/service-orders/{id}/diagnosis` | services:write | `{ "diagnosis": "..." }` |
| POST | `/api/service-orders/{id}/assign` | services:write | `{ "assignedUserId": "uuid" }` |
| POST | `/api/service-orders/{id}/items` | services:write | Agrega línea (§5.4) |
| PUT | `/api/service-orders/{id}/items/{itemId}` | services:write | Edita línea (§5.4) |
| DELETE | `/api/service-orders/{id}/items/{itemId}` | services:write | Quita línea |
| POST | `/api/service-orders/{id}/inspection` | services:write | Registra ficha (§5.5) |
| POST | `/api/service-orders/{id}/inspection-points` | services:write | Agrega un punto a mano: `{ "label": "..." }` → devuelve la `key` generada |
| POST | `/api/service-orders/{id}/transition` | según §3 | Cambia de estado |
| POST | `/api/service-orders/{id}/payments` | services:deliver | Abono/anticipo: `{ "method": "Cash", "amount": 15000, "note": null }` |
| POST | `/api/service-orders/{id}/deliver` | services:deliver | Entrega → venta (§6) |
| GET | `/api/service-orders/{id}/history` | services:read | Historial de estados |
| GET | `/api/service-orders/{id}/report` | services:read | Informe PDF (§6.2) |
| GET | `/api/service-orders/{id}/whatsapp-link` | services:read | Enlace wa.me (§6.3) |
| GET | `/api/service-orders/statuses` | services:read | Catálogo de estados |
| GET | `/api/service-orders/inspection-templates` | services:read | Plantillas de ficha (§7) |
| GET | `/api/service-orders/technicians` | services:write | Técnicos asignables: `[{ id, fullName }]` |

### 5.1 Lista — `GET /api/service-orders`
Query params (todos opcionales): `status`, `assignedUserId`, `customerId`,
`from` (ISO), `to` (ISO), `q` (texto: número de orden, cliente, teléfono, equipo),
`overdue` (true = solo vencidas: `promisedAt` pasado y sin entregar),
`page` (default 1), `pageSize` (default 20).

**Tablero** — `GET /api/service-orders/summary`:
```jsonc
"data": {
  "byStatus": [ { "status": "Recibido", "count": 3 }, { "status": "EnReparacion", "count": 5 } /* todos los estados, 0 incluido */ ],
  "overdue": 2,     // vencidas y sin entregar
  "openTotal": 11   // órdenes abiertas (no Entregado/Cerrado/Cancelado)
}
```
```jsonc
"data": {
  "items": [ {
    "id": "uuid", "orderNumber": "OS-000123", "status": "EnReparacion",
    "customerName": "Juan Pérez", "equipmentLabel": "celular SAMSUNG A54",
    "assignedUserName": "Técnico 1", "total": 148750,
    "receivedAt": "2026-11-17T10:00:00Z", "promisedAt": "2026-11-20T00:00:00Z"
  } ],
  "totalCount": 37, "page": 1, "pageSize": 20, "totalPages": 2
}
```

### 5.2 Crear — `POST /api/service-orders`
```jsonc
{
  "customerId": "uuid | null",     // si null, se usan los campos customer* de abajo
  "customerName": "Juan Pérez",    // obligatorio si no hay customerId
  "customerEmail": "juan@correo.com | null",
  "customerPhone": "+57 300 000 0000 | null",
  "reportedProblem": "No enciende",          // obligatorio
  "equipment": {                              // opcional (equipos)
    "type": "celular", "brand": "Samsung", "model": "A54",
    "serial": "IMEI...", "receivedAccessories": "Cargador", "unlockCode": "1234"
  },
  "serviceAddress": null,                      // para servicios sin equipo
  "notes": null,
  "promisedAt": "2026-11-20T00:00:00Z | null",
  "assignedUserId": "uuid | null"
}
```
- Si `equipment.type` es una plantilla conocida (§7), la orden **nace con la
  ficha de inspección** cargada con esos puntos en `SinProbar`.
- `unlockCode` = PIN/patrón del equipo si hace falta probarlo. **No** mandar
  contraseñas de cuentas del cliente.
- `brand` se guarda en MAYÚSCULAS.
- Respuesta: la orden creada (§5.3).

### 5.3 Detalle — `GET /api/service-orders/{id}`
```jsonc
"data": {
  "id": "uuid", "orderNumber": "OS-000123", "status": "EnReparacion",
  "customer": { "id": "uuid | null", "name": "Juan Pérez",
                "email": "juan@correo.com", "phone": "+57 300 000 0000" },
  "reportedProblem": "No enciende", "diagnosis": "Pantalla dañada",
  "equipment": { "type": "celular", "brand": "SAMSUNG", "model": "A54",
                 "serial": "IMEI...", "receivedAccessories": "Cargador",
                 "unlockCode": "1234" },
  "serviceAddress": null, "notes": null,
  "assignedUser": { "id": "uuid", "fullName": "Técnico 1" },
  "receivedAt": "...", "promisedAt": "...", "deliveredAt": null,
  "items": [ {
    "id": "uuid", "itemType": "Part", "productId": "uuid",
    "description": "Pantalla A54", "quantity": 1, "unitPrice": 100000,
    "taxRate": 19, "lineSubtotal": 100000, "lineTax": 19000, "lineTotal": 119000,
    "showOnReport": true
  } ],
  "subtotal": 125000, "taxTotal": 23750, "total": 148750,
  "totalPaid": 15000, "balanceDue": 133750,
  "payments": [ { "id": "uuid", "method": "Cash", "amount": 15000, "note": "Anticipo", "createdAt": "..." } ],
  "inspection": [ {
    "key": "pantalla", "label": "Pantalla/Táctil",
    "ingresoResult": "ConFalla", "ingresoObservation": "Manchas",
    "entregaResult": "SinProbar", "entregaObservation": null
  } ],
  "saleId": null,
  "rejectionReason": null, "cancelReason": null,
  "allowedTransitions": [ "EsperaRepuesto", "Listo", "Cancelado" ],
  "createdAt": "..."
}
```

### 5.4 Líneas — agregar / editar
Agregar (`POST .../items`):
```jsonc
// Repuesto (descuenta stock al entregar; productId obligatorio)
{ "itemType": "Part",  "productId": "uuid", "description": "Pantalla A54",
  "quantity": 1, "unitPrice": 100000, "taxRate": 19, "showOnReport": true }
// Mano de obra (sin inventario; productId null)
{ "itemType": "Labor", "description": "Cambio de pantalla",
  "quantity": 1, "unitPrice": 40000, "taxRate": 0, "showOnReport": true }
```
Editar (`PUT .../items/{itemId}`): mismo body sin `itemType`/`productId`
(`description`, `quantity`, `unitPrice`, `taxRate`, `showOnReport`). Precio y
descripción son libres (RF-17). `showOnReport=false` oculta la línea del informe.
Tras agregar/editar/quitar, el total se recalcula y vuelve en la orden.

**Marca del repuesto (RF-18):** los productos ya se pueden filtrar por el
atributo `marca` en `GET /api/inventory/products`. Para sugerir marcas ya
registradas (y evitar duplicados) al cargar un producto, usar
`GET /api/inventory/products/attribute-values?key=marca` → lista de marcas en
MAYÚSCULAS sin repetir.

### 5.5 Ficha de inspección — `POST .../inspection`
```jsonc
{ "phase": "ingreso",            // "ingreso" | "entrega"
  "points": [
    { "key": "pantalla", "result": "ConFalla", "observation": "Manchas" },
    { "key": "enciende", "result": "Correcto", "observation": null }
  ] }
```
Registra el resultado de uno o varios puntos en esa fase. Las `key` salen de la
plantilla (§7) o de la ficha que trae la orden.

## 6. Entrega, informe y notificación

### 6.1 Entregar — `POST /api/service-orders/{id}/deliver`
Permiso `services:deliver`. Solo desde `Listo` o `Rechazado`. Genera la venta y
la factura con el motor actual y descuenta stock de los repuestos. **No** exige
caja abierta ni `cashRegisterId` (usa la caja por defecto).
```jsonc
{ "payments": [ { "method": "Cash", "amount": 148750, "amountTendered": 150000 } ],
  "note": null }
```
- `method`: `"Cash"` | `"Card"` | `"Transfer"` | `"Credit"`. Los `payments` de
  este request son el **saldo** a cobrar al entregar: los abonos ya registrados
  (§payments) se suman solos. La suma (abonos + estos pagos) debe igualar el
  total (tolerancia 1 centavo); si no, 400. Si el abono ya cubre el total,
  `payments` puede ir vacío.
- Respuesta `data`:
  ```jsonc
  { "orderId": "uuid", "saleId": "uuid", "invoiceNumber": 1234, "total": 148750 }
  ```
  La orden queda en `Entregado` con `saleId` apuntando a la venta.
- La factura **discrimina el IVA**: la tasa de cada línea se registra como IVA
  del negocio y se desglosa (base + IVA) en la factura, igual que una venta.

### 6.2 Informe — `GET /api/service-orders/{id}/report`
Devuelve el **PDF** del servicio (`application/pdf`): equipo, ficha ingreso vs
entrega, trabajos y repuestos **con `showOnReport=true`**, y totales. Es distinto
de la factura de la venta.

### 6.3 Notificación al cliente
- Al pasar la orden a **Listo**, el backend **envía correo automático** al
  `customerEmail` (si existe) con el aviso y el informe.
- **WhatsApp asistido:** `GET /api/service-orders/{id}/whatsapp-link` devuelve
  ```jsonc
  { "whatsappLink": "https://wa.me/57300...?text=...", "hasPhone": true }
  ```
  El frontend abre ese enlace para que el técnico envíe el mensaje desde su
  WhatsApp. (WhatsApp automático por API = v2.)

## 7. Plantillas de inspección — `GET /api/service-orders/inspection-templates`
```jsonc
"data": [
  { "type": "celular", "points": [
      { "key": "enciende", "label": "Enciende" },
      { "key": "pantalla", "label": "Pantalla/Táctil" }
      /* … */ ] },
  { "type": "tv", "points": [ /* Encendido, Imagen, Sonido, HDMI 1–4, … */ ] }
  /* computador, consola, generico (sin puntos) */
]
```
Sirve para pintar la ficha al elegir el tipo de equipo. En v1 son fijas.

## 8. Notas para QA / integración
1. Módulo apagado → 403 `FORBIDDEN` en todos estos endpoints.
2. Crear orden con `equipment.type` conocido → la ficha nace precargada.
3. Cotizar sin diagnóstico o sin líneas → 400 con mensaje claro.
4. Transición inválida (p. ej. Recibido→Listo) → 400.
5. Entregar → aparece `saleId`; stock de repuestos baja; se puede bajar el PDF.
6. Marca (de equipo y de repuesto) siempre en MAYÚSCULAS.
```

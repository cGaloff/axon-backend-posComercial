# API de Órdenes de Servicio — Contrato para Frontend — 2026-11-19

Contrato de los endpoints del módulo de **servicios técnicos**. Pensado para que
el frontend empiece a construir contra algo fijo.

> Estado: **backend implementado** en branch `feature/service-orders`.
> Actualizado 2026-11-19 con: abonos/reembolsos, garantía/reingreso, link a
> orden de compra, catálogo de servicios, reportes, WhatsApp automático, alertas
> SLA, control de roles por técnico, y verificación de email.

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

| Permiso | Quién lo tiene | Qué cubre |
|---|---|---|
| `services:read` | Propietario, Administrador, Técnico | Ver órdenes, catálogo, plantillas |
| `services:write` | Propietario, Administrador, Técnico | Crear/editar órdenes, operar |
| `services:approve` | Propietario, Administrador | Aprobar/rechazar cotizaciones |
| `services:deliver` | Propietario, Administrador | Entregar, cobrar, registrar abonos |
| `services:reports` | Propietario, Administrador | Reportes de ingresos, técnicos, aprobación |

**Nota sobre el rol Técnico:** el Técnico ve **solo sus órdenes asignadas**
(listado, detalle, tablero). El Propietario/Administrador ve todas. El filtrado
es automático en el backend — el frontend no necesita pasar
`assignedUserId` manualmente para el técnico.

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

**Método de pago** (`PaymentMethod`):
Los mismos del módulo de ventas (`"Cash"`, `"Card"`, `"Transfer"`, `"Credit"`).

## 3. Máquina de estados

El avance entre estados es controlado; solo se permiten estas transiciones.
`POST /api/service-orders/{id}/transition` las ejecuta (menos la entrega y la
cancelación, que son sus propios endpoints).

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
| (cualquiera < Entregado) | **Cancelado** | services:write | usar `/cancel` (ver §6.4) |

Al pasar a **Listo** se dispara la notificación al cliente (email + WhatsApp si
está configurado — §6.3).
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
| GET | `/api/service-orders/summary` | services:read | Tablero: conteos por estado (§5.1.1) |
| POST | `/api/service-orders` | services:write | Crea la orden (§5.2) |
| GET | `/api/service-orders/{id}` | services:read | Detalle completo (§5.3) |
| PATCH | `/api/service-orders/{id}` | services:write | Edita cabecera (solo antes de entregar) |
| POST | `/api/service-orders/{id}/diagnosis` | services:write | `{ "diagnosis": "..." }` |
| POST | `/api/service-orders/{id}/technician-notes` | services:write | Observaciones del técnico (§5.7) |
| POST | `/api/service-orders/{id}/assign` | services:write | `{ "assignedUserId": "uuid" }` |
| POST | `/api/service-orders/{id}/items` | services:write | Agrega línea (§5.4) |
| PUT | `/api/service-orders/{id}/items/{itemId}` | services:write | Edita línea (§5.4) |
| DELETE | `/api/service-orders/{id}/items/{itemId}` | services:write | Quita línea |
| POST | `/api/service-orders/{id}/inspection` | services:write | Registra ficha (§5.5) |
| POST | `/api/service-orders/{id}/inspection-points` | services:write | Agrega punto manual (§5.5.1) |
| POST | `/api/service-orders/{id}/transition` | según §3 | Cambia de estado |
| POST | `/api/service-orders/{id}/payments` | services:deliver | Registra abono/anticipo (§5.6) |
| POST | `/api/service-orders/{id}/deliver` | services:deliver | Entrega → venta (§6) |
| POST | `/api/service-orders/{id}/cancel` | services:write | Cancela con reembolso (§6.4) |
| POST | `/api/service-orders/{id}/purchase-order` | services:write | Vincula orden de compra (§6.5) |
| POST | `/api/service-orders/{id}/warranty-reentry` | services:write | Reingreso por garantía (§6.6) |
| GET | `/api/service-orders/{id}/history` | services:read | Historial de estados |
| GET | `/api/service-orders/{id}/report` | services:read | Informe PDF (§6.2) |
| GET | `/api/service-orders/{id}/whatsapp-link` | services:read | Enlace wa.me (§6.3) |
| GET | `/api/service-orders/statuses` | services:read | Catálogo de estados |
| GET | `/api/service-orders/inspection-templates` | services:read | Plantillas de ficha (§7) |
| GET | `/api/service-orders/technicians` | services:write | Técnicos asignables |

### 5.1 Lista — `GET /api/service-orders`
Query params (todos opcionales): `status`, `assignedUserId`, `customerId`,
`from` (ISO), `to` (ISO), `q` (texto: número de orden, cliente, teléfono, equipo),
`overdue` (true = solo vencidas: `promisedAt` pasado y sin entregar),
`page` (default 1), `pageSize` (default 20).

> **Filtrado por rol:** si el usuario es Técnico, el backend filtra
> automáticamente a las órdenes asignadas a él. No pasar `assignedUserId`
> manualmente para ese caso.

```jsonc
"data": {
  "items": [ {
    "id": "uuid", "orderNumber": "OS-000123", "status": "EnReparacion",
    "customerName": "Juan Pérez", "equipmentLabel": "celular SAMSUNG A54",
    "assignedUserName": "Técnico 1", "total": 148750,
    "receivedAt": "2026-11-17T10:00:00Z", "promisedAt": "2026-11-20T00:00:00Z"
  } ],
  "page": 1, "pageSize": 20, "totalCount": 37, "totalPages": 2
}
```

### 5.1.1 Tablero — `GET /api/service-orders/summary`
Conteos por estado + órdenes vencidas + total abierto. También filtrado por rol.
```jsonc
"data": {
  "byStatus": [
    { "status": "Recibido", "count": 5 },
    { "status": "EnDiagnostico", "count": 3 }
    // ... todos los estados, con 0 donde no haya
  ],
  "overdue": 2,
  "openTotal": 12
}
```

### 5.2 Crear — `POST /api/service-orders`
```jsonc
{
  "customerId": "uuid | null",
  "customerName": "Juan Pérez",          // obligatorio si no hay customerId
  "customerEmail": "juan@correo.com | null",
  "customerPhone": "+57 300 000 0000 | null",
  "reportedProblem": "No enciende",      // obligatorio
  "equipment": {
    "type": "celular", "brand": "Samsung", "model": "A54",
    "serial": "IMEI...", "receivedAccessories": "Cargador", "unlockCode": "1234"
  },
  "serviceAddress": null,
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

> **Filtrado por rol:** si el usuario es Técnico e intenta acceder a una orden
> que no le pertenece, responde `400` con mensaje "No tiene acceso a esta orden
> de servicio."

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
  "totalPaid": 50000,
  "balanceDue": 98750,
  "payments": [ {
    "id": "uuid", "method": "Cash", "amount": 50000,
    "note": "Anticipo", "createdAt": "..."
  } ],
  "refunds": [ {
    "id": "uuid", "method": "Cash", "amount": 50000,
    "note": "Reembolso por cancelación", "createdAt": "..."
  } ],
  "totalRefunded": 0,
  "inspection": [ {
    "key": "pantalla", "label": "Pantalla/Táctil",
    "ingresoResult": "ConFalla", "ingresoObservation": "Manchas",
    "entregaResult": "SinProbar", "entregaObservation": null
  } ],
  "saleId": null,
  "purchaseOrderId": null,
  "rejectionReason": null, "cancelReason": null,
  "technicianNotes": "Se cambió el módulo de pantalla AMOLED completo...",
  "warrantyDays": null,
  "warrantyExpiresAt": null,
  "linkedOrderId": null,
  "linkedOrderNumber": null,
  "allowedTransitions": [ "EsperaRepuesto", "Listo", "Cancelado" ],
  "createdAt": "..."
}
```

**Campos nuevos vs documento anterior:**
- `totalPaid`, `balanceDue` — saldo de abonos registrados.
- `payments` — lista de abonos/anticipos.
- `refunds`, `totalRefunded` — reembolsos al cancelar.
- `purchaseOrderId` — orden de compra vinculada (si espera repuesto).
- `warrantyDays`, `warrantyExpiresAt` — garantía (se fija al entregar).
- `linkedOrderId`, `linkedOrderNumber` — orden original (si es reingreso por
  garantía).
- `technicianNotes` — observaciones del técnico sobre el trabajo realizado.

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
descripción son libres. `showOnReport=false` oculta la línea del informe.
Tras agregar/editar/quitar, el total se recalcula y vuelve en la orden.

**Marca del repuesto:** los productos ya se pueden filtrar por el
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

#### 5.5.1 Agregar punto de inspección manual — `POST .../inspection-points`
```jsonc
{ "label": "Micrófono" }
// data: "microfono" (la key generada)
```
Agrega un punto personalizado a la ficha (p. ej. para registrar algo no previsto
por la plantilla). La `key` se genera desde el `label` (slug).

### 5.6 Abonos / anticipos — `POST .../payments`
Registra un pago parcial sobre la orden **antes** de entregarla.
```jsonc
{ "method": "Cash", "amount": 50000, "note": "Anticipo" }
```
- El abono queda en `payments` y `totalPaid` sube.
- Al entregar (§6.1), el `balanceDue` ya descuenta los abonos.
- Permiso: `services:deliver`.

### 5.7 Observaciones del técnico — `POST .../technician-notes`
El técnico registra un resumen del trabajo realizado (qué hizo, qué encontró,
tiempo de reparación, etc.). Aparece en el informe PDF del servicio.
```jsonc
{ "technicianNotes": "Se retiró el módulo de pantalla original..." }
```
- Permiso: `services:write`.
- Se puede enviar `null` para borrar las observaciones.
- Solo editable antes de entregar la orden.

## 6. Entrega, informe, notificación y operaciones especiales

### 6.1 Entregar — `POST /api/service-orders/{id}/deliver`
Permiso `services:deliver`. Solo desde `Listo` o `Rechazado`. Genera la venta con
el motor actual (impuestos, pagos, factura) y descuenta stock de los repuestos.
```jsonc
{ "payments": [ { "method": "Cash", "amount": 98750, "amountTendered": 100000 } ],
  "note": null,
  "warrantyDays": 30 }
```
- `warrantyDays` (opcional): días de garantía. Se guarda y se calcula
  `warrantyExpiresAt = deliveredAt + warrantyDays`.
- Si hay abonos previos, el `amount` del pago al entregar solo cubre el
  `balanceDue`, no el total. Si el abono ya cubre el total, `payments` puede ir
  vacío.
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
- **WhatsApp automático** (si configurado): al pasar a **Listo** y si el cliente
  tiene teléfono, el backend envía un mensaje de template por la API de Meta
  Cloud automáticamente. Si no está configurado, no pasa nada.
- **WhatsApp asistido (fallback):** `GET /api/service-orders/{id}/whatsapp-link`
  devuelve:
  ```jsonc
  { "whatsappLink": "https://wa.me/57300...?text=...", "hasPhone": true }
  ```
  El frontend abre ese enlace para que el técnico envíe el mensaje desde su
  WhatsApp manualmente.
- **Alertas SLA:** un servicio de fondo revisa cada hora las órdenes vencidas
  (fecha prometida pasada) y envía alertas por WhatsApp automáticamente al
  cliente. Esto es transparente para el frontend.

### 6.4 Cancelar con reembolso — `POST /api/service-orders/{id}/cancel`
Cancela la orden. Si tiene abonos registrados, **debe** incluir los reembolsos
(el total de reembolsos debe igualar al total pagado).
```jsonc
{
  "reason": "El cliente no vino a recoger",
  "refunds": [
    { "method": "Cash", "amount": 50000, "note": "Devolución del anticipo" }
  ]
}
```
- `reason` es obligatorio.
- Si la orden no tiene abonos, `refunds` puede ser `[]` o no enviarse.
- Si tiene abonos y no se envían reembolsos que cubran el total pagado → `400`.
- Reemplaza la transición directa a `Cancelado` vía `/transition` cuando hay
  dinero de por medio.

### 6.5 Vincular orden de compra — `POST .../purchase-order`
Cuando la orden está en **EsperaRepuesto**, vincula una orden de compra existente
al proveedor (del módulo de proveedores).
```jsonc
{ "purchaseOrderId": "uuid" }
```
- Valida que la orden esté en `EsperaRepuesto` y que la PO exista.
- Queda visible en el detalle como `purchaseOrderId`.

### 6.6 Reingreso por garantía — `POST .../warranty-reentry`
Crea una **orden nueva** vinculada a la orden original, dentro de la ventana de
garantía.
```jsonc
{ "reportedProblem": "El mismo fallo que antes" }
```
- Valida que la orden original esté `Entregado` o `Cerrado` y que
  `warrantyExpiresAt > ahora`.
- Copia datos del equipo y cliente de la original.
- Respuesta: `data: uuid` (id de la orden nueva).
- La nueva orden nace en `Recibido` y tiene `linkedOrderId` apuntando a la
  original; en su detalle aparece `linkedOrderNumber`.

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

## 8. Catálogo de servicios frecuentes

Ítems predefinidos de mano de obra con precio, para cotizar en segundos.

| Método | Ruta | Permiso | Qué hace |
|---|---|---|---|
| GET | `/api/service-catalog?includeInactive=false` | services:read | Lista catálogo |
| POST | `/api/service-catalog` | services:write | Crea ítem |
| PUT | `/api/service-catalog/{id}` | services:write | Edita ítem |
| PUT | `/api/service-catalog/{id}/toggle` | services:write | Activa/desactiva |

**Ítem del catálogo:**
```jsonc
{ "id": "uuid", "name": "Cambio de pantalla A54", "description": "...",
  "defaultPrice": 40000, "taxRate": 0, "category": "Pantallas",
  "isActive": true }
```

**Crear / editar** — body:
```jsonc
{ "name": "Cambio de pantalla A54",    // obligatorio
  "defaultPrice": 40000,                // obligatorio
  "taxRate": 0,                          // obligatorio
  "description": "...",                  // opcional
  "category": "Pantallas" }             // opcional
```

**Toggle** — body: `{ "isActive": true }`.

**Uso:** al agregar una línea de mano de obra a la orden (§5.4), el frontend
puede ofrecer el catálogo para autocompletar `description`, `unitPrice` y
`taxRate`. El backend no obliga a usarlo — las líneas son libres.

## 9. Reportes de servicios

Solo accesibles con el permiso `services:reports` (Propietario y Administrador).

| Método | Ruta | Permiso | Qué hace |
|---|---|---|---|
| GET | `/api/service-reports/revenue?from=&to=&groupBy=month` | services:reports | Ingresos y rentabilidad |
| GET | `/api/service-reports/technicians?from=&to=` | services:reports | Rendimiento por técnico |
| GET | `/api/service-reports/approval-rate?from=&to=` | services:reports | Tasa de aprobación de cotizaciones |

### 9.1 Ingresos — `GET /api/service-reports/revenue`
Query params: `from` (ISO), `to` (ISO), `groupBy` (`"month"` | `"day"`,
default `"month"`).
```jsonc
"data": {
  "totalRevenue": 2500000,
  "totalCost": 1200000,
  "totalProfit": 1300000,
  "ordersDelivered": 42,
  "ordersCancelled": 5,
  "byPeriod": [
    { "period": "2026-11", "revenue": 2500000, "cost": 1200000,
      "profit": 1300000, "orders": 42 }
  ]
}
```
- `cost` = costo de los repuestos usados (calculado desde `SaleItem.UnitCost`).
- `profit` = `revenue - cost`.

### 9.2 Rendimiento por técnico — `GET /api/service-reports/technicians`
```jsonc
"data": [
  { "userId": "uuid", "fullName": "Carlos Técnico",
    "ordersAssigned": 25, "ordersDelivered": 20,
    "revenue": 1800000, "avgRepairHours": 4.5 }
]
```

### 9.3 Tasa de aprobación — `GET /api/service-reports/approval-rate`
```jsonc
"data": {
  "totalQuoted": 50,
  "approved": 42,
  "rejected": 5,
  "pending": 3,
  "approvalRate": 89.4
}
```
- `approvalRate` = % de las cotizaciones decididas que fueron aprobadas.

## 10. Verificación de email y gestión de cuenta

### 10.1 Login — cambio en la respuesta
El `POST /api/auth/login` ahora incluye `isEmailVerified` en la respuesta:
```jsonc
"data": {
  "accessToken": "...", "refreshToken": "...", "expiresAt": "...",
  "userFullName": "Carlos Técnico", "role": "Técnico",
  "permissions": ["services:read", "services:write", "inventory:read"],
  "userId": "uuid", "businessName": "Mi Negocio", "slug": "mi-negocio",
  "isEmailVerified": false
}
```
- Si `isEmailVerified` es `false`, el frontend debe redirigir a la pantalla de
  verificación de email antes de permitir usar el sistema.
- Para Propietario/Administrador/Cajero siempre viene `true` (se verifican
  automáticamente al crear la cuenta).
- Para Técnico viene `false` hasta que verifique su código.

### 10.2 Verificación de email (Técnicos)

| Método | Ruta | Auth | Qué hace |
|---|---|---|---|
| POST | `/api/auth/request-email-verification` | Bearer | Envía código al email |
| POST | `/api/auth/confirm-email-verification` | Bearer | Verifica el código |

**Solicitar código:**
```jsonc
{ "purpose": "email_verify" }
```
Envía código de 6 dígitos al email del usuario. Expira en 5 minutos. Máximo 5
intentos por código. Si ya tiene un código activo, lo invalida y envía uno nuevo.

**Confirmar código:**
```jsonc
{ "code": "123456" }
```
Si el código es correcto, marca el email como verificado. Errores posibles:
- `"Código incorrecto."` — intento fallido, puede seguir intentando.
- `"El código ha expirado."` — solicitar uno nuevo.
- `"Se superó el límite de intentos."` — solicitar uno nuevo.
- `"El correo ya está verificado."` — no hay nada que hacer.

**Flujo del frontend:**
1. Admin crea cuenta de Técnico → se envía código automáticamente al email.
2. Técnico hace login → `isEmailVerified: false` → pantalla de verificación.
3. Técnico ingresa código → verificado → acceso normal.
4. Si el código expiró → botón "Reenviar código" → `request-email-verification`.

### 10.3 Cambio de contraseña por código (Técnicos)

| Método | Ruta | Auth | Qué hace |
|---|---|---|---|
| POST | `/api/auth/request-email-verification` | Bearer | Envía código (purpose: password_change) |
| POST | `/api/auth/change-password-with-code` | Bearer | Cambia contraseña con código |

**Solicitar código para cambio de contraseña:**
```jsonc
{ "purpose": "password_change" }
```
Solo funciona si el email ya está verificado.

**Cambiar contraseña con código:**
```jsonc
{ "code": "123456", "newPassword": "nuevaContraseña123" }
```
- `newPassword` mínimo 6 caracteres.

**Nota:** el endpoint clásico `POST /api/auth/change-password` (con contraseña
actual) sigue funcionando para todos los roles. El flujo por código es una
alternativa para cuando el técnico no recuerda su contraseña actual.

### 10.4 Gestión por el Admin (sin verificación)
El Admin/Propietario puede:
- **Resetear contraseña:** `POST /api/users/{id}/reset-password` con
  `{ "newPassword": "..." }` — sin código, sin verificación.
- **Desactivar cuenta:** `DELETE /api/users/{id}`.
- **Reactivar cuenta:** `POST /api/users/{id}/reactivate`.

Estos endpoints requieren `users:write` (que el Técnico no tiene).

El Técnico **no puede cambiar su email** (no tiene acceso a `PUT /api/users/{id}`).

## 11. Notas para QA / integración

1. Módulo apagado → 403 `FORBIDDEN` en todos los endpoints de servicios.
2. Crear orden con `equipment.type` conocido → la ficha nace precargada.
3. Cotizar sin diagnóstico o sin líneas → 400 con mensaje claro.
4. Transición inválida (p. ej. Recibido→Listo) → 400.
5. Entregar → aparece `saleId`; stock de repuestos baja; se puede bajar el PDF.
6. Marca (de equipo y de repuesto) siempre en MAYÚSCULAS.
7. **Técnico ve solo sus órdenes** — verificar con un técnico asignado a 2
   órdenes y otro técnico diferente: cada uno ve solo las suyas.
8. **Técnico no accede a orden ajena** — `GET /api/service-orders/{id}` con id
   de orden de otro técnico → 400.
9. **Reportes solo para admin** — Técnico sin `services:reports` → 403.
10. **Cancelar con abonos** — cancelar una orden con $50.000 pagados sin enviar
    reembolsos → 400.
11. **Garantía** — entregar con `warrantyDays: 30`, luego crear reingreso dentro
    del plazo → OK. Crear reingreso fuera del plazo → 400.
12. **Verificación de email** — crear técnico → login → `isEmailVerified: false`
    → confirmar código → login → `isEmailVerified: true`.
13. **WhatsApp** — si no está configurado en el backend, no falla; simplemente no
    envía. El enlace asistido (wa.me) siempre funciona si hay teléfono.
14. **Concurrencia** — doble clic en entregar → `409` la segunda vez.

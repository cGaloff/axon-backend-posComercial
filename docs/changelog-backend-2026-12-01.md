# Changelog Backend — 2026-12-01

Staging desplegado. Migraciones 023, 024, 025 aplicadas en `tenant_28c252f4`.

---

## 1. Descuento en items de orden de servicio

Ahora cada item de una orden de servicio soporta descuento por monto neto y/o porcentaje (mismo patrón que `SaleItem`).

### Campos nuevos en request

**POST** `/api/service-orders/{orderId}/items`
**PUT** `/api/service-orders/{orderId}/items/{itemId}`

```json
{
  "serviceCatalogItemId": "...",
  "description": "Cambio de pantalla",
  "unitPrice": 80000,
  "quantity": 1,
  "taxRate": 19,
  "discount": 15000,
  "discountPercentage": 18.75
}
```

| Campo | Tipo | Default | Descripción |
|---|---|---|---|
| `discount` | `decimal` | `0` | Monto neto del descuento (en pesos) |
| `discountPercentage` | `decimal?` | `null` | Porcentaje para mostrar en factura/PDF. No participa en cálculo, solo display. `null` si el descuento se dio como monto fijo |

### Campos nuevos en response (GET orden)

En cada objeto de `items[]`:

```json
{
  "discount": 15000,
  "discountPercentage": 18.75,
  "lineSubtotal": 65000,
  "lineTax": 12350,
  "lineTotal": 77350
}
```

El PDF de la orden también muestra la línea de descuento por item.

---

## 2. Clientes unificados (ventas + servicios)

Los clientes ahora son un directorio compartido entre ventas y órdenes de servicio.

### Cambios en endpoint

- Ruta cambiada de `/api/service-customers` a **`/api/customers`**
- Ya no requiere el módulo de servicios activo (disponible para todos los tenants)
- Ya no requiere permisos especiales, solo `[Authorize]`

### Auto-creación desde ventas

Cuando se procesa una venta (`POST /api/sales`) con `customerName` distinto de "Consumidor Final", el backend:

1. Busca un cliente existente por `customerDocumentNumber` (cédula)
2. Si lo encuentra, vincula la venta a ese cliente
3. Si no, crea uno nuevo automáticamente

**Campos relevantes en el request de venta:**

```json
{
  "customerName": "Juan Pérez",
  "customerDocumentNumber": "1234567890",
  "customerEmail": "juan@email.com",
  "customerId": null
}
```

Si se pasa `customerId` directamente, se usa ese sin buscar/crear.

---

## 3. Directorio de clientes con métricas

**GET** `/api/customers`

### Parámetros de query nuevos

| Param | Tipo | Default | Descripción |
|---|---|---|---|
| `q` | `string?` | — | Busca por nombre, cédula o teléfono |
| `includeInactive` | `bool` | `false` | Incluir clientes desactivados |
| `sortBy` | `string` | `"name"` | Ordenamiento: `name`, `spent`, `sales`, `recent` |
| `page` | `int` | `1` | Página |
| `pageSize` | `int` | `25` | Items por página |

### Response (ahora paginado)

```json
{
  "success": true,
  "data": {
    "totalCount": 42,
    "page": 1,
    "pageSize": 25,
    "totalPages": 2,
    "items": [
      {
        "id": "...",
        "name": "Juan Pérez",
        "documentNumber": "1234567890",
        "email": "juan@email.com",
        "phone": "3001234567",
        "isActive": true,
        "createdAt": "2026-11-20T...",
        "totalSales": 12,
        "totalOrders": 3,
        "totalSpent": 1540000,
        "averageTicket": 128333.33,
        "lastPurchaseAt": "2026-11-30T..."
      }
    ]
  }
}
```

> **Breaking change**: antes devolvía un array directo, ahora devuelve un `PagedResult` con `items[]`.

### Detalle de cliente

**GET** `/api/customers/{id}`

Ahora también incluye las métricas:

```json
{
  "id": "...",
  "name": "Juan Pérez",
  "totalSales": 12,
  "totalOrders": 3,
  "totalSpent": 1540000,
  "averageTicket": 128333.33,
  "lastPurchaseAt": "2026-11-30T...",
  "orders": [...],
  "sales": [...]
}
```

### Valores de `sortBy`

| Valor | Descripción |
|---|---|
| `name` | Alfabético por nombre (default) |
| `spent` | Mayor gasto total primero |
| `sales` | Mayor cantidad de compras primero |
| `recent` | Última compra más reciente primero |

---

## 4. Precio de venta con impuesto incluido

**GET** `/api/products` y **GET** `/api/products/{id}`

Nuevo campo `priceWithTax` en cada producto:

```json
{
  "id": "...",
  "name": "Pantalla Samsung",
  "price": 100000,
  "priceWithTax": 119000,
  "taxes": [
    { "taxTypeId": "...", "code": "IVA", "taxTypeName": "IVA", "percentage": 19 }
  ]
}
```

| Campo | Descripción |
|---|---|
| `price` | Precio base (sin impuesto) — sin cambios |
| `priceWithTax` | `price × (1 + suma_impuestos / 100)`, redondeado a 2 decimales |

Si el producto no tiene impuestos, `priceWithTax == price`.

---

## 5. Plantilla WhatsApp editable por tenant

### Leer plantilla actual

Ya viene en **GET** `/api/tenant-config`:

```json
{
  "whatsAppMessageTemplate": null
}
```

`null` = se usa la plantilla por defecto:
> "Hola {nombre}, tu orden {orden} en {negocio} ya está lista para recoger."

### Actualizar plantilla

**PUT** `/api/tenant-config/whatsapp-template`

```json
{
  "template": "Hola {nombre}, tu equipo con orden {orden} ya está listo en {negocio}. ¡Te esperamos!"
}
```

Enviar `null` o `""` para volver al default. Máximo 1000 caracteres.

**Placeholders disponibles:**

| Placeholder | Se reemplaza con |
|---|---|
| `{nombre}` | Nombre del cliente |
| `{orden}` | Número de orden (ej. `OS-000042`) |
| `{negocio}` | Nombre del negocio |

### Link de WhatsApp

**GET** `/api/service-orders/{id}/whatsapp-link`

Ahora incluye la plantilla usada:

```json
{
  "whatsappLink": "https://wa.me/573001234567?text=...",
  "hasPhone": true,
  "messageTemplate": "Hola {nombre}, tu orden {orden} en {negocio} ya está lista para recoger."
}
```

---

## 6. CRUD de cajas registradoras (multicaja)

**GET** `/api/cash-register` — Ya existía, lista todas las cajas.

**POST** `/api/cash-register` — Crear nueva caja.

```json
{
  "name": "Caja 2",
  "description": "Caja auxiliar para eventos"
}
```

**PUT** `/api/cash-register/{id}` — Renombrar/editar descripción.

**PATCH** `/api/cash-register/{id}/toggle` — Activar/desactivar.

```json
{ "active": false }
```

No se puede desactivar la caja por defecto ni una con sesión abierta.

---

## 7. Unificación de clientes (POS + Servicios)

### Cambios en ventas (`POST /api/sales`)

- Nuevo campo `customerPhone` en el request de venta.
- La búsqueda de cliente existente ahora busca por **cédula, teléfono O email** (antes solo por cédula), evitando duplicados.
- Si no encuentra match, crea el cliente en el directorio con todos los datos (nombre, cédula, email, teléfono).

```json
{
  "customerName": "Juan Pérez",
  "customerDocumentNumber": "1234567890",
  "customerEmail": "juan@email.com",
  "customerPhone": "3001234567"
}
```

### Cambios en órdenes de servicio (`POST /api/service-orders`)

- Nuevo campo `customerDocumentNumber` (cédula) en el request.
- Ahora auto-persiste el cliente en el directorio (misma lógica que ventas): busca por cédula/teléfono/email, si no existe lo crea.

```json
{
  "customerName": "María López",
  "customerEmail": "maria@email.com",
  "customerPhone": "3009876543",
  "customerDocumentNumber": "9876543210",
  "reportedProblem": "No enciende"
}
```

### Resultado

- Un solo directorio de clientes compartido entre POS y servicios técnicos.
- Sin duplicados: si el cliente ya existe (por cédula, teléfono o email), se reutiliza.
- Todos los campos son opcionales y no bloqueantes.
- El historial completo (ventas + órdenes) se ve en `GET /api/customers/{id}`.

---

## 8. Permisos de merma para Administrador

Migración 026 asegura que el rol Administrador tenga `inventory:approve_movements` (gestión de mermas). Aplicar en tenants donde la función aparece bloqueada.

---

## Notas para frontend

- **Autocomplete roto**: los campos de categorías, marcas, accesorios y búsqueda de cliente existente necesitan autocompletado funcional. Revisar los inputs tipo texto que deberían sugerir opciones existentes.
- **`customerPhone`** es nuevo en el request de ventas — agregar el campo al formulario del POS.
- **`customerDocumentNumber`** es nuevo en el request de órdenes de servicio — agregar el campo cédula al formulario de servicios.
- **Breaking change en clientes** (ya documentado): `GET /api/customers` devuelve `PagedResult` con `items[]`, no array directo.

---

## Migraciones pendientes por aplicar

| # | Archivo | Descripción |
|---|---|---|
| 023 | `tenant_migration_023_service_order_item_discount.sql` | Columnas `discount` y `discount_percentage` en `service_order_items` |
| 024 | `tenant_migration_024_sales_customer_fk.sql` | FK `sales.customer_id → service_customers.id` + índice |
| 025 | `tenant_migration_025_whatsapp_message_template.sql` | Columna `whatsapp_message_template` en `tenant_config` |
| 026 | `tenant_migration_026_ensure_admin_approve_movements.sql` | Asignar `inventory:approve_movements` a Administrador |

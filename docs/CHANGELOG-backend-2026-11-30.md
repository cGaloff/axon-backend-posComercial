# Changelog Backend — 2026-11-30

Cambios aplicados en la rama `feature/service-orders` y disponibles en **staging** desde hoy.

---

## 1. Nuevos campos de producto (Inventario)

Se agregaron 14 campos opcionales al endpoint de productos. Todos son `null` / `false` por defecto en productos existentes.

### GET `/api/inventory/products` y `/api/inventory/products/{id}`

La respuesta ahora incluye los siguientes campos nuevos:

```json
{
  "reference": "REF-001",
  "custom1": "Texto libre 1",
  "custom2": "Texto libre 2",
  "isPackaged": false,
  "isInternal": false,
  "commissionPercentage": 5.0,
  "shelf": "A",
  "shelfRow": "3",
  "supplierId": "uuid-del-proveedor",
  "discountPrice": 6000.00,
  "discountPercentage": 10.0,
  "discountPrice2": 5500.00,
  "isInfiniteStock": false,
  "expirationDate": "2027-06-30"
}
```

> **`isLowStock`**: ya no es `true` para productos con `isInfiniteStock = true`, aunque su stock sea 0.

### POST `/api/inventory/products` y PUT `/api/inventory/products/{id}`

Aceptan todos los campos nuevos. Todos son opcionales:

| Campo | Tipo | Descripción |
|---|---|---|
| `reference` | `string?` | Referencia interna (distinta al SKU) |
| `custom1` / `custom2` | `string?` | Campos personalizados libres |
| `isPackaged` | `bool` | Producto empaquetado |
| `isInternal` | `bool` | Manejo interno |
| `commissionPercentage` | `decimal?` | % de comisión |
| `shelf` | `string?` | Estante de ubicación |
| `shelfRow` | `string?` | Fila de ubicación |
| `supplierId` | `Guid?` | Proveedor principal (referencia a `/api/suppliers`) |
| `discountPrice` | `decimal?` | Precio con descuento (nivel 1) |
| `discountPercentage` | `decimal?` | % de descuento que genera `discountPrice` |
| `discountPrice2` | `decimal?` | Precio con descuento (nivel 2 / mayoreo) |
| `isInfiniteStock` | `bool` | Sin límite de stock — omite validación de inventario en ventas |
| `expirationDate` | `DateOnly?` | Fecha de vencimiento (`"yyyy-MM-dd"`) |

> **`utilidad (%)`** y **`precioConImpuestos`** son calculados en frontend: no se envían ni almacenan.

---

## 2. Órdenes de servicio — correcciones

### Notificaciones al poner "Listo" — ya no bloquean la respuesta
Las notificaciones por email/WhatsApp al pasar a estado `Listo` ahora son fire-and-forget. El endpoint responde inmediatamente sin esperar el envío (~160s antes).

### Botón "Entregar y cobrar" en estados Listo y Rechazado
`GET /api/service-orders/{id}` ahora incluye `"Entregado"` como primera opción en `allowedTransitions` cuando la orden está en `Listo` o `Rechazado`. El frontend puede usarlo para mostrar el botón directamente.

### Errores 400 en formato estándar
Los errores de validación de modelo ahora responden con el mismo envelope que el resto de la API:
```json
{ "success": false, "message": "...", "errors": ["..."] }
```
Ya no devuelven el formato `ProblemDetails` de ASP.NET.

### PATCH `/api/service-orders/{id}` — campos opcionales
`customerName` y `reportedProblem` ahora son opcionales. Enviar `null` (u omitir el campo) significa "no cambiar". Solo se actualiza lo que se envía explícitamente.

### GET `/api/service-orders/technicians`
Permiso cambiado de `services:write` → `services:read`. Los técnicos ya pueden ver la lista de asignables.

### `totalPaid` y `balanceDue` después de la entrega
Una vez entregada la orden (`SaleId` asignado), la respuesta de `GET /api/service-orders/{id}` devuelve:
- `totalPaid` = total completo de la orden
- `balanceDue` = `0`

### Historial de cambios — nombre del usuario
`GET /api/service-orders/{id}/history` ahora incluye `changedByUserName` en cada entrada:
```json
{
  "fromStatus": "Recibido",
  "toStatus": "EnDiagnostico",
  "changedByUserId": "uuid",
  "changedByUserName": "Carlos García",
  "note": null,
  "createdAt": "2026-11-29T14:30:00Z"
}
```

---

## 3. PDFs — formato de moneda colombiana

Los recibos de venta y los informes de servicio técnico ahora formatean los montos con punto como separador de miles (formato COP):

- **Antes:** `$1,500,000`
- **Ahora:** `$1.500.000`

No requiere cambio en el frontend.

---

## 4. Reporte de ingresos de servicios

`GET /api/service-reports/revenue` ahora incluye el desglose por tipo de ítem, tanto en los totales generales como por período:

```json
{
  "totalRevenue": 5000000,
  "totalCost": 1200000,
  "totalProfit": 3800000,
  "ordersDelivered": 12,
  "ordersCancelled": 2,
  "totalRevenueFromParts": 2000000,
  "totalRevenueFromLabor": 3000000,
  "byPeriod": [
    {
      "period": "2026-11",
      "revenue": 5000000,
      "cost": 1200000,
      "profit": 3800000,
      "orders": 12,
      "revenueFromParts": 2000000,
      "revenueFromLabor": 3000000
    }
  ]
}
```

---

## Ambiente de pruebas

| | |
|---|---|
| **URL staging** | `http://<ip-vps>:18081` |
| **Swagger** | `http://<ip-vps>:18081/swagger` |
| **Rama** | `feature/service-orders` |
| **Commit** | `a7ccfbf` |

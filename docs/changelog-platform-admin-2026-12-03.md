# Changelog Backend — Panel de Administración de Plataforma

Fecha: 2026-12-03  
Branch: `feature/service-orders`  
Estado: Staging

---

## Autenticación

Todos los endpoints requieren el header:

```
X-Platform-Secret: <valor configurado en el backend>
```

Si el header falta o no coincide, responde `401 Unauthorized`.

---

## 1. Dashboard de la plataforma

**GET** `/api/platform/dashboard`

Respuesta:

```json
{
  "success": true,
  "data": {
    "totalTenants": 5,
    "activeTenants": 3,
    "inactiveTenants": 1,
    "trialTenants": 2,
    "trialExpiringSoon": 1,
    "expiredTenants": 0,
    "expiringSoon": 1,
    "newThisMonth": 2,
    "revenueThisMonth": 150000.00,
    "revenueTotal": 850000.00
  }
}
```

| Campo               | Descripción                                       |
|---------------------|---------------------------------------------------|
| `totalTenants`      | Total de clientes registrados                     |
| `activeTenants`     | Activos con suscripción vigente                   |
| `inactiveTenants`   | Suspendidos manualmente                           |
| `trialTenants`      | En periodo de prueba activo                       |
| `trialExpiringSoon` | Trial que vence en ≤5 días                        |
| `expiredTenants`    | Suscripción vencida                               |
| `expiringSoon`      | Activos (no trial) que vencen en ≤7 días          |
| `newThisMonth`      | Registrados este mes                              |
| `revenueThisMonth`  | Ingresos del mes actual (suma de pagos)           |
| `revenueTotal`      | Ingresos totales acumulados                       |

---

## 2. Listado de tenants (paginado)

**GET** `/api/platform/tenants`

Query params:

| Param      | Tipo     | Default | Descripción                                                       |
|------------|----------|---------|-------------------------------------------------------------------|
| `search`   | string?  | —       | Busca en slug, nombre del negocio y email del propietario         |
| `status`   | string?  | —       | Filtra por estado: `Activo`, `Suspendido`, `Vencido`, `Trial`, `Por vencer`, `Trial por vencer` |
| `isTrial`  | bool?    | —       | `true` = solo trials, `false` = solo no-trials                    |
| `page`     | int      | 1       | Página                                                            |
| `pageSize` | int      | 20      | Registros por página                                              |

Respuesta:

```json
{
  "success": true,
  "data": {
    "totalCount": 5,
    "page": 1,
    "pageSize": 20,
    "totalPages": 1,
    "items": [
      {
        "id": "uuid",
        "slug": "mi-empresa",
        "businessName": "Mi Empresa S.A.S.",
        "ownerEmail": "admin@miempresa.com",
        "plan": "basic",
        "isActive": true,
        "isTrial": false,
        "createdAt": "2026-10-15T...",
        "subscriptionExpiresAt": "2027-01-15T...",
        "daysRemaining": 43,
        "status": "Activo",
        "billingCycle": "Mensual",
        "lastPaymentDate": "2026-12-01T...",
        "lastPaymentAmount": 50000.00,
        "totalPaid": 150000.00,
        "usersCount": 3
      }
    ]
  }
}
```

### Valores posibles de `status`

| Valor              | Significado                                   |
|--------------------|-----------------------------------------------|
| `Activo`           | Suscripción vigente, no es trial              |
| `Por vencer`       | Vence en ≤7 días (no trial)                   |
| `Vencido`          | Fecha de expiración ya pasó                   |
| `Trial`            | En periodo de prueba                          |
| `Trial por vencer` | Trial que vence en ≤5 días                    |
| `Suspendido`       | Desactivado manualmente                       |

---

## 3. Detalle de un tenant

**GET** `/api/platform/tenants/{slug}`

Respuesta:

```json
{
  "success": true,
  "data": {
    "id": "uuid",
    "slug": "mi-empresa",
    "businessName": "Mi Empresa S.A.S.",
    "ownerEmail": "admin@miempresa.com",
    "schemaName": "tenant_28c252f4",
    "plan": "basic",
    "isActive": true,
    "isTrial": false,
    "createdAt": "2026-10-15T...",
    "subscriptionExpiresAt": "2027-01-15T...",
    "daysRemaining": 43,
    "status": "Activo",
    "billingCycle": "Mensual",
    "totalPaid": 200000.00,
    "usersCount": 3,
    "productsCount": 45,
    "salesCount": 128,
    "recentPayments": [
      {
        "id": "uuid",
        "billingCycle": "Mensual",
        "extensionDays": 30,
        "amount": 50000.00,
        "transactionReference": "TXN-001",
        "previousExpiresAt": "2026-12-15T...",
        "newExpiresAt": "2027-01-15T...",
        "createdAt": "2026-12-01T..."
      }
    ]
  }
}
```

`recentPayments` trae los últimos 20 pagos/extensiones de suscripción.

---

## 4. Activar / Suspender tenant

**PATCH** `/api/platform/tenants/{slug}/toggle`

Body:

```json
{
  "active": true
}
```

- `active: true` → Reactiva el tenant. Si la suscripción estaba vencida, le da 30 días adicionales.
- `active: false` → Suspende el tenant (los usuarios no podrán acceder).

Respuesta:

```json
{
  "success": true,
  "message": "Tenant activado",
  "data": {
    "slug": "mi-empresa",
    "isActive": true
  }
}
```

---

## Notas para frontend

1. **Secreto de plataforma**: Debe almacenarse de forma segura en el frontend (env var o config). Es el mismo secreto que se usa para provisioning.
2. **Polling del dashboard**: Se recomienda refrescar cada 30-60 segundos si queda abierto.
3. **Filtros combinables**: `search`, `status` e `isTrial` se pueden combinar.
4. **Colores sugeridos por estado**:
   - `Activo` → verde
   - `Por vencer` → amarillo/naranja
   - `Vencido` → rojo
   - `Trial` → azul
   - `Trial por vencer` → azul con advertencia
   - `Suspendido` → gris
5. **daysRemaining**: puede ser negativo si ya venció, o `null` si no tiene fecha de expiración configurada.

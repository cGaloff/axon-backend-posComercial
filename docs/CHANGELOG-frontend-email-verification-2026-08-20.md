# Cambios de backend para Frontend — 2026-08-20 (2)

Rama: `main` local. Cambio de contrato en el registro de tenants (self-service
signup, si el frontend ya tiene o va a tener esa pantalla).

---

## Registro de tenant ahora en dos pasos (verificación de email)

**Motivo:** antes `POST /api/tenants/register` creaba el tenant (schema
completo de Postgres + usuario Propietario) al instante, con cualquier email,
sin verificar que existiera. Ahora no se crea nada hasta confirmar el correo
con un código.

### Paso 1: `POST /api/tenants/register` — **cambia la respuesta**

Mismo request de siempre:
```jsonc
{
  "businessName": "Mi Negocio",
  "slug": "mi-negocio",
  "ownerEmail": "owner@ejemplo.com",
  "ownerPassword": "contraseña123",
  "plan": "basic"
}
```

**Antes** devolvía el tenant ya creado (`tenantId`, `schemaName`, `slug`,
`businessName`). **Ahora** devuelve solo un id de solicitud pendiente:

```jsonc
// Response (200)
{
  "success": true,
  "message": "Te enviamos un código de verificación a tu correo. Confirmalo para activar tu cuenta.",
  "data": { "pendingRegistrationId": "3fa85f64-5717-4562-b3fc-2c963f66afa6" }
}
```

Le llega al `ownerEmail` un código de 6 dígitos, válido por 15 minutos.

### Paso 2 (nuevo): `POST /api/tenants/register/confirm`

```jsonc
// Request
{
  "pendingRegistrationId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "code": "123456"
}

// Response (200) — el tenant recién se crea acá
{
  "success": true,
  "message": "Cuenta creada exitosamente",
  "data": {
    "tenantId": "...", "schemaName": "tenant_xxxxxxxx",
    "slug": "mi-negocio", "businessName": "Mi Negocio"
  }
}
```

Esta es la respuesta que **antes** devolvía el `register` viejo — el
frontend puede loguear al usuario apenas recibe esto, igual que hacía antes
tras el registro.

**Errores (400)** — mismo mensaje genérico para código incorrecto (con
intentos restantes), expirado, o solicitud inexistente:
```jsonc
{ "success": false, "message": "Código incorrecto. Te quedan 3 intentos.", "errors": [] }
```
Después de 5 intentos fallidos, o si pasaron los 15 minutos, hay que volver a
llamar `register` desde cero (mismo formulario) — no hay endpoint de
reenvío separado, volver a mandar `register` con el mismo email genera un
código nuevo y invalida el anterior automáticamente.

### Nada más cambia

`login`, `refresh`, `logout`, `forgot-password`, `reset-password` no
cambiaron de contrato (ver changelog anterior del mismo día).

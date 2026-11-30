# Cambios de backend para Frontend — 2026-08-21

Rama: `develop`, commit `97abedd` (todavía no está en `main` — se mergea
cuando frontend confirme que puede consumir esto). Tres features nuevas
sobre el ciclo de vida de la cuenta: recuperación de contraseña, verificación
de email en el registro, y vencimiento de la prueba gratuita de 7 días.

Todas devuelven el mismo shape de siempre:
```jsonc
{ "success": true/false, "message": "...", "data": {...}, "errors": [] }
```

---

## 1. Recuperación de contraseña por email

Dos endpoints nuevos, públicos (`[AllowAnonymous]`) bajo `/api/auth`. Como
TODO endpoint de auth, **requieren el header `X-Tenant-Slug`**.

### `POST /api/auth/forgot-password`

```jsonc
// Request
{ "email": "usuario@ejemplo.com", "tenantSlug": "mi-tenant" }

// Response (200) — SIEMPRE el mismo mensaje, exista o no el email
{ "success": true, "message": "Si el correo existe, se envió un enlace de recuperación.", "data": "ok" }
```

Si el email existe y el usuario está activo, le llega un correo con un link:
```
{FRONTEND_RESET_PASSWORD_URL}?token=<token>&tenant=<tenantSlug>
```

**Pantalla que falta construir** en esa ruta (coordinar con backend cuál va
a ser `FRONTEND_RESET_PASSWORD_URL` — hoy no tiene un valor real todavía):
1. Lee `token` y `tenant` de los query params.
2. Pide la nueva contraseña al usuario.
3. Llama a `reset-password` (abajo) mandando `X-Tenant-Slug: <tenant>` y el
   `token` tal cual.

El link expira a los 30 minutos. Pedir uno nuevo invalida el anterior — solo
el último enviado sirve.

### `POST /api/auth/reset-password`

```jsonc
// Request
{ "token": "<token del link>", "newPassword": "nueva12345", "tenantSlug": "mi-tenant" }

// Response (200)
{ "success": true, "message": "Contraseña actualizada", "data": "ok" }
```

`newPassword` mínimo 8 caracteres.

**Errores (400)** — mismo mensaje genérico para token inexistente, expirado
o ya usado:
```jsonc
{ "success": false, "message": "El enlace de recuperación no es válido o expiró.", "errors": [] }
```

**Efectos al resetear (esperados, no bugs):**
- Cierra sesión en **todos los dispositivos** (revoca los refresh tokens
  activos) — tratarlo como un logout forzado si el usuario estaba logueado
  en otra pestaña.
- Si la cuenta estaba bloqueada por intentos fallidos de login, el reset la
  desbloquea.

---

## 2. Registro de tenant en dos pasos (verificación de email)

**Motivo:** antes `POST /api/tenants/register` creaba el tenant (schema
completo + usuario Propietario) al instante, con cualquier email, sin
verificar que existiera. Ahora no se crea nada hasta confirmar el correo con
un código.

### Paso 1: `POST /api/tenants/register` — **cambió la respuesta**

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

**Antes** devolvía el tenant ya creado. **Ahora** devuelve solo un id de
solicitud pendiente:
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
{ "pendingRegistrationId": "3fa85f64-5717-4562-b3fc-2c963f66afa6", "code": "123456" }

// Response (200) — el tenant recién se crea acá
{
  "success": true,
  "message": "Cuenta creada exitosamente",
  "data": { "tenantId": "...", "schemaName": "tenant_xxxxxxxx", "slug": "mi-negocio", "businessName": "Mi Negocio" }
}
```
Esta es la respuesta que **antes** devolvía el `register` viejo — el
frontend puede loguear al usuario apenas la recibe, igual que antes.

**Errores (400)** — mismo mensaje para código incorrecto (con intentos
restantes), expirado, o solicitud inexistente:
```jsonc
{ "success": false, "message": "Código incorrecto. Te quedan 3 intentos.", "errors": [] }
```
Después de 5 intentos fallidos o 15 minutos, hay que volver a llamar
`register` desde cero — **no hay endpoint de reenvío separado**: mandar
`register` de nuevo con el mismo email genera un código nuevo e invalida el
anterior automáticamente.

**Pantalla que falta construir:** el formulario de registro pasa a tener 2
pasos — datos del negocio → pantalla de "ingresá el código que te llegó al
correo" (con opción de "reenviar" que simplemente vuelve a llamar al paso 1).

---

## 3. Vencimiento de la prueba gratuita (7 días)

**Modelo de negocio:** todo tenant nuevo arranca con 7 días gratis desde que
se confirma el registro (paso 2 de arriba). Al vencer sin pagar, el backend
bloquea el tenant automáticamente. Los tenants creados **antes** de esta
feature no tienen vencimiento (quedan sin tocar).

### Cómo se ve el bloqueo desde el frontend

**No hay un endpoint nuevo de "bloqueado"** — es el mismo mecanismo que ya
existía para un tenant suspendido: **CUALQUIER request** (login incluido)
empieza a devolver:
```jsonc
// 403
{ "success": false, "message": "Tenant suspendido.", "errors": [] }
```
El frontend necesita manejar este `403` en el interceptor global de la API
(no solo en pantallas puntuales) y mostrar una pantalla de "tu cuenta está
bloqueada / contactá para regularizar el pago" — porque puede pasar
**incluso en el login**, antes de que el usuario tenga sesión.

### `GET /api/subscription/status` — nuevo, autenticado

Para mostrar el contador de días restantes mientras el tenant sigue activo
(banner tipo "te quedan 3 días de prueba"). Requiere JWT + `X-Tenant-Slug`
normales, sin permiso especial — cualquier usuario logueado lo puede pedir.

```jsonc
// Response (200)
{
  "success": true,
  "message": "ok",
  "data": {
    "isActive": true,
    "plan": "basic",
    "subscriptionExpiresAt": "2026-08-28T05:19:06.269Z",
    "daysRemaining": 7
  }
}
```
`subscriptionExpiresAt`/`daysRemaining` vienen `null` para los tenants
"grandfathered" (los que ya existían antes de esta feature) — en ese caso el
frontend no debería mostrar ningún contador ni advertencia.

Se manda un correo de recordatorio automático un día por vez cuando quedan
5, 4, 3, 2 y 1 día — el frontend no tiene que disparar nada para eso, es
tarea del backend.

### `POST /api/subscription/extend` — no es para el frontend de la app

Endpoint interno protegido por secreto (`X-Subscription-Secret`), pensado
para reactivar/extender un tenant a mano mientras no hay pasarela de pagos
integrada, y como destino futuro del webhook de pago real. **No lo llamen
desde el frontend de la app** — es para el backend/soporte, o para cuando se
integre la pasarela.

---

## Resumen para frontend: qué falta construir

1. **Pantalla de "olvidé mi contraseña"** + pantalla de reset (lee
   `token`/`tenant` de la URL del email).
2. **Registro en 2 pasos**: formulario de negocio → pantalla de código de
   verificación (6 dígitos, con reenvío).
3. **Manejo global de 403 "Tenant suspendido"** en el interceptor de la API
   (no solo en una pantalla) — puede pasar en cualquier request, incluido
   login.
4. **Banner/contador de días de prueba** en algún lugar visible del panel,
   usando `GET /api/subscription/status` — ocultarlo si `daysRemaining` es
   `null`.

Sin cambios de contrato en `login`, `refresh`, `logout`, ni en el resto de
la API existente.

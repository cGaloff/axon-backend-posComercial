# Cambios de backend para Frontend — 2026-08-20

Rama: `main` (recién pulleada, incluye todo hasta el commit `29e1cc3`).
Feature nueva: recuperación de contraseña por email.

---

## Recuperación de contraseña por email

Dos endpoints nuevos, ambos públicos (`[AllowAnonymous]`) bajo `/api/auth`, y
como TODO endpoint de auth, **requieren el header `X-Tenant-Slug`** — el
usuario vive en el schema de un tenant.

### `POST /api/auth/forgot-password` — nuevo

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

**Importante para el frontend:** hace falta una pantalla en esa ruta (hoy
`FRONTEND_RESET_PASSWORD_URL` no tiene un valor real todavía — hay que
coordinar con backend cuál va a ser, se configura del lado del servidor) que:
1. Lea `token` y `tenant` de los query params.
2. Pida la nueva contraseña al usuario.
3. Llame a `reset-password` (abajo) mandando `X-Tenant-Slug: <tenant>` (el
   mismo valor que vino en la URL) y el `token` tal cual, sin modificarlo.

El link expira a los 30 minutos (configurable del lado del servidor). Pedir
un nuevo link invalida cualquier link anterior sin usar — solo el último
enviado funciona.

### `POST /api/auth/reset-password` — nuevo

```jsonc
// Request
{ "token": "<token del link>", "newPassword": "nueva12345", "tenantSlug": "mi-tenant" }

// Response (200)
{ "success": true, "message": "Contraseña actualizada", "data": "ok" }
```

`newPassword` mínimo 8 caracteres (mismo mínimo que ya se exige al registrar
un tenant nuevo).

**Errores (400)** — mismo mensaje genérico para token inexistente, expirado,
o ya usado (no se distingue el motivo, para no dar pistas):
```jsonc
{ "success": false, "message": "El enlace de recuperación no es válido o expiró.", "errors": [] }
```

**Efectos adicionales al resetear (comportamiento esperado, no bugs):**
- Se cierra la sesión en **todos los dispositivos** — cualquier refresh token
  activo del usuario queda revocado, así que el frontend debe tratar esto
  igual que un logout forzado si el usuario ya estaba logueado en otra
  pestaña/dispositivo.
- Si la cuenta estaba bloqueada por intentos fallidos de login, el reset la
  desbloquea automáticamente.

### Sin cambios en endpoints existentes

`login`, `refresh`, `logout` no cambiaron de contrato.

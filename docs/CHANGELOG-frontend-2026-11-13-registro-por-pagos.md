# Registro de negocios: el frontend debe llamar a la API de pagos — 2026-11-13

Dirigido al frontend de `https://pymes.axoncompany.com.co`.

## El problema

La página `/register` está llamando a `POST https://api.axonpospymes.com/api/tenants/register`
(la API del **POS**) y recibe **401 Unauthorized**. No es un bug del backend:
ese endpoint **no es el camino de registro público**.

- `POST /api/tenants/register` del POS es de uso **interno**: solo lo llama el
  backend de pagos, que se identifica con el header `X-Provisioning-Secret`.
- En producción el auto-registro público está **apagado a propósito**
  (`SELF_SERVICE_REGISTRATION_ENABLED=false`): las altas y las pruebas gratis
  las controla el backend de pagos (una prueba por cliente, checkout de Epayco).
  Por eso, sin el secreto, responde 401.

> ⚠️ **El secreto `X-Provisioning-Secret` NO puede ir en el frontend.** Cualquiera
> podría leerlo en el navegador y crear negocios gratis. El registro tiene que
> pasar por la API de pagos, no por el POS.

El CORS ya quedó resuelto por ambos lados (el POS y pagos permiten
`https://pymes.axoncompany.com.co`), así que el 401 es lo único que falta corregir,
y se corrige cambiando **a qué API llama el registro**.

## La solución: registrar contra la API de pagos

El negocio lo crea **`axon_payments`** (el mismo servicio que ya expone `/auth/*`
y `/subscriptions/*`). Pagos crea el negocio en el POS por detrás, con el secreto.
El frontend nunca habla con `/api/tenants/register`.

> **Base URL de pagos:** confirmar con ops/mordmora el dominio público de la API
> de pagos (el servicio corre internamente en el puerto 8000; es el mismo que ya
> sirve `/auth` y `/subscriptions`). En este documento se nombra `{PAGOS_API}`.
> El shape de respuesta de pagos puede diferir del POS (`{success,message,data}`):
> validar contra la respuesta real.

### Flujo de registro + prueba gratis

**1. Crear la cuenta** — `POST {PAGOS_API}/auth/register` (sin token)
```jsonc
{
  "first_name": "Juan",
  "last_name": "Pérez",
  "email": "juan@donpedro.com",
  "password": "ClaveDelCliente2026*",
  "business_name": "Supermercado Don Pedro"
}
```

**2. Iniciar sesión en pagos** — `POST {PAGOS_API}/auth/login`
```jsonc
{ "email": "juan@donpedro.com", "password": "ClaveDelCliente2026*" }
```
Devuelve un token **Bearer** (JWT de pagos, distinto del JWT del POS).

**3. Elegir el producto** — `GET {PAGOS_API}/products/all`
De ahí sale el `id_product` (y, para plan pagado, `GET /products/{product_id}/plans`
da el `id_plan`).

**4. Arrancar la prueba** — `POST {PAGOS_API}/subscriptions/trial`
con `Authorization: Bearer <token de pagos>`
```jsonc
{ "id_product": 1 }
```
**Este es el paso que crea el negocio en el POS**, con la fecha de corte de la
prueba. A partir de acá el cliente ya tiene su negocio.

### Flujo de plan pagado (en vez del trial)

**4b. Suscribirse** — `POST {PAGOS_API}/subscriptions/` con el token Bearer
```jsonc
{ "id_product": 1, "id_plan": 2 }
```
Lleva al checkout de Epayco. El webhook de Epayco (`POST /payments/webhook`)
activa el negocio cuando el pago se confirma; el frontend no hace ese paso.

## Detalle crítico: la contraseña del POS no es la de pagos

Cuando pagos crea el negocio en el POS, le asigna una **contraseña temporal que
genera pagos**, NO la que el cliente puso en `/auth/register`. Es decir:

- La contraseña de `/auth/register` sirve para entrar **a pagos**.
- Para entrar **al POS** (`https://pymes.axoncompany.com.co` → login del POS) el
  cliente necesita esa **contraseña temporal**.

**Hay que coordinar con el equipo de pagos cómo se le entrega al cliente.** Hoy
pagos la guarda internamente (`sub.pos_temp_password`). Opciones a confirmar:
- Mostrarla tras el trial (p. ej. vía `GET {PAGOS_API}/subscriptions/me`), o
- Enviarla por correo, o
- Que el cliente entre al POS y use **"¿Olvidaste tu contraseña?"**
  (`POST /api/auth/forgot-password` del POS) para fijar la suya.

Mientras no se defina esto, un cliente puede registrarse y **no poder entrar al
POS**. Es el punto que más urge cerrar.

## Checklist para el frontend

1. [ ] Cambiar `/register` para que llame a `{PAGOS_API}/auth/register` +
       `/auth/login` + `/subscriptions/trial`, **no** a `/api/tenants/register` del POS.
2. [ ] Confirmar con ops/mordmora la base URL pública de la API de pagos.
3. [ ] Quitar cualquier uso del header `X-Provisioning-Secret` del frontend
       (si existe, es un riesgo de seguridad).
4. [ ] Validar el shape real de las respuestas de pagos (puede no ser
       `{success,message,data}` como el POS).
5. [ ] Definir con pagos cómo recibe el cliente su contraseña del POS y
       reflejarlo en la UI post-registro.

## Estado del backend

- **CORS del POS** (`api.axonpospymes.com`): resuelto, permite
  `axonpospymes.com`, `www.axonpospymes.com` y `pymes.axoncompany.com.co`.
- **CORS de pagos**: ya permitía `pymes.axoncompany.com.co`.
- **No hay cambios de backend pendientes para esto.** El 401 del POS es por diseño.

# Entorno de staging — información para el frontend

Backend de pruebas del POS, aislado de producción.

## Endpoint

```
http://72.61.73.95:18081
```

- **Swagger:** http://72.61.73.95:18081/swagger
- **Base de datos:** separada de producción (`axon_master_staging`), los datos de prueba no afectan clientes reales.
- **CORS:** abierto (`*`), cualquier origen puede conectar.
- **HTTPS:** no hay. Es solo para pruebas internas.

## Diferencias con producción

| | Producción | Staging |
|---|---|---|
| Dominio | `https://api.axonpospymes.com` | `http://72.61.73.95:18081` |
| Auto-registro | Deshabilitado | **Habilitado** |
| Trial | 5 días | **365 días** |
| Swagger | Oculto | Visible |
| Branch | `main` | `feature/service-orders` |

## Levantar tu propio container de frontend en la misma VPS

Puedes apuntar tu frontend-staging a `http://72.61.73.95:18081` como `VITE_API_URL` (o la variable que uses).

Si subes tu container al VPS, usa un puerto distinto (ej. `3001`) para evitar colisiones. Luego accedes así:

- Backend staging: `http://72.61.73.95:18081`
- Frontend staging: `http://72.61.73.95:<tu-puerto>`

## Avisar si algo se cae

Si el backend de staging deja de responder, avísame por el canal del equipo. El reinicio es rápido.

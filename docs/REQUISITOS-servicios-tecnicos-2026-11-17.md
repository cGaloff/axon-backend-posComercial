# Módulo de Servicios Técnicos — Documento de Requerimientos — 2026-11-17

Para revisión y **visto bueno** antes de construir. Lenguaje de negocio; el
detalle técnico vive en `DESIGN-service-orders-2026-11-17.md` (se actualizará al
aprobar estos requerimientos).

Cómo usar este documento: cada requerimiento está numerado (RF-xx). Marca
**aprobado / ajustar / descartar** en cada uno. Al final hay decisiones (ya
resueltas y pendientes), firma y un anexo con las plantillas de inspección.

> **Decisiones cerradas el 2026-11-17** (ver §9): directorio de clientes simple
> en v1 · notificación por **correo automático + WhatsApp asistido** · **5
> plantillas** de inspección fijas · **marca** del repuesto en atributos,
> normalizada a mayúsculas y con sugerencia.

---

## 1. Visión

Hoy el sistema atiende negocios de **venta** (POS: productos, inventario,
facturación). Muchos negocios además **prestan servicios**: talleres de
reparación de computadores, celulares, consolas, TV y electrodomésticos, y
empresas de servicios variados (fumigación, carpintería, etc.).

Queremos soportar ese trabajo sin que compren otra herramienta. La pieza central
es la **orden de servicio**: el documento que sigue un trabajo desde que entra
hasta que se entrega, se cobra y se le informa al cliente. El módulo **reutiliza**
inventario, facturación, usuarios/permisos, PDF y correo que ya existen, y agrega
lo nuevo: las órdenes, su ciclo de vida, la ficha de inspección, el informe y un
directorio de clientes.

## 2. A quién va dirigido

- **Talleres de reparación** (equipos con marca, modelo, serie): computadores,
  celulares, consolas, TV, electrodomésticos.
- **Servicios generales sin equipo** (fumigación, carpintería, mantenimiento).
- **Negocios mixtos:** venden *y* reparan.
- **Negocios solo de servicios:** el mismo sistema con la venta al público oculta.

## 3. Alcance en una frase

Registrar, inspeccionar, dar seguimiento, cobrar, **informar al cliente** y dejar
trazabilidad de **órdenes de servicio**, consumiendo repuestos del inventario
existente y liquidando el cobro con la facturación existente.

---

## 4. Requerimientos funcionales

### 4.1 Activación del módulo
- **RF-01.** Un negocio puede **activar o desactivar** el apartado de servicios.
  Desactivado, nada de esto aparece ni afecta su operación de venta.
- **RF-02.** Con servicios activos puede operar **solo servicios**, **solo
  venta**, o **ambos**, sin que uno estorbe al otro.

### 4.2 Clientes y creación de la orden
- **RF-03.** Existe un **directorio de clientes** del negocio (nombre, documento,
  **correo**, **teléfono**). Se puede buscar, crear y editar.
- **RF-04.** Crear una orden **eligiendo un cliente del directorio** o creando
  uno nuevo al vuelo, y registrando **el problema reportado**.
- **RF-05.** La orden guarda una **copia del contacto** (correo/teléfono) tal como
  estaba al crearla, para que el informe histórico no cambie si el cliente edita
  luego sus datos.
- **RF-06.** La orden puede incluir, **opcionalmente**, los datos del equipo:
  tipo, **marca**, modelo, serie/IMEI y accesorios recibidos.
- **RF-07.** Para servicios sin equipo, la orden puede registrar **dirección** y
  **notas** en lugar de equipo.
- **RF-08.** Cada orden tiene un **número legible y correlativo** por negocio
  (ej. OS-000123).
- **RF-09.** La orden puede tener una **fecha prometida** de entrega.

### 4.3 Ficha técnica de inspección
- **RF-10.** La orden puede incluir una **ficha de inspección** del equipo: una
  lista de **puntos a revisar** según el tipo de equipo (ver **Anexo A**).
- **RF-11.** Cada punto se registra **al ingreso** y **a la entrega**, en dos
  columnas, para comparar el estado antes y después.
- **RF-12.** Cada punto arranca en **"Sin probar"** y se marca **Correcto / Con
  falla**, con una **observación libre** (ahí entra "Manchas", "Distorsión",
  etc.). **"Sin probar" es distinto de "Correcto"**: registrar un resultado no
  ejecuta ninguna prueba, solo deja constancia.
- **RF-13.** La ficha depende del **tipo de equipo**. En v1 el sistema trae **5
  plantillas fijas** (Anexo A); la configuración libre por negocio queda para v2.
- **RF-14.** Si para probar hace falta, se puede registrar el **PIN/patrón de
  desbloqueo del equipo**. **Nunca** se piden ni guardan contraseñas de cuentas
  del cliente (correo, banca, etc.).

### 4.4 Diagnóstico, costos y cotización
- **RF-15.** Registrar el **diagnóstico** del técnico.
- **RF-16.** Durante la atención, **agregar líneas en cualquier momento** de dos
  tipos: **repuestos/accesorios** (del inventario) y **mano de obra** (servicio
  con precio, sin inventario). El sistema **acumula** subtotal, impuestos y total
  **en vivo** a medida que se agregan.
- **RF-17.** El técnico puede **editar el precio y la descripción** de cada línea
  (incluso de un repuesto tomado del inventario). Esas descripciones alimentan el
  informe al cliente.
- **RF-18.** Los repuestos registran **marca** para que el técnico filtre por la
  marca del equipo. La marca se **normaliza a mayúsculas** y el sistema
  **sugiere las marcas ya registradas** al escribir, para no duplicarlas
  ("Samsung"/"samsung" cuentan como una sola: SAMSUNG).
- **RF-19.** Por cada línea/detalle, el técnico **controla si se muestra o no**
  en la cotización e informe que recibe el cliente (insumos o notas internas
  pueden quedar ocultos).
- **RF-20.** El sistema calcula impuestos con las **mismas reglas que las
  ventas**.

### 4.5 Aprobación del cliente
- **RF-21.** Registrar la **decisión del cliente** sobre la cotización:
  **aprobada** o **rechazada** (con motivo).
- **RF-22.** El trabajo de reparación **no avanza** hasta que la cotización esté
  aprobada.

### 4.6 Ejecución y seguimiento
- **RF-23.** La orden avanza por **estados** controlados; solo pasos válidos.
- **RF-24.** Estados v1: *recibido → en diagnóstico → cotizado →
  aprobado/rechazado → en reparación ⇄ en espera de repuesto → listo → entregado
  → cerrado*, más *cancelado*.
- **RF-25.** Asignar un **técnico responsable** a la orden.
- **RF-26.** Cada cambio de estado queda en un **historial** (quién, cuándo,
  de→a, nota).
- **RF-27.** Una orden se puede **cancelar** antes de entregarse, con motivo.

### 4.7 Entrega y cobro
- **RF-28.** Al **entregar**, la orden genera una **venta/factura** con el motor
  actual: mismos impuestos, métodos y división de pago, y mismo ticket/PDF.
- **RF-29.** Al entregar, los **repuestos usados descuentan stock** (una sola
  vez, en la entrega).
- **RF-30.** La orden queda **vinculada a su venta** (un solo flujo de caja e
  inventario).

### 4.8 Informe de servicio y notificación al cliente
- **RF-31.** Generar un **informe del servicio en PDF**, distinto de la factura:
  datos del equipo, **ficha de inspección ingreso vs entrega**, trabajos
  realizados y repuestos (según lo que el técnico eligió mostrar en RF-19), y
  totales. Reutiliza el motor de PDF existente.
- **RF-32.** Cuando la orden queda **lista**, el sistema envía **correo
  automático** al cliente (motor SMTP actual) avisando que su servicio está
  listo, con el detalle y cuándo recoger, enlazando/adjuntando el informe.
- **RF-33.** Además, ofrece **WhatsApp asistido**: el sistema arma el mensaje y
  un enlace `wa.me` con el texto y el enlace al informe; el técnico lo envía
  desde su propio WhatsApp con un toque. (WhatsApp automático por API = v2.)

### 4.9 Gestión y monitoreo
- **RF-34.** Listar y **buscar/filtrar** órdenes por **estado, técnico, cliente,
  rango de fechas** y texto.
- **RF-35.** Ver una **agenda/tablero** por fecha y por técnico, para monitorear
  la carga, **decidir a quién asignar** y qué está por vencer.
- **RF-36.** Ver el **historial de órdenes de un cliente** desde su ficha del
  directorio.
- **RF-37.** Ver el **detalle completo** de una orden: datos, ficha, líneas,
  totales, estado actual, próximos pasos posibles e historial.

### 4.10 Roles y permisos
- **RF-38.** Nuevo rol **Técnico**, para registrar y trabajar órdenes.
- **RF-39.** Permisos separados para **ver**, **operar**, **aprobar la
  cotización** y **entregar/cobrar**.
- **RF-40.** Los permisos de servicios son **independientes** de los de venta.

## 5. Requerimientos no funcionales
- **RNF-01.** Multi-negocio: los datos de servicios de cada negocio quedan
  aislados, igual que el resto del sistema.
- **RNF-02.** Reutiliza la seguridad actual (sesión, bloqueo por suscripción,
  auditoría) sin cambios para el usuario.
- **RNF-03.** Activar servicios **no debe degradar** a los negocios que solo
  venden.
- **RNF-04.** No se guardan **credenciales de cuentas** del cliente (RF-14).

## 6. Qué se reutiliza (no se reconstruye)

| Ya existe | Lo usa servicios para |
|---|---|
| Inventario y productos | Repuestos y accesorios de las órdenes |
| Atributos flexibles del producto (JSONB) | **Marca** del repuesto (normalizada + sugerida) |
| Facturación, impuestos y pagos | Cobrar la orden al entregarla |
| Motor de PDF (facturas) | **Informe de servicio** en PDF |
| Envío de correo (SMTP) | **Notificar al cliente** que su orden está lista |
| Usuarios, roles y permisos | Rol Técnico y permisos de servicios |
| Seguridad, sesión y auditoría | Sin cambios |

Nuevo en este módulo (no existía): **directorio de clientes**, órdenes, ficha de
inspección, informe de servicio y la notificación.

## 7. Fuera de alcance en v1 (candidatos a v2)
- **WhatsApp automático por API** (v1 usa correo automático + WhatsApp asistido).
- Ficha de inspección y estados **configurables** por cada negocio (v1: fijos).
- **Fotos/adjuntos** del equipo o del trabajo.
- **Firma** del cliente en pantalla.
- **Alertas automáticas** por fecha prometida vencida (SLA).
- **Portal público** de seguimiento para el cliente.
- **Garantías** y reingresos ligados a una orden previa.
- Unificar el directorio de clientes con la captura de cliente en **ventas**.

## 8. Criterio de aceptación de la v1 (definición de "listo")
Un negocio puede: activar el módulo; tener un directorio de clientes con contacto;
crear una orden con o sin equipo; llenar la ficha de inspección al ingreso;
diagnosticar y cotizar agregando repuestos (con marca sugerida) y mano de obra con
precio y descripción editables, viendo el total acumularse y eligiendo qué mostrar
al cliente; registrar la aprobación; mover la orden por sus estados con historial;
asignar técnico; monitorear por fecha/cliente/técnico; llenar la ficha a la
entrega; **entregar generando la venta con descuento de inventario**; generar el
**informe PDF** y **notificar por correo** (y WhatsApp asistido). Todo con permisos
propios de servicios.

## 9. Decisiones

### Resueltas (2026-11-17)
1. **Clientes:** directorio simple propio del módulo en v1; la orden guarda copia
   del contacto. Ventas no se toca por ahora.
2. **Notificación:** correo automático (SMTP actual) + WhatsApp asistido (`wa.me`).
   WhatsApp automático por API queda para v2.
3. **Plantillas de inspección:** 5 fijas en v1 (Anexo A), configurables en v2.
4. **Marca del repuesto:** en los atributos del producto (sin columna nueva),
   normalizada a MAYÚSCULAS y con sugerencia de marcas ya registradas.

### Pendientes (requieren tu visto bueno)
5. **Permisos del rol Técnico:** ¿ve precios de **costo**? ¿puede **entregar y
   cobrar**, o eso queda solo para cajero/dueño?
6. **Activación:** ¿la enciende el dueño gratis, o es un **add-on pagado** vía el
   backend de pagos? (No bloquea el desarrollo.)
7. **Numeración:** ¿el correlativo OS-xxxxx es global del negocio o por sucursal?

## 10. Firma / visto bueno

| Rol | Nombre | Aprobado | Fecha |
|---|---|---|---|
| Producto / Dueño | | ☐ | |
| Backend | | ☐ | |
| Frontend | | ☐ | |

> Al aprobar, se actualiza `DESIGN-service-orders-2026-11-17.md` con las entidades
> nuevas (directorio de clientes, ficha de inspección y plantillas, contacto e
> informe, notificación) y se construye de abajo hacia arriba: dominio → base de
> datos → aplicación → API → integración con ventas → informe y notificación.

---

## Anexo A — Plantillas de inspección v1

Puntos iniciales por tipo de equipo. Cada punto se evalúa al **ingreso** y a la
**entrega** con: *Sin probar* (default) · *Correcto* · *Con falla* + observación
libre. Editables en v2.

- **Celular / Smartphone:** Enciende · Pantalla/Táctil · Batería/Carga ·
  Cámaras · Altavoz/Micrófono · Botones · Señal/SIM · WiFi/Bluetooth ·
  Huella/Face ID · Humedad
- **Computador / Laptop:** Enciende/POST · Pantalla · Teclado · Touchpad ·
  Batería/Carga · Puertos USB · Audio · WiFi · Almacenamiento · Temperatura
- **TV:** Encendido · Imagen · Sonido · HDMI 1–4 · Antena/TV · USB · AV ·
  Control remoto
- **Consola:** Enciende · Video/HDMI · Audio · Lector de discos ·
  Puertos/controles · Temperatura · Red · Almacenamiento
- **Genérico:** puntos libres (para rubros sin equipo; la ficha es opcional)

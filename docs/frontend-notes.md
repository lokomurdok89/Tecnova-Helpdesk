# Notas frontend

**Ejecución:** después de levantar la API con [la guía de la raíz](../README.md#quick-start), en `frontend/` ejecutar `npm.cmd ci --ignore-scripts --no-audit` y `npm.cmd start`. Abrir [la mesa local](http://127.0.0.1:4200). El proxy reenvía `/api`; token y perfil quedan en memoria.

| Responsabilidad | Ejemplos y motivo de la separación |
|---|---|
| `core/auth`, `core/http` | Sesión, guards, interceptores, endpoints y errores. El login confirma el perfil real con GET sesión antes de activar la identidad. Cambiar de sesión cancela lecturas pendientes. Los guards mejoran navegación; no protegen recursos del servidor. |
| Contenedores | `Login`, `DashboardPage`, `TicketList`, `TicketForm`, `TicketDetail` y shell `App`: coordinan navegación, señales, carga/error, formularios o acciones. `TicketConversation` encapsula estado del hilo, acotado al detalle. |
| `shared/` | `MetricCard` recibe etiqueta/valor y admite contenido proyectado; `Pagination` recibe página/límite y emite la página solicitada. No conocen clientes HTTP ni tickets. |
| Presentación en el feature | `TicketTable` recibe la misma colección tipada tanto en bandeja como en recientes. `CommentThread` renderiza mensajes y pide reintento; `CommentForm` recibe un formulario tipado y emite publicación. La página decide qué hacer. |

Se prefirieron HTML semántico, inputs/outputs y tokens CSS antes que crear un wrapper para cada botón, etiqueta o campo. La identidad histórica sale de los datos del comentario; «tú» compara el ID del autor con el de sesión. Los colores se refuerzan con texto. Al perder acceso, el detalle se retira y el foco vuelve al enlace de regreso solo si estaba en el contenido eliminado. No hay polling: una pantalla abierta no recibe notificaciones instantáneas; la siguiente operación protegida sí comprueba el acceso.

Los avisos tipo toast aparecen junto al flujo que los produjo, no en una cola global. Un 404 de ticket conserva el texto neutral «Ticket no encontrado», invita a volver a la bandeja y no muestra identificadores de diagnóstico. El login usa el mismo mensaje para credenciales rechazadas, sin distinguir la cuenta de la contraseña. Si una búsqueda filtrada termina sin coincidencias, se anuncia una vez de forma cortés; no se anuncia mientras se escribe ni se confunde con una bandeja vacía. Los avisos no caducan por tiempo ni toman foco. Permanecen las validaciones de campo, los reintentos pertinentes y el diagnóstico de otros errores cuando ya se mostraba.

**Tres mejoras futuras, no implementadas:**
1. Notificación de revocación a pestañas abiertas si se necesita actualización inmediata, sin reemplazar la autorización en cada operación.
2. Extender la matriz manual a lector de pantalla y navegadores distintos de Chromium antes de declarar compatibilidad general.
3. Si un piloto muestra latencia de búsqueda, medirla con datos representativos y evaluar ajuste de consultas o cancelación; evitar cachés compartidas con resultados autorizados.

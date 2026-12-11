# Gestión de incidencias por entregas fallidas

**Caso de análisis del [examen, §4](../Examen_Tecnico_Fullstack_NET_Frontend.md).** Propuesta para discusión, no sistema implementado. No modifica el Helpdesk, sus estados, usuarios, API ni la elección de SQLite. No se proporcionaron código, contratos ni esquema del portal Java: el diseño especifica **cómo** interpretarlo sin inventar su estructura.

## A. Qué debe resolver

| ID | Requisito | Cómo se reconocería su cumplimiento |
|---|---|---|
| R1 | El operador registra una incidencia cuando falla una entrega. | Con una referencia de entrega válida y un motivo, obtiene un identificador; una referencia no verificable no se presenta como validada. |
| R2 | El supervisor asigna responsables y cambia estados. | El servidor valida rol, ámbito y transición. Un operador no adquiere esos permisos cambiando el cuerpo de una petición. |
| R3 | Historial de cambios para auditoría. | Se puede reconstruir quién hizo qué y cuándo; la incidencia nunca cambia sin su correspondiente entrada de historial. |
| R4 | API para la web y terceros. | Contrato versionado, lista paginada, códigos de error consistentes. Un tercero solo ve los recursos y operaciones concedidos a su cliente. |
| R5 | Integración de solo lectura con el portal Java. | El módulo resuelve la referencia de entrega sin actualizar el legado; puede distinguir «no existe» de «fuente no disponible». |
| R6 | Autenticación, autorización por rol y validación desde el inicio. | Las operaciones no concedidas se deniegan también por API. Pruebas de separación entre delegaciones/clientes antes de la demo. |
| R7 | Atender jornadas pico de **10.000 incidencias/día**. | Medir distribución de llegadas, mezcla de lecturas/escrituras y latencia del legado; probar una ráfaga representativa y observar colas de peticiones, fallos y p95. El total diario no fija el pico por segundo. |
| R8 | Releases Scrum quincenales. | Cada incremento tiene criterios verificables, demo, límites documentados y una decisión de salida. |

**Supuestos a validar**, no obligaciones del examen: referencia estable de entrega, identidad corporativa, alcance operativo por delegación y una base relacional propia. No se presupone un proveedor cloud ni un motor concreto para este módulo.

**Preguntas de descubrimiento:** (1) ¿Qué identificador estable enlaza la entrega y quién certifica el fallo? (2) ¿Puede haber incidencias distintas por intentos sucesivos de una entrega? (3) ¿Quién puede ser responsable y qué delegaciones cubre cada supervisor? (4) ¿Qué transiciones, reaperturas y motivos son obligatorios? (5) ¿Qué terceros consultan o escriben, y con qué ámbito contractual? (6) ¿Se acepta diferir el alta si falla Java? (7) ¿Qué retención, acceso y nivel de inmutabilidad exige auditoría? (8) ¿Cuáles son la ráfaga máxima, latencia admisible y objetivos de recuperación?

## B. Diseño propuesto

[Abrir el diagrama de arquitectura interactivo](../architecture/atlas/logistica.html) · [Fuente editable](../architecture/atlas/logistica.json).

**Un servicio .NET modular, una web operativa y una base relacional propia.** La web separa bandeja/registro para operadores y asignación/seguimiento para supervisores. La API expone DTOs; los casos de uso coordinan identidad, autorización y transacciones; el dominio valida cambios; infraestructura implementa persistencia y un adaptador de entregas. Terceros consumen la misma API por HTTPS con credenciales de aplicación, permisos explícitos y límites por cliente. No confían en una sesión de navegador. No se justifica una malla de microservicios por el volumen diario por sí solo.

| Entidad o referencia | Responsabilidad y regla propuesta |
|---|---|
| **Incidencia** | ID propio, referencia externa de entrega, motivo, estado, responsable opcional, ámbito, creador, fechas UTC y versión. La entrega sigue perteneciendo al legado; no hay FK entre sistemas. |
| **Actor / responsable** | Referencia estable al directorio, no copia de contraseñas. El actor de la operación proviene del principal validado. Un supervisor solo asigna a un responsable habilitado dentro de su ámbito. |
| **Cambio de incidencia** | Relación 1:N. Secuencia por incidencia, tipo de evento, valores anteriores/nuevos pertinentes, actor, instante UTC y correlación. Historial de negocio de solo adición; no es el log de diagnóstico. |

**Flujo.** (1) El operador envía motivo y referencia. La API comprueba identidad y ámbito, valida longitud/formato y consulta la entrega por el adaptador. Si el legado confirma el fallo, registra el alta y el primer evento en la misma transacción. (2) Un supervisor consulta la cola de su ámbito y asigna responsable; una versión esperada evita sobrescribir un cambio concurrente. (3) El supervisor cambia el estado; como punto de partida, *Registrada → En atención → Resuelta*. La asignación se audita por separado, no se confunde con un estado. Transiciones definitivas y reapertura requieren respuesta del negocio. (4) Un lector autorizado consulta la secuencia desde la API. Un reintento técnico del mismo alta podría usar una clave de idempotencia por cliente; no imponer «una sola incidencia por entrega» sin aclarar R1.

**Cómo descubrir el legado sin escribir en él:**

1. Solicitar inventario o acceso de lectura autorizado: módulos Java, controladores/servlets, servicios, DTOs, persistencia y documentación de despliegue disponibles. Trazar una consulta de entrega desde la entrada hasta su fuente; registrar evidencia y propietarios. Nada de esto se da por inspeccionado.
2. Confirmar con el equipo Java identificadores, estados, contratos de autenticación, permisos, estabilidad, errores y límites. Elaborar una correspondencia entre campos, con ejemplos anonimizados de referencia encontrada/no encontrada. Una clase o tabla interna no se convierte por defecto en contrato público.
3. Preferir una interfaz de **consulta soportada** con identidad técnica de mínimos privilegios, tiempo de espera acotado y trazabilidad. Si solo hay vistas o exportación oficial, negociar una lectura autorizada, su frescura y la propiedad del esquema. Sin interfaz fiable, se bloquea esa integración; no se escribe en Java ni se inventa un endpoint.
4. Una caída del legado se trata como dependencia no disponible (p. ej. 503 con correlación); no como entrega inexistente. El alta síncrona se rechaza sin cambios parciales. Solo introducir *pendiente de verificación* si negocio aprueba esa alternativa.

**Seguridad y operación.** Identidad corporativa para personas; identidad de cliente para terceros. Validar emisor, destinatario y vigencia del token, y rol más ámbito del recurso en cada operación. Autorización antes de contar o paginar. Separar permisos de operación, consulta de historial y administración. No guardar tokens ni direcciones de entrega en logs. Errores propuestos: 400 para entrada inválida, 401 sin autenticación, 403 para una operación no concedida, 404 uniforme para un recurso no visible y 409 por conflicto de versión/transición. No diseñar la retención técnica como si fuese un requisito legal confirmado.

**Observabilidad y rendimiento.** Correlación entre petición, salida al legado y transacción. Medir latencia p50/p95, tasa de fallos/timeouts del legado, conflictos de escritura y antigüedad de incidencias sin asignar (definición a acordar). Separar estas métricas de la auditoría. Índices candidatos por ámbito/estado/fecha y por incidencia/secuencia; validarlos con planes y distribución reales. Alertar cuando una degradación del legado afecte al alta; acordar umbrales con operaciones. No atribuir al diseño resultados de pruebas de carga aún no realizadas.

### C. Dos ADR propuestos

**ADR-L01 — Monolito modular y transacción local.**  
Contexto: cambios de estado, asignación e historial tienen que concordar y el equipo libera cada dos semanas.  
Decisión propuesta: un servicio con límites de módulo y una transacción relacional para cambio + evento.  
Consecuencia: simplifica permisos y recuperación. Reconsiderar partición solo si mediciones o equipos independientes lo justifican.

**ADR-L02 — Adaptador de consulta en lugar de acoplarse a tablas Java.**  
Contexto: dependemos del dato de entrega, pero no somos su dueño ni conocemos aún la interfaz.  
Decisión propuesta: encapsular el mapeo detrás de un puerto de consulta y acordar un contrato de solo lectura con el equipo Java.  
Consecuencia: se puede sustituir la fuente sin cambiar las reglas de incidencias. Un fallo del legado impide la verificación síncrona; no se oculta mediante datos inventados.

## D. Primer sprint · dos semanas

**Objetivo:** demostrar un corte vertical de registro, asignación y auditoría en un entorno de pruebas autorizado. Estimación relativa, no compromiso de capacidad: ajustar tras la exploración del legado.

| ID | Historia | Tamaño |
|---|---|---|
| H1 | Como integrador, quiero identificar el contrato de lectura de entregas para validar referencias sin modificar Java. | M |
| H2 | Como operador, quiero autenticarme y ver mi ámbito para registrar fallos de mi operación. | M |
| H3 | Como operador, quiero registrar una incidencia de una entrega fallida para iniciar su seguimiento. | L |
| H4 | Como supervisor, quiero una bandeja paginada por ámbito y estado para priorizar asignaciones. | M |
| H5 | Como supervisor, quiero asignar un responsable y actualizar el estado para coordinar la resolución. | L |
| H6 | Como supervisor autorizado, quiero consultar el historial para explicar quién cambió la incidencia. | M |
| H7 | Como integrador externo, quiero consultar por API una incidencia concedida a mi cliente para coordinar el seguimiento. | M |
| H8 | Como responsable de operaciones, quiero distinguir un fallo del legado de uno del módulo para responder al incidente correcto. | S |

**Aceptación H3:** dada una entrega fallida verificada y un operador autorizado, el alta devuelve ID y crea exactamente un evento con el actor del token. Si la fuente no responde, no queda un alta parcial y la respuesta contiene correlación, no datos internos.  
**Aceptación H5:** un supervisor del ámbito con versión vigente puede asignar/cambiar estado, y al releer se observa el cambio y su evento en la misma secuencia. Un operador o supervisor fuera de ámbito no modifica nada; una versión desactualizada produce conflicto sin pisar el cambio anterior.

**Secuencia:** semana 1, descubrimiento con Java y operaciones, mapeo de roles y primer corte H1–H3. Semana 2, completar seguimiento, historial y verificación con dos ámbitos; H7 depende del acuerdo de acceso externo. Si falta acceso al legado, demostrar solo lo verificable y señalar qué queda pendiente. Revisión de sprint con operaciones y equipo Java; retrospectiva y decisión sobre la siguiente quincena.

| Riesgo | Mitigación y señal para decidir |
|---|---|
| Contrato Java desconocido o acceso tardío | Acordar dueño y punto de lectura al inicio; si H1 no cierra, no afirmar integración real. |
| Visibilidad excesiva de terceros o supervisores | Matriz de permisos validada por negocio y pruebas negativas por ámbito antes de habilitar el cliente. |
| Ráfagas o latencia del legado superiores a lo previsto | Medir percentiles y probar ráfagas; negociar degradación controlada antes de añadir cachés o colas. |
| Pérdida de cambios concurrentes o huecos de auditoría | Control de versión, transacción con historial y prueba de rollback bajo fallo intermedio. |

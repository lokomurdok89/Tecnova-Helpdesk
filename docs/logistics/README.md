<div align="center">

<img src="../../assets/tecnova-readme.svg" width="520" alt="">

# Parte 04 — Incidencias de logística

<p><strong>Tecnova Helpdesk · Caso de análisis</strong><br>De una entrega fallida a una resolución trazable, con el portal Java en solo lectura.</p>

[Volver al README principal](../../README.md) · [Enunciado original, §4](../Examen_Tecnico_Fullstack_NET_Frontend.md#4-caso-de-análisis-escenario-negocio--decisiones)

[Requisitos](#requisitos) · [Arquitectura](#arquitectura) · [ADR y sprint](#sprint) · [Roadmap](#hoja-de-ruta) · [Pruebas](#plan-de-pruebas) · [Entrega y DoD](#pipeline-propuesto)

<p><strong>8</strong>&nbsp;requisitos · <strong>2</strong>&nbsp;ADR · <strong>8</strong>&nbsp;historias · <strong>2 semanas</strong>&nbsp;de sprint</p>

</div>

> [!NOTE]
> **Propuesta documental.** No está implementada y no cambia el Helpdesk ni su SQLite. El enunciado exige atender jornadas de 10.000 incidencias/día; eso no equivale a un pico por segundo ni a capacidad demostrada. No se inspeccionó el portal Java ni se ejecutaron las pruebas, el pipeline o el despliegue descritos aquí.

<a name="requisitos"></a>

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

<a name="arquitectura"></a>

## B. Diseño propuesto

[![Arquitectura propuesta: mesas operativas y terceros usan la API de incidencias; el módulo persiste su historial localmente y solo lee Java a través de un adaptador.](../architecture/atlas/logistica.svg)](../architecture/atlas/logistica.svg)

[Ver SVG del atlas](../architecture/atlas/logistica.svg) · [Fuente JSON](../architecture/atlas/logistica.json). Para explorar el visor Archify, abre `docs/architecture/atlas/logistica.html` en tu navegador desde el clon.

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

<a name="sprint"></a>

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

## Hoja de ruta

**Diez pasos condicionados a evidencia, no un calendario comprometido.** El primer sprint conserva el alcance del corte vertical; la marcha blanca y producción son fases posteriores, sujetas a decisión de salida.

<p align="center">
  <a href="assets/roadmap-logistica.svg"><img src="assets/roadmap-logistica.svg" alt="Roadmap en diez pasos: descubrir Java, acordar contratos, diseñar, construir el MVP, probarlo, preparar staging, hacer UAT, marcha blanca, despliegue progresivo y estabilización." width="310"></a>
</p>

1. **Descubrimiento en Java.** Conseguir acceso de lectura autorizado y dueño técnico; inventariar módulos, servicios, DTOs y persistencia disponible. Trazar una consulta de entrega real con evidencia. Si no hay acceso, declarar el bloqueo.
2. **Contratos y dependencias.** Acordar identificador de entrega, semántica del fallo, autenticación, ámbitos, disponibilidad, límites y tratamiento de errores. Aceptar ejemplos anonimizados para «encontrada», «no encontrada» y «fuente no disponible» antes de integrar.
3. **Arquitectura y persistencia.** Confirmar límites de los módulos, modelo relacional propio, cambios de estado y transacción de incidencia e historial. Definir recuperación y observabilidad, sin fijar un proveedor no acordado.
4. **Construcción del MVP.** Entregar el corte de registro, asignación, estado e historial dentro de las historias acordadas. El acceso de terceros depende del contrato; no se añadirá un flujo alternativo al alta ni más alcance al MVP.
5. **Pruebas previas.** Cubrir escenarios positivos y negativos según el [plan de pruebas](#plan-de-pruebas). Bloquear el avance ante pérdida de auditoría, un cambio fuera de ámbito o un contrato Java no confirmado.
6. **Staging.** Desplegar el artefacto candidato en un entorno aislado y representativo, con datos sintéticos y acceso de lectura autorizado cuando exista. Verificar permisos, trazas y procedimiento de reversión.
7. **UAT con operadores y supervisores.** Operadores verifican el registro; supervisores, asignación, estado e historial dentro de su ámbito. Registrar resultados, incidencias críticas y aprobación o rechazo de negocio.
8. **Marcha blanca.** Habilitar solo un ámbito piloto con seguimiento acompañado. Contrastar incidencias e historial, sin duplicar escrituras en Java. Conservar una salida clara si el flujo no es aceptado.
9. **Despliegue progresivo.** Ampliar por ámbitos tras revisar señales y aceptación. Detener la ampliación ante regresiones, errores de permisos o fallos del legado que impidan verificar entregas.
10. **Observabilidad, estabilización y rollback.** Revisar errores del módulo y del adaptador, latencia, conflictos y auditoría. Si se exceden los umbrales acordados, deshabilitar el piloto o volver a una versión compatible. Preservar incidencias e historial ya persistidos; si no hay reversión compatible, pausar escrituras y aplicar la recuperación acordada.

**Java no se sustituye ni se migra en esta propuesta.** Una eventual migración histórica queda fuera del MVP y requiere aprobación. Antes de considerarla, validar el mapeo en seco, reconciliar por ID/ámbito los conteos y registros faltantes o duplicados, y ensayar una reversión en el almacenamiento propio sin escribir ni borrar en Java.

## Plan de pruebas

<p align="center">
  <a href="assets/piramide-pruebas.svg"><img src="assets/piramide-pruebas.svg" alt="Pirámide propuesta: unitarias de backend y frontend en la base; integración y contratos en el medio; E2E selectivas arriba. Seguridad, concurrencia y rendimiento atraviesan los niveles." width="620"></a>
</p>

Muchas pruebas unitarias y menos recorridos E2E. La aceptación de usuarios (**UAT**) es humana y complementa la automatización. La matriz define escenarios propuestos: **no son pruebas ejecutadas ni resultados del Helpdesk**.

| Nivel o control | Escenario positivo | Escenario negativo y resultado esperado |
|---|---|---|
| **Unitarias backend** | Motivo válido, transición permitida, asignación por supervisor. | Motivo inválido, usuario no habilitado o transición no concedida: se rechaza sin emitir cambio de dominio. |
| **Unitarias frontend** | Formulario válido y estados de carga, éxito y error comprensibles. | Datos inválidos no se envían; si falla la verificación, no se muestra un alta exitosa y se indica cómo reintentar. |
| **Integración HTTP y persistencia** | Alta, asignación o cambio de estado y su evento quedan en una sola transacción; historial ordenado al releer. | Forzar un fallo entre ambas escrituras: rollback sin cambio parcial ni evento huérfano. |
| **Contrato Java de solo lectura** | Resultado autorizado y válido se mapea a una referencia verificable. | Separar «no existe» de timeout/caída o contrato incompatible; no crear una incidencia verificada ni escribir en Java. |
| **E2E con Playwright** | Operador registra; supervisor de su ámbito asigna, cambia estado y consulta historial. | Sesión de otro ámbito o rol no autorizado no ve ni modifica el recurso por navegación, lista o enlace directo. |
| **Seguridad y autorización** | Un tercero autenticado lee solo lo concedido a su cliente; el supervisor opera dentro de su ámbito. | Token inválido, tercero de otro cliente, operador que intenta reasignar o cambio de ámbito desde el cuerpo: denegar en API; ni conteos ni paginación exponen casos ajenos. |
| **Concurrencia** | La actualización con la versión vigente persiste un único cambio y evento. | Dos supervisores escriben con la misma versión: solo una operación cambia estado; la otra devuelve conflicto sin pisar el historial. |
| **Rendimiento y resiliencia** | Distribución de llegadas y mezcla de operaciones representativas; medir p95, errores, esperas y latencia del adaptador. | Ráfaga o Java degradado: observar timeout acotado, ausencia de altas parciales y recuperación; superar límites acordados bloquea la salida. |
| **UAT en staging** | Operadores y supervisores completan sus tareas con datos sintéticos. Denegar correctamente una acción fuera de ámbito también pasa. | Poder ver o modificar fuera de ámbito, o denegar una acción a un supervisor autorizado, es un defecto bloqueante: no se aprueba la marcha blanca. |

**Evidencia para decidir:** caso y datos de prueba, versión del artefacto, resultado esperado/observado y responsable. Los umbrales de rendimiento y recuperación se acuerdan con Operaciones; se miden tanto en una carga representativa como con respuestas lentas o una caída controlada de la dependencia. No se deduce un caudal de la cifra diaria del examen.

## Pipeline propuesto

<p align="center">
  <a href="assets/pipeline-logistica.svg"><img src="assets/pipeline-logistica.svg" alt="Pipeline propuesto: PR, build, análisis, unitarias, integración y contratos, staging, E2E, seguridad y rendimiento, aprobación, despliegue progresivo y observabilidad con rollback." width="310"></a>
</p>

| Tramo | Control para promover |
|---|---|
| **PR → build → análisis → unitarias** | Revisión de alcance y aceptación; compilación reproducible; análisis de calidad y dependencias; unitarias de backend y frontend. Un fallo impide promover. |
| **Integración y contratos → staging** | Verificar HTTP, persistencia/rollback y el contrato de lectura de Java. Promover el mismo artefacto identificado a staging solo con evidencia y entorno aislado. |
| **E2E → seguridad y rendimiento → aprobación** | Ejecutar Playwright y los escenarios de aislamiento, concurrencia y ráfaga. Aprobación de negocio y Operaciones con UAT y evidencia; corregir si hay un control bloqueante. |
| **Despliegue progresivo → observabilidad y rollback** | Habilitar por ámbito, inspeccionar métricas, trazas y auditoría. Ante degradación o acceso incorrecto, detener la ampliación y aplicar la reversión acordada sin borrar el historial. |

> [!NOTE]
> Este pipeline es un diseño, no un flujo CI/CD configurado. Los SVG son las vistas de lectura. Para el modo interactivo, abre localmente `docs/logistics/assets/roadmap-logistica.html` o `docs/logistics/assets/pipeline-logistica.html` desde el clon. Fuentes: [roadmap JSON](assets/roadmap-logistica.json) · [pipeline JSON](assets/pipeline-logistica.json).

## Definition of Done (DoD)

Un incremento de la quincena se considera terminado cuando:

- **Aceptación:** los criterios de las historias comprometidas están cumplidos y verificados; se muestran a negocio en la revisión del sprint.
- **Revisión:** hay revisión por pares de los cambios, decisiones y riesgos, sin hallazgos bloqueantes pendientes.
- **Pruebas:** pasan las pruebas positivas y negativas aplicables; la evidencia incluye aislamiento y atomicidad cuando corresponda. Lo no ejecutado queda identificado y no se declara aprobado.
- **Seguridad:** se comprueban identidad, permisos por rol y ámbito y protección de datos en respuestas, auditoría y logs.
- **Contratos:** los contratos modificados están versionados y contrastados con sus consumidores. Cualquier afirmación de integración Java exige un contrato confirmado; si falta, la parte bloqueada se explicita.
- **Observabilidad:** se comprueban correlación, señales de fallo, alarmas y un procedimiento de reversión para el cambio propuesto.
- **Documentación:** se actualizan documentación de uso, reglas, contratos y guías de operación afectados, con limitaciones explícitas.
- **Demostración:** hay un incremento reproducible en un entorno autorizado con datos sintéticos, más una decisión explícita de salida o de bloqueo.

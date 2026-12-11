# Arquitectura del Helpdesk

[Explorar el atlas Archify](atlas/index.html) · [Ver la vista general](atlas/general.svg) · [Volver al producto](../../README.md)

El atlas contiene ocho vistas de la aplicación y una de logística (propuesta). Cada tarjeta ofrece HTML interactivo, SVG portable y su fuente JSON. Para regenerar un visor con Archify instalado, abre el JSON correspondiente con su flujo de render y conserva las rutas relativas del atlas; no se necesita Archify para leerlo ni para arrancar la aplicación.

| Vistas | Fuentes complementarias |
|---|---|
| [Capas](atlas/capas.html) y [CQRS](atlas/cqrs.html) | [Dependencias de compilación](models/project-dependencies.mmd), [UML del dominio](models/domain-uml.mmd), [alta de ticket](models/create-ticket.mmd), [pipeline](models/request-pipeline.mmd) |
| [Autorización](atlas/autorizacion.html), [colaboración](atlas/colaboracion.html) y [ciclo de estado](atlas/ciclo.html) | [Identidad por recurso](models/identity-authorization.mmd), [revocación](models/security-collaboration.mmd) |
| [Modelo EF/SQLite](atlas/modelo-er.html) y [Angular](atlas/angular.html) | [Tablas de la aplicación](models/sqlite-er.mmd); el [modelo SQL del examen](models/sql-er.mmd) es independiente |

## Seguridad

La autenticación valida el JWT. El servidor utiliza el sujeto para consultar rol y cuenta habilitada, y decide con la propiedad/asignación del ticket en ese momento. Ni el rol mostrado en Angular ni haber comentado antes otorgan acceso.

| Acción | Solicitante propietario | Otro solicitante | Soporte asignado | Soporte no asignado |
|---|---:|---:|---:|---:|
| Detalle, capacidades y lectura de comentarios | Sí | 404 | Sí | 404 |
| Publicar comentario, incluso cerrado | Sí | 404 | Sí | 404 |
| Editar campos principales | Sí | 404 | 403 | 404 |
| Cambiar estado | Sí, según transición | 404 | 403 | 404 |
| Solicitar o retirar soporte (idempotente) | Sí | 404 | 403 | 404 |

- Crear ticket: cualquier solicitante habilitado; soporte recibe 403. Lista, totales, prioridades, estados y recientes se filtran **antes** de contar o paginar: solo propios para solicitantes, solo asignados para soporte.
- Sin identidad válida (incluida cuenta deshabilitada), 401. Para recursos fuera del ámbito, el mismo 404 que para uno inexistente. Si el actor puede ver el recurso pero no ejecutar la acción, 403. Si es competente, las entradas semánticamente inválidas reciben 400. JSON malformado puede recibir 400 del binder. Concesión sin una única cuenta de soporte habilitada o transición incompatible: 409. Se devuelve ProblemDetails con identificador de diagnóstico, no trazas internas.
- El servidor selecciona por rol Support y estado habilitado, no por el alias de demo. Solo asigna si hay exactamente una cuenta elegible; con cero o varias devuelve 409 sin cambiar el ticket. PUT no acepta destinatario ni actor. Un DELETE no borra comentarios ni depende de caducar el JWT. Rol histórico y autor permanecen aunque cambie el acceso; las escrituras concurrentes no pueden separar el permiso comprobado de la transacción.
- Solo Demo incluye una contraseña pública para tres identidades sintéticas; no exponer el servicio fuera de loopback ni reutilizar esa contraseña. La firma JWT sigue siendo local y privada. Ver el [procedimiento de demo](../../README.md#quick-start). Las bases antiguas conservan los hashes, incluida cualquier contraseña conocida que el evaluador haya elegido antes. No exponer esas bases.
- Límite: el proyecto no incluye portal de usuarios, rotación de credenciales, recuperación de cuentas, revocación global de tokens ni autenticación empresarial. No es una configuración productiva.

## Contrato HTTP

La especificación ejecutable está en [Swagger local](http://127.0.0.1:5080/swagger/). Las 13 operaciones mantienen el contrato del producto: el cliente no controla autoría, identidad ni fecha. Todos los endpoints salvo el login requieren JWT.

| Recurso | Operaciones |
|---|---|
| Sesión | POST /api/auth/login · GET /api/session |
| Resumen | GET /api/dashboard |
| Tickets | GET y POST /api/tickets · GET y PUT /api/tickets/{id} · PATCH /api/tickets/{id}/status |
| Hilo | GET y POST /api/tickets/{id}/comments; la lectura admite includeAuthorKind=true para pedir el rol histórico |
| Asignación | GET, PUT y DELETE /api/tickets/{id}/support |

El listado admite status, priority, q, page y pageSize. Los errores se devuelven como ProblemDetails; ver [controladores](../../backend/src/Helpdesk.Api/Controllers/) y [pruebas HTTP](../../backend/tests/Helpdesk.Api.Tests/) para cuerpos, transiciones y códigos de respuesta.


[Decisiones backend](../backend-decisions.md) · [Notas de ejecución y diseño frontend](../frontend-notes.md).

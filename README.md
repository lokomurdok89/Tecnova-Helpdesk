# Tecnova Helpdesk

**Una incidencia, una conversación y un límite de acceso claro.** El solicitante registra el problema, comparte el ticket con soporte cuando lo necesita y puede retirar ese acceso sin perder las respuestas.

![ASP.NET Core 8 · Angular 21 · EF Core 8 · SQLite](assets/stack.svg)

[![Reproducir la demostración de Tecnova Helpdesk: dashboard del solicitante](assets/portada-video.png)](assets/tecnova-demo-optimizada.mp4)

**[Ver video de demostración · 1:19](assets/tecnova-demo-optimizada.mp4)**

Una incidencia de conectividad en recepción recorre el ciclo completo: alta, solicitud de ayuda, colaboración, denegación de acceso a un tercero, resolución y revocación de permisos. La miniatura abre el archivo MP4; si el visor no lo reproduce, descárgalo. [Reproducir el recorrido](#recorrido).

## Quick Start

Windows con **PowerShell 7.4+**, SDK compatible con `net8.0`, runtimes **.NET 8 y ASP.NET Core 8**, **Node 24** (o 22.12+ de la rama 22) y npm. Git solo es necesario para clonar. La primera instalación descarga desde **nuget.org** y **registry.npmjs.org**. SQLite viene con la aplicación; no instales un servidor SQL para el Helpdesk.

**Obtén una copia nueva.** Si recibiste el ZIP, extráelo y abre PowerShell en la carpeta que contiene este README. Si recibiste un repositorio Git local o una URL, ejecuta:

```powershell
$origen = Read-Host 'Ruta o URL del repositorio facilitado para la evaluación'
git clone --no-hardlinks -- "$origen" Tecnova-evaluacion
cd Tecnova-evaluacion
```

**Arranque automatizado** (recomendado), desde la raíz:

```powershell
./scripts/Start-Helpdesk.ps1
./scripts/Test-Helpdesk.ps1
# Al terminar la evaluación:
./scripts/Stop-Helpdesk.ps1
```

**¿Vacío o con muestra?** El comando anterior inicia sin tickets en una copia nueva. Para explorar KPIs y colaboración con datos sintéticos, elige en su lugar:

```powershell
./scripts/Start-Helpdesk.ps1 -SampleData
./scripts/Test-Helpdesk.ps1 -SampleData
# Al terminar:
./scripts/Stop-Helpdesk.ps1 -SampleData
```

La muestra inicial contiene 300 tickets y 900 comentarios sintéticos. Usa su propia SQLite, separada de la normal y de la manual. No alimenta una base preexistente ni se activa en producción. En la misma copia solo puede estar activa una modalidad automatizada: detén la anterior con su comando de parada antes de cambiar. Para usar ambas a la vez, usa dos clones y puertos distintos. Si un servicio ajeno ocupa los puertos predeterminados, indica otros con `-ApiPort` y `-WebPort`.

[Angular · login](http://127.0.0.1:4200/login) · [API · salud](http://127.0.0.1:5080/health/live) · [Swagger UI](http://127.0.0.1:5080/swagger/) · [OpenAPI JSON](http://127.0.0.1:5080/swagger/v1/swagger.json).

El arranque compila Angular y .NET, aplica las migraciones e inicializa las cuentas en loopback. Si los puertos están ocupados, indica por ejemplo `-ApiPort 5581 -WebPort 5580`. Repetir el arranque con los mismos puertos verifica la instancia; pararla conserva la SQLite en `artifacts/helpdesk-local/`. No uses `-Offline` la primera vez. Si la restauración falla, verifica los runtimes y el acceso a los registros antes de reintentar.

<details>
<summary><strong>Instalación manual: comandos para dos terminales</strong></summary>

Abre dos ventanas de PowerShell en la raíz. Esta modalidad usa su propia SQLite, separada de la automatizada.

**Terminal 1 — migraciones y API:**

```powershell
. ./scripts/Helpdesk.Local.ps1
Assert-ExclusiveLoopbackConfiguration (Join-Path $PWD.Path 'backend/src/Helpdesk.Api')
Set-Location backend
dotnet tool restore --configfile ../scripts/NuGet.Config
dotnet restore Helpdesk.sln --configfile ../scripts/NuGet.Config
dotnet build Helpdesk.sln -c Release --no-restore

$folder = Join-Path (Split-Path -Parent $PWD.Path) 'artifacts/helpdesk-manual'
New-Item -ItemType Directory -Path $folder -Force | Out-Null
$env:HELPDESK_SQLITE_PATH = Join-Path $folder 'helpdesk.sqlite'
dotnet tool run dotnet-ef database update --project src/Helpdesk.Infrastructure --configuration Release --no-build

$env:ASPNETCORE_ENVIRONMENT = 'Demo'
$env:DOTNET_ENVIRONMENT = 'Demo'
$env:ASPNETCORE_URLS = 'http://127.0.0.1:5080'
$env:Jwt__SigningKey = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
@('DemoUsers__First__Email', 'DemoUsers__Second__Email', 'DemoUsers__First__Password',
  'DemoUsers__Second__Password', 'DemoUsers__Support__Password') | ForEach-Object {
    if (Test-Path -LiteralPath "Env:$_") { Remove-Item -LiteralPath "Env:$_" }
}
dotnet run --project src/Helpdesk.Api -c Release --no-build --no-launch-profile
```

**Terminal 2 — Angular:**

```powershell
Set-Location frontend
npm.cmd ci --ignore-scripts --no-audit --registry=https://registry.npmjs.org
$env:HELPDESK_API_ORIGIN = 'http://127.0.0.1:5080'
node node_modules/@angular/cli/bin/ng.js serve --host 127.0.0.1 --port 4200
```

Si escoges otro puerto API, cambia también el origen del proxy. En modo manual, detén ambos servicios con Ctrl+C en **sus** terminales. Los scripts de la opción administrada no detienen procesos manuales.

</details>

## AI-Assisted Setup

Copia este prompt en un agente con terminal. La aplicación no necesita plugins ni configuraciones globales de agentes.

```text
Instala Tecnova Helpdesk para evaluación local. Usa la ruta Git, URL o ZIP que
te facilité. Si no la tienes, pídemela; no inventes un remoto. Clona en una
carpeta nueva (o extrae el ZIP) y lee README.md y AGENTS.md de esa copia.
Verifica Windows, PowerShell, .NET 8, Node y npm según Quick Start. No instales
herramientas sin permiso. Pregúntame si quiero iniciar sin tickets o con una muestra sintética. Si elijo muestra, añade -SampleData a los scripts Start, Test y Stop; si no, omítelo. En la raíz ejecuta ./scripts/Start-Helpdesk.ps1 con
acceso a NuGet y npm. Si los puertos están ocupados, elige dos puertos libres
con -ApiPort y -WebPort, sin detener servicios ajenos. Usa solo loopback.
Ejecuta ./scripts/Test-Helpdesk.ps1: comprueba Angular, API, Swagger y acceso
de las tres cuentas a sus dashboards. Déjala funcionando. Informa las URLs,
los usuarios, dónde está su clave pública y cómo ejecutar Stop-Helpdesk.ps1.
No cambies código ni políticas, no borres datos y no imprimas JWT ni firmas.
Si algo falla, indica el paso y el error sin secretos; no declares éxito.
```

## Usuarios de demostración

| Usuario | Correo o identificador para entrar | Contraseña de demo | Capacidades | Escenario |
|---|---|---|---|---|
| Solicitante A | `primera@example.test` | `1234567890` | Crea, edita y cierra sus tickets; concede o retira soporte. | Propietario de la incidencia de recepción. |
| Soporte | `demo.support` (alias, no correo) | `1234567890` | Lee y comenta únicamente tickets asignados; no los edita ni cambia el estado. | Responde desde una sesión independiente. |
| Solicitante B | `segunda@example.test` | `1234567890` | Gestiona sus propios tickets, no los de A. | No ve el ticket ajeno en la bandeja ni por su enlace. |

El [seed](backend/src/Helpdesk.Infrastructure/Persistence/Seeders/DataSeeder.cs) crea solo cuentas ausentes: **no restablece contraseñas**. La clave es pública exclusivamente para la demo local. El alias no decide la asignación: el servidor exige **una única cuenta habilitada con rol Support**; con cero o varias devuelve `409` sin modificar el ticket.

Las cuentas se configuran en [appsettings.Demo.json](backend/src/Helpdesk.Api/appsettings.Demo.json). La firma JWT se genera al arrancar; no está en Git. Tras reiniciar debes volver a iniciar sesión.

<a id="recorrido"></a>

## Recorrido del producto

1. **Solicitante A:** crea una incidencia. En la bandeja puedes buscar por título o descripción, filtrar por estado o prioridad y cambiar de página. Abre el detalle y solicita soporte.
2. **Soporte:** en otra sesión, encuentra el ticket asignado y responde. Puede leer y comentar, pero no editar ni cambiar el estado.
3. **Solicitante B:** no ve la incidencia de A, ni siquiera con el enlace directo. A puede avanzar de Open a InProgress, Resolved y Closed, y retirar el soporte. La conversación se conserva; soporte ya no puede abrir el recurso.
4. **Dashboard:** solo cuenta tickets visibles. Un crítico activo tiene prioridad Critical y estado Open o InProgress. Las distribuciones son por estado y prioridad; los cinco recientes se ordenan por creación UTC e ID. Una base nueva no contiene los tickets sintéticos del video.

[![Bandeja de tickets](docs/ui-screenshots/bandeja-1440.png)](docs/ui-screenshots/bandeja-1440.png)

[Ver dashboard de escritorio](docs/ui-screenshots/dashboard-1440.png) · [Ver conversación en móvil](docs/ui-screenshots/conversacion-390.png)

## Arquitectura y seguridad

[![Mapa del Helpdesk: Angular, API y persistencia](docs/architecture/atlas/general.svg)](docs/architecture/atlas/general.html)

**[Explorar los nueve diagramas Archify](docs/architecture/atlas/index.html)** · [Decisiones backend](docs/backend-decisions.md) · [Notas frontend](docs/frontend-notes.md) · [Matriz de permisos por recurso](docs/architecture/README.md#seguridad). Si el visor del repositorio muestra el HTML como texto, abre el archivo desde el clon con tu navegador.

La API adapta HTTP; Application coordina casos de uso con MediatR y FluentValidation, Domain protege las reglas e Infrastructure implementa la persistencia con EF Core/SQLite. Las referencias de compilación son Api → Application e Infrastructure; Infrastructure → Application y Domain; Application → Domain. Angular guarda el JWT en memoria. La API resuelve permisos en cada operación: `401` sin autenticación, `404` para un recurso ajeno o inexistente y `403` para una operación prohibida sobre un ticket visible. No es una configuración de producción.

**Ejemplo de la API.** Con una sesión de solicitante, crea un ticket y búscalo en su bandeja. El JWT va en la cabecera, nunca en la URL; el servidor toma del token la identidad del creador.

```http
POST /api/tickets
Authorization: Bearer <token-local>
Content-Type: application/json

{"title":"Sin conexión en recepción","description":"El puesto de recepción no puede acceder a la red.","priority":"High"}

GET /api/tickets?status=Open&priority=High&page=1&pageSize=10
Authorization: Bearer <token-local>
```

[Contrato y operaciones](docs/architecture/README.md#contrato-http) · [Swagger local](http://127.0.0.1:5080/swagger/)

## Cumplimiento del examen

| Tarea | Entregable | Evidencia |
|---|---|---|
| Backend · implementado | Tickets, comentarios, validación, seguridad y migraciones | [Controladores](backend/src/Helpdesk.Api/Controllers/), [decisiones y trade-offs](docs/backend-decisions.md), [tests](backend/tests/) |
| Frontend · implementado | Listado, filtros, formularios, detalle, estados, errores y diseño responsive | [Features](frontend/src/app/features/), [capturas](docs/ui-screenshots/), [estructura y tres mejoras futuras](docs/frontend-notes.md) |
| SQL · ejecutado | DDL y cardinalidades, cuatro consultas y dos índices | [Ejercicio y reproducción](db/README.md), [planes e IO medidos](db/README.md#resultados-medidos) |
| Logística · propuesta | Requisitos, portal Java, auditoría, dos ADR y sprint | [Caso, decisiones y planificación](docs/logistics/README.md) |

[Enunciado original](docs/Examen_Tecnico_Fullstack_NET_Frontend.md). El apartado práctico exige .NET 8. Las decisiones, notas de frontend, diagramas y caso de análisis están en `docs/`; las capturas en `docs/ui-screenshots/`. Dashboard y colaboración son ampliaciones del producto; logística es solo un caso documental.

## Ejercicio SQL

**SQL Server / T-SQL**, independiente de la SQLite del producto. Incluye [DDL](db/schema.sql), [consultas](db/queries.sql), [índices](db/indexes.sql) y [benchmark reproducible](db/benchmark.sql). En el escenario medido, las lecturas lógicas pasaron de **1.429 a 83**; no se atribuye ese resultado a la API.

[Modelo entidad–relación (SVG)](docs/architecture/models/sql-er.svg) · [Resultados y planes](db/README.md#resultados-medidos)

## Calidad y pruebas automatizadas

| Área | Evidencia de la revisión funcional | Qué demuestra |
|---|---:|---|
| .NET | **137 aprobadas**: 40 dominio · 6 infraestructura · 91 API | Reglas, SQLite y contrato HTTP, incluidas pruebas negativas de autorización. |
| Angular | **46 aprobadas** en 11 suites | Navegación, formularios, errores, recuperación y capacidades por rol. |
| Flujo integrado | 3 sesiones sobre Angular, Kestrel y SQLite | Comentario persistido, aislamiento y revocación. Un `404` protege la existencia del recurso; un `403` impide editar o cambiar el estado a soporte. |

Resultados de la revisión funcional, no porcentajes de cobertura. Para reproducir tras instalar: en `backend/`, `dotnet test Helpdesk.sln -c Release`; en `frontend/`, `npm.cmd run check:structure`, `npm.cmd run build` y `npm.cmd test`. El [recorrido integrado](assets/evidencia-e2e.json) se midió sobre datos de demostración. `Test-Helpdesk.ps1` verifica disponibilidad, las 13 operaciones de Swagger y los tres logins; no sustituye las suites ni altera tickets.

## Caso logístico: ADR y Scrum

[Leer el caso completo](docs/logistics/README.md) · [Abrir el diagrama](docs/architecture/atlas/logistica.html). La propuesta aborda entregas fallidas, responsables y auditoría: monolito modular y transacción local, con un adaptador de lectura para el portal Java. Incluye supuestos, riesgos y un sprint de dos semanas; no afirma haber inspeccionado ni modificado el sistema legado.

## Autor

**Daniel Toledo** · Prueba Técnica Tecnova

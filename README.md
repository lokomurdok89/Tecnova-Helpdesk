<div align="center">

<img src="assets/tecnova-readme.svg" alt="" width="800">

# Tecnova Helpdesk

**Prueba técnica Full Stack · Mesa de ayuda**

Registra incidencias, conversa con soporte y decide quién puede acceder a cada ticket.

<p>
  <img src="assets/readme-badges/dotnet.svg" alt=".NET 8">
  <img src="assets/readme-badges/csharp.svg" alt="C#">
  <img src="assets/readme-badges/angular.svg" alt="Angular 21">
  <img src="assets/readme-badges/typescript.svg" alt="TypeScript">
  <img src="assets/readme-badges/tailwind.svg" alt="Tailwind CSS">
  <img src="assets/readme-badges/ef-core.svg" alt="EF Core 8">
  <img src="assets/readme-badges/sqlite.svg" alt="SQLite">
  <img src="assets/readme-badges/sql-server.svg" alt="SQL Server · ejercicio independiente">
</p>

[Demostración](#demo) · [Capturas](#capturas) · [Quick Start](#quick-start) · [Arquitectura](#arquitectura) · [Pruebas](#resultados-de-pruebas) · [Entregables](#entregables)

<p><strong>183 pruebas automatizadas aprobadas</strong><br>
137 .NET · 46 Angular · 13 operaciones API · 9 diagramas interactivos</p>

</div>

<a name="demo"></a>

## 🎬 Demostración

[![Ver demostración del Helpdesk: dashboard y recorrido de una incidencia en 1 minuto y 19 segundos](assets/portada-video.png)](assets/tecnova-demo-optimizada.mp4)

**[Abrir video · 1:19](assets/tecnova-demo-optimizada.mp4)** · Si el visor no lo reproduce, descarga el MP4.

Una incidencia de conectividad en recepción, de principio a fin: el solicitante la registra, concede acceso a soporte, conversa y conserva el historial después de retirar ese acceso. La demo usa datos sintéticos.

## Capturas

<p align="center">
  <a href="docs/ui-screenshots/dashboard-1440.png"><img src="docs/ui-screenshots/dashboard-1440.png" width="405" alt="Dashboard de escritorio con total, críticos activos, distribuciones y tickets recientes"></a>
  <a href="docs/ui-screenshots/bandeja-1440.png"><img src="docs/ui-screenshots/bandeja-1440.png" width="405" alt="Bandeja de escritorio con búsqueda, filtros, estados, prioridades y paginación"></a>
</p>

<p align="center"><sub>Dashboard y bandeja de escritorio. Selecciona una captura para abrirla a tamaño completo.</sub></p>

<p align="center">
  <a href="docs/ui-screenshots/conversacion-390.png"><img src="docs/ui-screenshots/conversacion-390.png" width="228" alt="En móvil, el detalle muestra comentarios identificados como Soporte y Solicitante, y las acciones del propietario"></a>
  <br><sub>Conversación móvil · 390 px</sub>
</p>

<a name="recorrido"></a>

## Funcionalidades

| Desde la mesa de ayuda | Qué puedes hacer |
|---|---|
| **Dashboard** | Consultar el total, los críticos activos, la distribución por estado y prioridad y los cinco tickets recientes. Solo se cuentan tickets visibles para tu cuenta. |
| **Tickets y bandeja** | Crear y editar tus incidencias, avanzar su estado y encontrarlas por título o descripción, con filtros de estado y prioridad y paginación. |
| **Conversación y soporte** | Compartir un ticket con soporte para que lo consulte y comente. Retirar su acceso no elimina las respuestas. |
| **Acceso seguro y vista móvil** | El servidor verifica permisos por operación. La interfaz se adapta al móvil y distingue la autoría con texto, no solo con color. |

## Quick Start

**Requisitos:** Windows, **PowerShell 7.4+**, SDK compatible con `net8.0`, runtimes .NET 8 y ASP.NET Core 8, Node 24 (o 22.12+ de la rama 22) y npm. Git solo es necesario para clonar. La primera instalación requiere acceso a `nuget.org` y `registry.npmjs.org`. El Helpdesk usa SQLite; no necesita SQL Server.

El repositorio es privado: necesitas acceso autorizado en GitHub. Si recibiste el ZIP, extráelo y abre PowerShell en la carpeta que contiene este README.

```powershell
git clone https://github.com/lokomurdok89/Tecnova-Helpdesk.git
cd Tecnova-Helpdesk
```

### Con datos de muestra · recomendado

> [!TIP]
> Para ver el dashboard y la colaboración desde el primer inicio, usa **`-SampleData`**. Una base nueva de muestra contiene 300 tickets y 900 comentarios sintéticos en su propia SQLite.

```powershell
./scripts/Start-Helpdesk.ps1 -SampleData
./scripts/Test-Helpdesk.ps1 -SampleData
# Al terminar:
./scripts/Stop-Helpdesk.ps1 -SampleData
```

### Sin tickets de muestra

```powershell
./scripts/Start-Helpdesk.ps1
./scripts/Test-Helpdesk.ps1
# Al terminar:
./scripts/Stop-Helpdesk.ps1
```

Desde la raíz, el arranque compila Angular y .NET, aplica las migraciones e inicializa las cuentas de demo en loopback. Cada modalidad conserva su SQLite bajo `artifacts/helpdesk-local/`; la muestra no carga datos en la base normal ni en producción. Detén la modalidad activa antes de cambiarla. Para ejecutar ambas a la vez, usa dos clones y puertos distintos. Si hay conflicto con otro servicio, indica `-ApiPort 5581 -WebPort 5580`. No uses `-Offline` en la primera ejecución.

**Al abrir:** [Angular · login](http://127.0.0.1:4200/login) · [API · salud](http://127.0.0.1:5080/health/live) · [Swagger UI](http://127.0.0.1:5080/swagger/) · [OpenAPI JSON](http://127.0.0.1:5080/swagger/v1/swagger.json).

### Cuentas de demostración

| Cuenta | Identificador | Para qué usarla |
|---|---|---|
| Solicitante A | `primera@example.test` | Crear la incidencia y conceder o retirar soporte. |
| Soporte | `demo.support` | Consultar y comentar el ticket asignado en otra sesión. |
| Solicitante B | `segunda@example.test` | Verificar que una cuenta distinta no ve el ticket de A. |

Contraseña pública de las tres cuentas: `1234567890`, **solo para la demo local**. El [seed](backend/src/Helpdesk.Infrastructure/Persistence/Seeders/DataSeeder.cs) no restablece cuentas existentes. La [configuración Demo](backend/src/Helpdesk.Api/appsettings.Demo.json) no guarda la firma JWT en Git: se genera al iniciar y, tras reiniciar, debes iniciar sesión otra vez.

## 🤖 AI-Assisted Setup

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
Si eliges clonar desde GitHub, usa este remoto autorizado (requiere acceso):
https://github.com/lokomurdok89/Tecnova-Helpdesk.git
```

## Instalación manual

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

## Arquitectura

[![Mapa general: solicitante o soporte, Angular, API ASP.NET Core y persistencia EF Core con SQLite](docs/architecture/atlas/general.svg)](docs/architecture/atlas/general.html)

**[Explorar los nueve diagramas Archify](docs/architecture/atlas/index.html)** · [Decisiones backend](docs/backend-decisions.md) · [Notas Angular](docs/frontend-notes.md). Si GitHub muestra el HTML como texto, abre el visor desde el clon.

- **Clean Architecture.** La API adapta HTTP; Application coordina casos de uso; Domain protege las reglas; Infrastructure conecta EF Core con SQLite. Domain no depende de los adaptadores.
- **CQRS, MediatR y FluentValidation.** Consultas y comandos tienen responsabilidades distintas. MediatR despacha los casos de uso y FluentValidation comprueba las entradas antes de ejecutarlos.
- **Angular.** Los contenedores coordinan navegación, estado y HTTP. Los componentes de presentación reutilizan tabla, paginación, tarjetas de métricas y partes de la conversación.

[Contrato de las 13 operaciones](docs/architecture/README.md#contrato-http) · [Swagger local](http://127.0.0.1:5080/swagger/)

<details>
<summary>Ejemplo HTTP: crear y filtrar tickets</summary>

```http
POST /api/tickets
Authorization: Bearer <token-local>
Content-Type: application/json

{"title":"Sin conexión en recepción","description":"El puesto de recepción no puede acceder a la red.","priority":"High"}

GET /api/tickets?status=Open&priority=High&page=1&pageSize=10
Authorization: Bearer <token-local>
```

</details>

## Seguridad

Angular conserva el **JWT en memoria** y lo envía en la cabecera HTTP, nunca en la URL. La API verifica la identidad y el rol vigente (**RBAC**), y comprueba el acceso al ticket en cada operación. Cambiar un ID en la URL no otorga acceso (**IDOR/BOLA**): se devuelve `404` si el recurso es ajeno o no existe; `403` si el recurso es visible pero la acción no está permitida; `401` sin autenticación válida.

| Rol respecto al ticket | Leer y comentar | Editar, cambiar estado y gestionar soporte |
|---|:---:|:---:|
| Propietario | Sí | Sí |
| Soporte asignado | Sí | No |
| Otra cuenta o soporte sin asignación | No | No |

El propietario puede asignar y revocar el acceso sin cambiar la autoría. La asignación requiere una única cuenta **Support** habilitada; con cero o varias, la API devuelve `409` sin modificar el ticket. La misma restricción de visibilidad delimita bandeja, totales, críticos activos, distribuciones y recientes. Un crítico activo es un ticket crítico abierto o en progreso.

[Matriz completa de permisos](docs/architecture/README.md#seguridad)

<a name="resultados-de-pruebas"></a>

## 🧪 Pruebas

Resultados de la revisión funcional: no son porcentajes de cobertura ni resultados de un CI publicado.

| Suite | Resultados verificados |
|---|---|
| **.NET** | 137 aprobadas: 40 de dominio, 6 de infraestructura y 91 de API. |
| **Angular** | 46 aprobadas en 11 suites: navegación, formularios, errores y capacidades por rol. |
| **Flujo integrado** | Tres sesiones sobre Angular, Kestrel y SQLite verificaron persistencia del comentario, aislamiento y revocación. [Evidencia E2E](assets/evidencia-e2e.json). |

Para reproducir después de instalar dependencias:

```powershell
# En backend/
dotnet test Helpdesk.sln -c Release

# En frontend/
npm.cmd run check:structure
npm.cmd run build
npm.cmd test
```

`Test-Helpdesk.ps1` verifica disponibilidad, las 13 operaciones de Swagger y los tres inicios de sesión. No sustituye las suites ni altera tickets.

<a name="entregables"></a>

## Entregables de la prueba técnica

| Tarea del examen | Evidencia |
|---|---|
| **Backend · implementado** | [`backend/`](backend/) · [Controladores](backend/src/Helpdesk.Api/Controllers/) · [Decisiones y trade-offs](docs/backend-decisions.md) · [Pruebas](backend/tests/) |
| **Frontend · implementado** | [`frontend/`](frontend/) · [Funcionalidades](frontend/src/app/features/) · [Estructura y mejoras futuras](docs/frontend-notes.md) |
| **Base de datos · ejecutado** | [`db/`](db/) · [Modelo, consultas e índices](db/README.md) · [Planes e IO medidos](db/README.md#resultados-medidos) |
| **Análisis de negocio · propuesta** | [`docs/`](docs/) · [Caso logístico, ADR y sprint](docs/logistics/README.md) |

[Enunciado original](docs/Examen_Tecnico_Fullstack_NET_Frontend.md). El apartado práctico exige .NET 8. Dashboard y colaboración son ampliaciones del Helpdesk; logística es un caso documental, no una funcionalidad implementada.

## Ejercicio SQL Server

**De 1.429 a 83 lecturas lógicas** en el escenario medido en SQL Server. Es un resultado de laboratorio independiente: no es una medida de la API ni de SQLite, ni una garantía para otra distribución de datos.

El ejercicio entrega [DDL y restricciones](db/schema.sql), [cuatro consultas parametrizadas](db/queries.sql), [dos índices](db/indexes.sql) y un [benchmark reproducible](db/benchmark.sql). Las consultas cubren el listado filtrado y paginado, el top de creadores del último mes, la búsqueda por subcadena y los tickets atrasados no cerrados.

[Modelo entidad–relación (SVG)](docs/architecture/models/sql-er.svg) · [Resultados y planes](db/README.md#resultados-medidos)

## Caso logístico

Propuesta para registrar, priorizar y auditar incidencias de entregas fallidas. Los dos ADR justifican un monolito modular con transacción local y un adaptador de solo lectura para el portal Java. El plan Scrum cubre un sprint de dos semanas, con historias, criterios y riesgos. No se inspeccionó ni se modificó el portal legado.

[Caso, ADR y planificación del sprint](docs/logistics/README.md) · [Diagrama de la propuesta](docs/architecture/atlas/logistica.html)

## Autor

**Daniel Toledo** · Prueba Técnica Tecnova

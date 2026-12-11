<div align="center">

<img src="assets/tecnova-readme.svg" alt="" width="640">

# Tecnova Helpdesk

<p><strong>Prueba técnica Full Stack · Mesa de ayuda</strong><br>Registra incidencias, conversa con soporte y decide quién puede acceder a cada ticket.</p>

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

[Demo](#demo) · [Entregables](#entregables) · [Quick Start](#quick-start) · [Capturas](#capturas) · [Archify](#arquitectura) · [Graphify](#grafo) · [Pruebas](#resultados-de-pruebas)

<p><strong>183 pruebas automatizadas aprobadas</strong><br>
137 .NET · 46 Angular · 13 operaciones API · 9 diagramas interactivos</p>

</div>

<a name="demo"></a>

## 🎬 Demostración

https://github.com/user-attachments/assets/ba6f8cc6-de94-4163-a58d-054d0184dab6

**1:19 · Sin sonido.** Si el reproductor no está disponible, [abre o descarga el MP4 original](assets/tecnova-demo-optimizada.mp4).

Una incidencia de conectividad en recepción, de principio a fin: el solicitante la registra, concede acceso a soporte, conversa y conserva el historial después de retirar ese acceso. La demo usa datos sintéticos.

<a name="entregables"></a>

## Entregables de la prueba técnica

<table width="100%" role="presentation">
  <tr>
    <td width="50%" valign="top">
      <img src="assets/readme-portal/backend.svg" width="30" height="30" alt=""><br>
      <strong>01 · Backend .NET</strong><br>
      API REST con Clean Architecture, CQRS y MediatR. Validación, persistencia y seguridad por recurso.<br>
      <a href="docs/backend-decisions.md">Decisiones de backend →</a>
    </td>
    <td width="50%" valign="top">
      <img src="assets/readme-portal/frontend.svg" width="30" height="30" alt=""><br>
      <strong>02 · Frontend Angular</strong><br>
      Dashboard, formularios y componentes reutilizables con Angular 21 y Tailwind CSS.<br>
      <a href="docs/frontend-notes.md">Guía de frontend →</a>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <img src="assets/readme-portal/datos.svg" width="30" height="30" alt=""><br>
      <strong>03 · SQL Server</strong><br>
      Modelo, 4 consultas y 2 índices. <strong>94,2 % menos lecturas lógicas:</strong> de 1.429 a 83 en laboratorio.<br>
      <a href="db/README.md#resultados-medidos">Medición SQL →</a>
    </td>
    <td width="50%" valign="top">
      <img src="assets/readme-portal/logistica.svg" width="30" height="30" alt=""><br>
      <strong>04 · Caso logístico</strong><br>
      Requisitos y arquitectura para entregas fallidas, con dos ADR y un sprint Scrum. Propuesta, no implementación.<br>
      <a href="docs/logistics/README.md">Propuesta logística →</a>
    </td>
  </tr>
</table>

[**Leer el enunciado original**](docs/Examen_Tecnico_Fullstack_NET_Frontend.md). El apartado práctico pide .NET 8. La medición de SQL Server no corresponde a la API ni a la SQLite del Helpdesk.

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

El dashboard resume los tickets visibles. En la bandeja puedes buscar por título o descripción, filtrar por estado y prioridad y cambiar de página. El detalle móvil identifica por texto a quien escribe cada comentario.

## Arquitectura

**Clean Architecture + CQRS.** La API adapta HTTP; Application coordina consultas y comandos con MediatR y FluentValidation; Domain protege las reglas; Infrastructure persiste con EF Core y SQLite. En Angular, los contenedores coordinan navegación, estado y HTTP; los componentes de presentación reutilizan tabla, paginación, métricas e hilo.

**[Abrir el atlas de nueve diagramas](docs/architecture/atlas/index.html)** · [Contrato HTTP](docs/architecture/README.md#contrato-http). Para interactuar con el atlas o un visor, abre su archivo HTML en el navegador desde el clon. Los SVG se pueden consultar por separado.

<table width="100%" role="presentation">
  <tr>
    <td width="50%" valign="top">
      <strong>Mapa general</strong><br>
      <a href="docs/architecture/atlas/general.svg"><img src="docs/architecture/atlas/general.svg" width="100%" alt="Solicitante o soporte, Angular, API ASP.NET Core y persistencia EF Core con SQLite"></a><br>
      <a href="docs/architecture/atlas/general.svg">SVG</a> · <a href="docs/architecture/atlas/general.html">Visor HTML</a> · <a href="docs/architecture/atlas/general.json">Fuente JSON</a>
    </td>
    <td width="50%" valign="top">
      <strong>Capas y dependencias</strong><br>
      <a href="docs/architecture/atlas/capas.svg"><img src="docs/architecture/atlas/capas.svg" width="100%" alt="Referencias entre API, Application, Domain e Infrastructure"></a><br>
      <a href="docs/architecture/atlas/capas.svg">SVG</a> · <a href="docs/architecture/atlas/capas.html">Visor HTML</a> · <a href="docs/architecture/atlas/capas.json">Fuente JSON</a>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <strong>JWT y autorización</strong><br>
      <a href="docs/architecture/atlas/autorizacion.svg"><img src="docs/architecture/atlas/autorizacion.svg" width="100%" alt="JWT válido, cuenta habilitada, visibilidad del ticket y permiso por acción"></a><br>
      <a href="docs/architecture/atlas/autorizacion.svg">SVG</a> · <a href="docs/architecture/atlas/autorizacion.html">Visor HTML</a> · <a href="docs/architecture/atlas/autorizacion.json">Fuente JSON</a>
    </td>
    <td width="50%" valign="top">
      <strong>Composición Angular</strong><br>
      <a href="docs/architecture/atlas/angular.svg"><img src="docs/architecture/atlas/angular.svg" width="100%" alt="Dashboard y bandeja comparten tabla; detalle compone hilo y formulario"></a><br>
      <a href="docs/architecture/atlas/angular.svg">SVG</a> · <a href="docs/architecture/atlas/angular.html">Visor HTML</a> · <a href="docs/architecture/atlas/angular.json">Fuente JSON</a>
    </td>
  </tr>
</table>

### Cinco diagramas de detalle

<details>
<summary>Secuencia CQRS</summary>

![Un cambio de estado, desde la petición hasta la confirmación en SQLite.](docs/architecture/atlas/cqrs.svg)

[SVG](docs/architecture/atlas/cqrs.svg) · [Visor HTML](docs/architecture/atlas/cqrs.html) · [Fuente JSON](docs/architecture/atlas/cqrs.json)

</details>

<details>
<summary>Colaboración con soporte</summary>

![Concesión de acceso, comentario de soporte y revocación sin borrar el hilo.](docs/architecture/atlas/colaboracion.svg)

[SVG](docs/architecture/atlas/colaboracion.svg) · [Visor HTML](docs/architecture/atlas/colaboracion.html) · [Fuente JSON](docs/architecture/atlas/colaboracion.json)

</details>

<details>
<summary>Modelo de datos SQLite</summary>

![Usuarios, tickets, comentarios y transiciones del Helpdesk.](docs/architecture/atlas/modelo-er.svg)

[SVG](docs/architecture/atlas/modelo-er.svg) · [Visor HTML](docs/architecture/atlas/modelo-er.html) · [Fuente JSON](docs/architecture/atlas/modelo-er.json)

</details>

<details>
<summary>Ciclo del ticket</summary>

![Transiciones de Open a InProgress, Resolved y Closed; Closed no se reabre.](docs/architecture/atlas/ciclo.svg)

[SVG](docs/architecture/atlas/ciclo.svg) · [Visor HTML](docs/architecture/atlas/ciclo.html) · [Fuente JSON](docs/architecture/atlas/ciclo.json)

</details>

<details>
<summary>Logística · propuesta, no implementación</summary>

![Consulta de solo lectura al portal Java, con contrato de integración pendiente.](docs/architecture/atlas/logistica.svg)

[SVG](docs/architecture/atlas/logistica.svg) · [Visor HTML](docs/architecture/atlas/logistica.html) · [Fuente JSON](docs/architecture/atlas/logistica.json)

</details>

<a name="grafo"></a>

## Exploración del código · Graphify

<p align="center">
  <a href="docs/architecture/graphify/grafo.png"><img src="docs/architecture/graphify/grafo.png" width="100%" alt="Grafo de código de Tecnova: 810 nodos conectados y agrupados por comunidad sobre fondo oscuro"></a>
</p>

<p align="center"><strong>159</strong>&nbsp;archivos · <strong>810</strong>&nbsp;nodos · <strong>2.069</strong>&nbsp;relaciones · <strong>44</strong>&nbsp;comunidades</p>

El grafo analiza C# de producción y TypeScript de la aplicación. Cada punto representa un símbolo y el color indica su comunidad. Se excluyeron pruebas, migraciones, seeding, ejemplos OpenAPI, documentación y dependencias. Una relación inferida no demuestra una llamada en ejecución.

**[Abrir el explorador sin conexión](docs/architecture/graphify/explorar.html)** desde el clon para filtrar comunidades, buscar símbolos y seguir sus relaciones. El HTML no se ejecuta en el visor de archivos de GitHub.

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

## Seguridad

Angular conserva el **JWT en memoria** y lo envía en la cabecera HTTP, nunca en la URL. La API verifica la identidad y el rol vigente (**RBAC**), y comprueba el acceso al ticket en cada operación. Cambiar un ID en la URL no otorga acceso (**IDOR/BOLA**): se devuelve `404` si el recurso es ajeno o no existe; `403` si el recurso es visible pero la acción no está permitida; `401` sin autenticación válida.

| Rol respecto al ticket | Leer y comentar | Editar, cambiar estado y gestionar soporte |
|---|:---:|:---:|
| Propietario | Sí | Sí |
| Soporte asignado | Sí | No |
| Otra cuenta o soporte sin asignación | No | No |

El propietario puede asignar y revocar el acceso sin cambiar la autoría. La asignación requiere una única cuenta **Support** habilitada; con cero o varias, la API devuelve `409` sin modificar el ticket. La misma restricción de visibilidad delimita bandeja, totales, críticos activos, distribuciones y recientes. Un crítico activo es un ticket crítico abierto o en progreso.

[Matriz completa de permisos](docs/architecture/README.md#seguridad)

## Referencias complementarias

- Código y notas: [backend](backend/) · [controladores](backend/src/Helpdesk.Api/Controllers/) · [pruebas .NET](backend/tests/) · [frontend](frontend/) · [features Angular](frontend/src/app/features/) · [documentación](docs/).
- Ejercicio SQL Server: [DDL y restricciones](db/schema.sql) · [cuatro consultas](db/queries.sql) · [dos índices](db/indexes.sql) · [benchmark reproducible](db/benchmark.sql) · [modelo ER](docs/architecture/models/sql-er.svg).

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

## Autor

**Daniel Toledo** · Prueba Técnica Tecnova

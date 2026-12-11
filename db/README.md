<div align="center">

<img src="../assets/tecnova-readme.svg" width="520" alt="">

# Parte 03 — SQL Server

<p><strong>Tecnova Helpdesk</strong><br>Modelamiento, consultas y optimización</p>

<p>
  <img src="assets/sql-server-localdb.svg" alt="SQL Server 2025 LocalDB">
  <img src="assets/t-sql.svg" alt="T-SQL">
</p>

[Volver al README principal](../README.md) · [Ver el enunciado original](../docs/Examen_Tecnico_Fullstack_NET_Frontend.md#3-base-de-datos--sql-server--o-sql-lite)

[Modelo](#modelo) · [Consultas](#consultas) · [Índices](#indices) · [Resultados](#resultados-medidos) · [Planes](#planes) · [Reproducir](#ejecutar-y-verificar)

<p><strong>4</strong>&nbsp;consultas · <strong>2</strong>&nbsp;índices · <strong>5</strong>&nbsp;bloques aprobados · <strong>30.015</strong>&nbsp;tickets · <strong>60.003</strong>&nbsp;comentarios · <strong>94,2&nbsp;%</strong>&nbsp;menos lecturas</p>

</div>

> [!NOTE]
> El ejercicio usa SQL Server para cumplir el §0 del examen; la aplicación Helpdesk usa SQLite. Los volúmenes y la reducción anunciados corresponden al [benchmark de laboratorio](#resultados-medidos), no a la aplicación.

<a name="modelo"></a>

## A. Modelo y DDL

[![Modelo relacional de SQL Server: Users es autor de Tickets y Comments; Tickets contiene de cero a muchos Comments.](assets/modelo-er-sql.svg)](assets/modelo-er-sql.svg)

[Ampliar SVG](assets/modelo-er-sql.svg) · [Visor interactivo Archify](assets/modelo-er-sql.html) · [Fuente JSON](assets/modelo-er-sql.json) · [DDL real](schema.sql)

Para interactuar con el modelo, abre `db/assets/modelo-er-sql.html` en el navegador desde el clon. El visor no necesita servidor ni SQL Server. Este diagrama representa las tres tablas T-SQL, no el modelo SQLite del atlas de la aplicación.

| Tabla | Claves y reglas |
|---|---|
| `dbo.Users` | `Id` es PK; `Email` es único. `Email` y `DisplayName` son obligatorios. |
| `dbo.Tickets` | `Id` es PK; `CreatedBy → Users.Id`. Título de al menos 5 caracteres y descripción de al menos 10, tras recortar espacios. `UpdatedAt ≥ CreatedAt`. |
| `dbo.Comments` | `Id` es PK; `TicketId → Tickets.Id` y `CreatedBy → Users.Id`. El texto tiene al menos 2 caracteres tras recortar espacios. |

Las PK son `int IDENTITY(1,1)`; todas las columnas son `NOT NULL`. Los textos son `nvarchar` y las fechas se guardan como `datetime2(3)` en UTC por convención. `Priority` admite `Low`, `Medium`, `High` y `Critical`; `Status`, `Open`, `InProgress`, `Resolved` y `Closed`. Ambos `CHECK` distinguen mayúsculas. Cada ticket o comentario tiene un autor, y cada comentario pertenece a un ticket; un usuario o ticket puede no tener hijos. Las FK no borran en cascada y el autor del comentario puede ser distinto del autor del ticket. No hay roles ni credenciales en este esquema.

<a name="consultas"></a>

## B. Consultas

Los cuatro procedimientos usan parámetros tipados. Cada ejemplo usa los [fixtures sintéticos](fixtures.sql) y enlaza al fragmento correspondiente del archivo aprobado.

### B1. Listado paginado por estado y prioridad

**Requisito y objetivo:** obtener una página de tickets con nombre del creador y total de comentarios, incluidos los que tienen cero. **Tablas:** `Tickets`, `Users` y `Comments`. **Parámetros:** `@Status`, `@Priority`, `@Page` (desde 1) y `@PageSize` (1–100).

**Estrategia:** filtra y pagina tickets con `OFFSET/FETCH` por `CreatedAt DESC, Id DESC` antes de unir y agrupar. `LEFT JOIN` conserva tickets sin comentarios. **Resultado verificado:** para `Open`/`High`, la primera página de tamaño 2 devuelve IDs 2 y 1, con 0 y 2 comentarios; la segunda devuelve ID 3 con 1. **Rendimiento:** los dos índices se midieron para la primera página selectiva, no para offsets profundos.

<details>
<summary>Ejecutar B1 con los fixtures</summary>

```sql
EXEC dbo.ListTickets @Status=N'Open', @Priority=N'High', @Page=1, @PageSize=2;
```

</details>

[Código de `ListTickets`](queries.sql#L6-L36)

### B2. Top 5 de creadores del último mes

**Requisito y objetivo:** identificar hasta cinco usuarios con más tickets en el último mes. **Tablas:** `Tickets` y `Users`. **Parámetro:** `@AsOf` (`datetime2(3)`), que por defecto usa la hora UTC del servidor.

**Estrategia:** agrupa por usuario en `[DATEADD(month, -1, @AsOf), @AsOf)`. Es un mes móvil, no el mes calendario anterior. Ordena por conteo descendente y desempata por ID ascendente. **Resultado verificado:** los fixtures producen conteos 3, 3, 2, 2 y 1, incluyendo el límite inferior y excluyendo el superior. **Rendimiento:** el filtro compara la columna de fecha sin envolverla en una función; no se midió B2 ni se asegura cobertura con los índices de B1.

<details>
<summary>Ejecutar B2 con los fixtures</summary>

```sql
EXEC dbo.TopTicketCreators @AsOf='2026-05-15T12:00:00.000';
```

</details>

[Código de `TopTicketCreators`](queries.sql#L38-L53)

### B3. Buscar por título o descripción

**Requisito y objetivo:** recuperar tickets que contengan una subcadena en título o descripción, sin distinguir mayúsculas. **Tabla:** `Tickets`. **Parámetro:** `@Query` (`nvarchar(2000)`).

**Estrategia:** `CHARINDEX` compara texto literal. La intercalación `Latin1_General_100_CI_AS_SC` no distingue mayúsculas, pero sí acentos; `%` no es un comodín. **Resultado verificado:** `conexIÓN` recupera dos coincidencias, una por título y otra por descripción; una búsqueda vacía o nula no devuelve filas. **Rendimiento:** una subcadena arbitraria no puede buscarse por el prefijo de los índices propuestos; no se midió una mejora en B3.

<details>
<summary>Ejecutar B3 con los fixtures</summary>

```sql
EXEC dbo.SearchTickets @Query=N'conexIÓN';
```

</details>

[Código de `SearchTickets`](queries.sql#L55-L68)

### B4. Tickets atrasados no cerrados

**Requisito y objetivo:** encontrar tickets de más de X días que no estén cerrados. **Tabla:** `Tickets`. **Parámetros:** `@Days` (entero no negativo) y `@AsOf` (opcional; hora UTC del servidor si se omite).

**Estrategia:** calcula un único umbral con `DATEADD`, compara `CreatedAt < @Cutoff`, excluye `Closed` y ordena del más antiguo al más reciente, con ID para desempatar. **Resultado verificado:** el ejemplo devuelve cuatro tickets; excluye la fecha exacta del umbral y los cerrados. **Rendimiento:** evita aplicar `DATEDIFF` por fila. Ese antipatrón también cuenta cruces de medianoche, no tiempo transcurrido. No se midió B4.

<details>
<summary>Ejecutar B4 con los fixtures</summary>

```sql
EXEC dbo.ListOverdueTickets @Days=7, @AsOf='2026-05-15T12:00:00.000';
```

</details>

[Código de `ListOverdueTickets`](queries.sql#L70-L87)

<a name="indices"></a>

## C. Dos índices propuestos

Ambos están implementados en [indexes.sql](indexes.sql). Se aplican juntos en el escenario B1; la diferencia total no permite atribuir un ahorro global independiente a cada uno.

### Índice de filtros y orden en Tickets

`IX_Tickets_Status_Priority_CreatedAt_Id` en `dbo.Tickets`. **Clave:** `Status ASC → Priority ASC → CreatedAt DESC → Id DESC`. **Incluidas:** `Title`, `CreatedBy`.

Las dos igualdades delimitan el rango y la fecha y el ID proporcionan el orden de la página. Las incluidas cubren las columnas restantes de `TicketPage`. En B1 se observó un `Index Seek` sobre este índice; eso no elimina necesariamente los `Sort` posteriores ni garantiza ahorro con un filtro frecuente o una página con gran desplazamiento. El índice ocupa páginas adicionales y se mantiene con las escrituras que afectan sus claves e incluidas.

### Índice por ticket en Comments

`IX_Comments_TicketId` en `dbo.Comments`. **Clave:** `TicketId ASC`. **Incluidas:** ninguna declarada.

Coincide con la FK usada para contar comentarios de cada ticket paginado. En B1 se observaron 20 ejecuciones de `Index Seek` y menos lecturas lógicas que con el recorrido de la PK. Es un índice estrecho, no gratuito: ocupa espacio y añade mantenimiento en inserciones o cambios de la clave. El coste y la estrategia pueden variar según el número de tickets y comentarios recuperados.

## Resultados medidos

[![Comparación en escala común: 1.429 lecturas lógicas antes y 83 con ambos índices, una reducción del 94,2 %.](assets/lecturas-logicas.svg)](assets/lecturas-logicas.svg)

### Benchmark A/B ejecutado

| Tabla | Antes | Con ambos índices |
|---|---:|---:|
| Tickets | 746 | 3 |
| Comments | 643 | 40 |
| Users | 40 | 40 |
| **Total de estas tres tablas** | **1.429** | **83** |

**Motor:** Microsoft SQL Server 2025 LocalDB `17.0.4025.3` (Express Edition, 64 bits). **Datos:** 30.015 tickets y 60.003 comentarios sintéticos. **Escenario:** `ListTickets`, estado `Open`, prioridad `High`, página 1 de 20. Los mismos datos y parámetros se mantuvieron en A/B; dos ejecuciones devolvieron las mismas lecturas lógicas.

[benchmark.sql](benchmark.sql) carga 30.000 tickets y 60.000 comentarios adicionales dentro de una transacción, ejecuta la línea base sin los índices candidatos, aplica ambos índices y vuelve a ejecutar la consulta. `SET STATISTICS IO` informa lecturas por tabla; `SET STATISTICS TIME` recoge CPU y tiempo; `SET STATISTICS XML` devuelve el plan real de cada ejecución. El muestreo de las estadísticas nuevas fue completo, comprobado con `sys.dm_db_stats_properties`: 30.015/30.015 en Tickets y 60.003/60.003 en Comments.

El **94,2 %** se calcula sobre la suma de las lecturas lógicas de las tres tablas (`(1.429 − 83) / 1.429`). No demuestra una reducción equivalente en CPU, latencia o almacenamiento ni predice el comportamiento con otros filtros, páginas, datos o cargas. Tampoco mide Angular, la API o SQLite. Antes de trasladar la propuesta a otro entorno, compara también la cardinalidad, los ordenamientos, los posibles derrames y el coste de escritura con datos representativos.

<a name="planes"></a>

## Planes de ejecución

La validación original leyó **dos planes reales XML**, no estimados. Quedó el extracto de operadores siguiente; no se dispone de los XML originales ni de capturas conservadas para enlazar. No se reconstruye un árbol de ejecución a partir de ese extracto. Para obtener nuevos planes reales, ejecuta el benchmark con la [guía de reproducción](#ejecutar-y-verificar) y conserva los dos XML que emite.

- **Tickets:** `Clustered Index Scan (PK_Tickets)` → `Index Seek (IX_Tickets_Status_Priority_CreatedAt_Id)`. Antes leyó 30.015 filas, estimó 140,943 para el filtro y produjo 65 antes del límite de la página. Con el índice leyó y produjo 20.
- **Comments:** `Clustered Index Scan (PK_Comments)` → 20 ejecuciones de `Index Seek (IX_Comments_TicketId)`. Pasó de 60.003 a 37 filas leídas en total para esa página.
- **Users:** `Clustered Index Seek (PK_Users)` en ambos planes; 40 lecturas lógicas en ambos escenarios.
- **Ordenamiento:** se observaron tres operadores `Sort` antes y uno después. La mejora no implica que haya desaparecido toda ordenación.

Las **filas leídas** por un operador y las **lecturas lógicas** de páginas son mediciones distintas.

## Ejecutar y verificar

**Requisitos:** instancia **privada y desechable** de SQL Server ya disponible (se usó LocalDB 2025), `sqlcmd` con autenticación integrada y permisos de creación y `SHOWPLAN`. No necesitas instalar SQL Server para [ejecutar el Helpdesk](../README.md#quick-start).

### 1. Crear el esquema, los procedimientos y los fixtures

Desde `db/` en PowerShell, indica la instancia local dedicada. El primer script aborta si la base ya existe y los fixtures rechazan tablas con datos; no sobrescriben una base ni borran filas.

```powershell
$server = Read-Host 'Instancia SQL Server privada y desechable del ejercicio'
sqlcmd -S $server -E -d master -b -f 65001 -i create-database.sql
if ($LASTEXITCODE -ne 0) { throw 'No se creó la base de ejercicio.' }
sqlcmd -S $server -E -d TecnovaSqlExercise -b -f 65001 -i 'schema.sql,queries.sql,fixtures.sql,checks.sql'
if ($LASTEXITCODE -ne 0) { throw 'Falló la preparación o una comprobación.' }
```

### 2. Ejecutar consultas y repetir la verificación

Ejecuta los ejemplos de [B1–B4](#consultas) sobre `TecnovaSqlExercise`. Sobre la base ya preparada puedes correr solo los checks:

```powershell
sqlcmd -S $server -E -d TecnovaSqlExercise -b -f 65001 -i checks.sql
if ($LASTEXITCODE -ne 0) { throw 'Falló una comprobación.' }
```

### 3. Medir antes y después de los índices

El benchmark exige una base con los fixtures y **sin los índices candidatos**. No ejecutes `indexes.sql` por separado antes: el benchmark lo aplica entre A y B. El rollback retira las filas e índices temporales y conserva los fixtures; las secuencias `IDENTITY` pueden avanzar.

```powershell
sqlcmd -S $server -E -d TecnovaSqlExercise -b -f 65001 -y 0 -w 65535 -i benchmark.sql
if ($LASTEXITCODE -ne 0) { throw 'Falló el benchmark.' }
```

Comprueba que la salida contenga `BASELINE` e `INDEXED`, un plan XML e IO por tabla para cada escenario y `ROLLBACK`. Si necesitas aplicar los índices de forma persistente, usa [indexes.sql](indexes.sql) en otra base de laboratorio preparada, no en la línea base que vas a medir.

## Comprobaciones

El resultado de `checks.sql` en SQL Server fue **código 0 y cinco bloques aprobados**. El benchmark también devolvió código 0; después del rollback quedaron **15 tickets, 3 comentarios y ningún índice candidato**. Se repitieron los checks y volvieron a pasar los cinco.

| Bloque | Resultado verificado |
|---|---|
| A | Tres PK en catálogo, rechazo de correo duplicado y de escrituras huérfanas para las tres FK. |
| B1 | Filtros, páginas `[2, 1]` y `[3]`, límites, autores y recuentos de 0, 1 y 2 comentarios. |
| B2 | Top 5, desempates y ambas fronteras UTC. |
| B3 | Título y descripción, mayúsculas, acentos y `%` literal. |
| B4 | Corte estricto de siete días, orden y exclusión de `Closed`. |

También pasaron los rechazos esperados: recrear una base existente (`51001`), aplicar el esquema en `master` (`51000`) y recargar fixtures (`51004`). La reproducción usa `sqlcmd -b` para propagar un fallo al código de salida.

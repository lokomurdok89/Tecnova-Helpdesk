# Ejercicio de base de datos — SQL Server

Entrega independiente de los apartados [§0 y §3 del examen](../docs/Examen_Tecnico_Fullstack_NET_Frontend.md). Se usa T-SQL para cumplir la exigencia de SQL Server u Oracle del §0, aunque el título del §3 también mencione SQLite. No se usa ni se modifica la base SQLite del Helpdesk.

## A. Modelo y DDL

[schema.sql](schema.sql) crea tres tablas. Las claves son enteros `IDENTITY`; los textos son Unicode y las fechas `datetime2(3)` se almacenan en UTC por convención.

| Tabla | Clave primaria | Otras restricciones |
|---|---|---|
| `Users` | `Id` | `Email` obligatorio y único, `DisplayName` obligatorio. |
| `Tickets` | `Id` | `CreatedBy → Users.Id`. Estado y prioridad enumerados; mínimos de texto y `UpdatedAt >= CreatedAt`. |
| `Comments` | `Id` | `TicketId → Tickets.Id`; `CreatedBy → Users.Id`. Texto obligatorio. |

Un ticket admite de cero a muchos comentarios. Un usuario puede ser autor de muchos tickets o comentarios; el autor de un comentario no tiene por qué coincidir con el autor del ticket en este modelo del examen. Las FKs no eliminan hijos en cascada. No se incluyen credenciales, autenticación ni reglas de acceso de la API.

## B. Consultas

[queries.sql](queries.sql) expone las cuatro consultas como procedimientos con parámetros tipados. Ejemplos reproducibles con los [fixtures sintéticos](fixtures.sql):

```sql
EXEC dbo.ListTickets @Status=N'Open', @Priority=N'High', @Page=1, @PageSize=2;
EXEC dbo.TopTicketCreators @AsOf='2026-05-15T12:00:00.000';
EXEC dbo.SearchTickets @Query=N'conexIÓN';
EXEC dbo.ListOverdueTickets @Days=7, @AsOf='2026-05-15T12:00:00.000';
```

1. **Listado paginado.** Filtra por estado y prioridad y aplica `OFFSET/FETCH` a los tickets antes de contar comentarios. Ordena por fecha e ID descendentes para desempatar. Une al creador y usa `LEFT JOIN` y `GROUP BY` para que un ticket sin comentarios devuelva 0 y conserve su lugar en la página. Las páginas empiezan en 1; el tamaño va de 1 a 100.
2. **Top 5.** Cuenta tickets por usuario en el mes móvil UTC `[DATEADD(month, -1, @AsOf), @AsOf)`, no en el mes calendario anterior. Devuelve solo usuarios con tickets en el intervalo, con desempate por ID ascendente.
3. **Búsqueda.** `CHARINDEX` busca subcadenas literales en título o descripción. La [intercalación](https://learn.microsoft.com/en-us/sql/relational-databases/collations/collation-and-unicode-support?view=sql-server-ver17) de la base, `Latin1_General_100_CI_AS_SC`, no distingue mayúsculas, pero sí acentos. `%` es texto, no un comodín; una búsqueda vacía o nula no devuelve filas.
4. **Atrasados.** Excluye `Closed` y usa `CreatedAt < DATEADD(day, -@Days, @AsOf)`; la fecha exactamente en el umbral no cuenta. Ordena primero los más antiguos. En B2 y B4, si no se indica `@AsOf`, se utiliza la hora UTC del servidor.

## C. Dos índices propuestos

| Índice | Justificación y coste |
|---|---|
| `IX_Tickets_Status_Priority_CreatedAt_Id` | Los dos filtros de igualdad son el prefijo; `CreatedAt DESC, Id DESC` sigue el orden de B1 y permite buscar la página sin ordenar todos los candidatos. Incluye solo `Title` y `CreatedBy` para cubrir el tramo de tickets. Aumenta almacenamiento y mantenimiento cuando cambia el ticket. |
| `IX_Comments_TicketId` | Permite localizar comentarios de cada ticket paginado por la FK, evitando recorrer todos los comentarios. Es estrecho; su mantenimiento añade coste a cada alta de comentario. |

**Antipatrón:** `WHERE DATEDIFF(day, CreatedAt, @AsOf) > @Days` aplica una función a cada fila y cuenta cruces de medianoche, no el tiempo transcurrido. B4 calcula un límite único y compara la columna directamente. Los índices propuestos se enfocan en B1: no se afirma que aceleren la subcadena libre de B3 ni que cubran por sí solos B2/B4.

**Cómo medir.** Comparar la misma consulta bajo el mismo conjunto de datos y los mismos parámetros antes y después de los índices. Observar [plan real](https://learn.microsoft.com/en-us/sql/t-sql/statements/set-statistics-xml-transact-sql?view=sql-server-ver17) (operadores, filas estimadas/reales, sorts y derrames), [IO por tabla](https://learn.microsoft.com/en-us/sql/t-sql/statements/set-statistics-io-transact-sql?view=sql-server-ver17) y CPU/tiempo con varias repeticiones. Si hay una diferencia de cardinalidad relevante, inspeccionar muestra, antigüedad, histograma y densidades con [`DBCC SHOW_STATISTICS`](https://learn.microsoft.com/en-us/sql/t-sql/database-console-commands/dbcc-show-statistics-transact-sql?view=sql-server-ver17); un histograma del índice compuesto describe su primera clave, no toda la distribución conjunta. Probar además filtros muy frecuentes, páginas profundas y el coste de escritura antes de aplicar los índices fuera del ejercicio.

## Ejecutar y verificar

Requiere una instancia **privada y desechable** de SQL Server ya disponible y `sqlcmd` con autenticación integrada. La cuenta necesita permisos en esa instancia para crear la base y usar `SHOWPLAN` en ella. Probado con SQL Server 2025 LocalDB; no se requiere iniciar el Helpdesk.

Desde `db/` en PowerShell, define en `$server` tu instancia local dedicada. El siguiente nombre corresponde a la instancia usada para la evidencia:

```powershell
$server = Read-Host 'Instancia SQL Server privada y desechable del ejercicio'
sqlcmd -S $server -E -d master -b -f 65001 -i create-database.sql
if ($LASTEXITCODE -ne 0) { throw 'No se creó la base de ejercicio.' }
sqlcmd -S $server -E -d TecnovaSqlExercise -b -f 65001 -i 'schema.sql,queries.sql,fixtures.sql,checks.sql'
if ($LASTEXITCODE -ne 0) { throw 'Falló la preparación o una comprobación.' }
```

El script de creación aborta si la base ya existe y los fixtures rechazan tablas con datos; no se sobrescribe ni borra nada. Sobre la base ya preparada vuelve a ejecutar solo los checks:

```powershell
sqlcmd -S $server -E -d TecnovaSqlExercise -b -f 65001 -i checks.sql
if ($LASTEXITCODE -ne 0) { throw 'Falló una comprobación.' }
```

[benchmark.sql](benchmark.sql) agrega 30.000 tickets y 60.000 comentarios sintéticos dentro de una transacción; ejecuta B1 antes y después de los índices y devuelve el XML de ambos planes, IO, tiempos y datos del muestreo. Requiere la base de ejercicio con los fixtures iniciales y sin los índices propuestos. El rollback retira las filas e índices temporales y deja los fixtures; las secuencias `IDENTITY` pueden avanzar.

```powershell
sqlcmd -S $server -E -d TecnovaSqlExercise -b -f 65001 -y 0 -w 65535 -i benchmark.sql
if ($LASTEXITCODE -ne 0) { throw 'Falló el benchmark.' }
```

No ejecutes `indexes.sql` por separado antes del benchmark si quieres medir la línea base. Consulta [la evidencia ejecutada](#resultados-medidos) para los resultados, no solo la expectativa.

<a id="resultados-medidos"></a>

## Resultados medidos

**Motor confirmado:** Microsoft SQL Server 2025 LocalDB, `17.0.4025.3`, `Express Edition (64-bit)`, instancia privada y base `TecnovaSqlExercise`. Se usaron únicamente datos sintéticos. Los [comandos de reproducción](README.md#ejecutar-y-verificar) usan `sqlcmd -b` para propagar un fallo de SQL Server al código de salida.

## Comprobaciones

`create-database.sql` y la secuencia `schema.sql,queries.sql,fixtures.sql,checks.sql` se ejecutaron en el motor. El resultado final de `checks.sql` fue código **0** y **5 bloques aprobados**:

| Bloque | Resultado verificado |
|---|---|
| A | Tres PK en catálogo; correo duplicado rechazado; las tres FK rechazan escrituras huérfanas. |
| B1 | Filtros, primera página [2, 1], segunda [3], páginas sin filas, tamaño inválido; autores y 0/1/2 comentarios. |
| B2 | Top 5 y desempates; límite inferior incluido y superior excluido. |
| B3 | Coincidencias de título y descripción sin distinguir mayúsculas; conserva distinción de acento y encuentra `%` como literal. |
| B4 | Corte estricto de siete días; no incluye tickets cerrados ni el instante del umbral. |

También se observaron tres rechazos esperados (salida `1`): recrear la base existente (`51001`), intentar aplicar el esquema en `master` de la instancia privada (`51000`) y recargar fixtures sobre tablas ya pobladas (`51004`). Tras los rechazos, los cinco bloques siguieron pasando.

## Benchmark A/B ejecutado

Se ejecutó la página 1 de 20 filas, filtros `Open` y `High`, sobre los mismos **30.015 tickets y 60.003 comentarios** antes y después de crear los índices. Dos ejecuciones devolvieron las mismas lecturas lógicas. Se extrajeron los operadores de los dos planes reales devueltos por `SET STATISTICS XML`; no son planes estimados.

| Tabla | Lecturas lógicas sin índices propuestos | Con ambos índices | Acceso observado |
|---|---:|---:|---|
| Tickets | 746 | 3 | `Clustered Index Scan (PK_Tickets)` → `Index Seek (IX_Tickets_Status_Priority_CreatedAt_Id)`. |
| Comments | 643 | 40 | `Clustered Index Scan (PK_Comments)` → 20 ejecuciones de `Index Seek (IX_Comments_TicketId)`. |
| Users | 40 | 40 | `Clustered Index Seek (PK_Users)` en ambos planes. |
| **Total de estas tablas** | **1429** | **83** | **94,2 % menos lecturas** en este escenario. |

En el plan original, el acceso a Tickets leyó 30.015 filas, estimó 140,943 filas del filtro y produjo 65 antes del límite de la página; con el índice leyó y produjo 20. El acceso a Comments pasó de leer 60.003 filas a leer 37 en total para esa página. Los operadores `Sort` pasaron de tres a uno. Después de crear los índices, sus estadísticas tenían muestreo completo: 30.015/30.015 en Tickets y 60.003/60.003 en Comments.

El benchmark terminó con código **0**. Una consulta posterior confirmó que quedaron **15 tickets, 3 comentarios y ningún índice candidato**. Los cinco bloques de `checks.sql` volvieron a pasar después del rollback. Esto muestra una mejora de lecturas en un filtro selectivo sobre datos de laboratorio; no demuestra latencia de producción ni mejora para todos los filtros.

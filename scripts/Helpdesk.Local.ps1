function Get-LocalWorkspace([switch]$Create, [switch]$SampleData) {
    $root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
    if (!(Test-Path -LiteralPath (Join-Path $root 'backend/Helpdesk.sln') -PathType Leaf) -or
        !(Test-Path -LiteralPath (Join-Path $root 'frontend/package-lock.json') -PathType Leaf)) {
        throw 'El script debe estar dentro de una copia completa de Tecnova.'
    }

    $mode = if ($SampleData) { 'helpdesk-sample' } else { 'helpdesk-local' }
    $directory = $root
    foreach ($segment in @('artifacts', $mode)) {
        $directory = Join-Path $directory $segment
        if (!(Test-Path -LiteralPath $directory) -and $Create) {
            [IO.Directory]::CreateDirectory($directory) | Out-Null
        }
        $item = Get-Item -LiteralPath $directory
        if (!$item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'El directorio local administrado no puede ser un archivo ni un punto de reanálisis.'
        }
    }

    @{
        Root = $root; Runtime = $directory; Database = Join-Path $directory 'helpdesk.sqlite'; SampleData = [bool]$SampleData
        Marker = Join-Path $directory 'managed-v1'; Receipt = Join-Path $directory 'runtime.json'
    }
}

function Open-LocalLock($Paths) {
    # Both modes compile into the same checkout, so they share the setup/stop lock.
    $path = Join-Path $Paths.Root 'artifacts/helpdesk-runtime.lock'
    if ((Test-Path -LiteralPath $path) -and ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'El bloqueo local no puede ser un enlace.'
    }
    try { [IO.File]::Open($path, 'OpenOrCreate', 'ReadWrite', 'None') }
    catch [IO.IOException] { throw 'Otra operación puede estar en curso. No se ha iniciado ni detenido nada.' }
}

function Assert-ManagedDatabase($Paths, [switch]$Initialize) {
    if (Test-Path -LiteralPath $Paths.Database) {
        $item = Get-Item -LiteralPath $Paths.Database
        if ($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'La base administrada debe ser un archivo SQLite, no un enlace.'
        }
    }
    if (!(Test-Path -LiteralPath $Paths.Marker)) {
        if (!$Initialize -or (Test-Path -LiteralPath $Paths.Database) -or (Test-Path -LiteralPath $Paths.Receipt)) {
            throw 'No se encontró un escenario administrado. No se reutilizará una base o un registro desconocido.'
        }
        if ($Paths.SampleData) {
            foreach ($suffix in @('-wal', '-shm', '-journal')) {
                if (Test-Path -LiteralPath ($Paths.Database + $suffix)) {
                    throw 'La muestra no se generará sobre archivos SQLite existentes.'
                }
            }
            return # The generator publishes the marker only after successfully checking the whole database.
        }
        [IO.File]::WriteAllText($Paths.Marker, 'Tecnova Helpdesk local v1')
    }
    $expected = if ($Paths.SampleData) { 'Tecnova Helpdesk sample v1' } else { 'Tecnova Helpdesk local v1' }
    $marker = Get-Item -LiteralPath $Paths.Marker
    if ($marker.PSIsContainer -or ($marker.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        (Get-Content -LiteralPath $Paths.Marker -Raw) -cne $expected -or
        ($Paths.SampleData -and !(Test-Path -LiteralPath $Paths.Database -PathType Leaf))) {
        throw 'Marcador de la instalación administrada inválido.'
    }
}

function Assert-InactiveOtherMode($Paths) {
    $other = if ($Paths.SampleData) { 'helpdesk-local' } else { 'helpdesk-sample' }
    if (!(Test-Path -LiteralPath (Join-Path $Paths.Root "artifacts/$other"))) { return }
    $otherPaths = Get-LocalWorkspace -SampleData:(!$Paths.SampleData)
    $otherReceipt = Read-LocalReceipt $otherPaths
    if ($otherReceipt -and ((Get-LocalProcess $otherReceipt.api 'dotnet') -or
        (Get-LocalProcess $otherReceipt.web 'node'))) {
        throw 'El otro modo de esta copia está activo. Detén ese modo explícitamente o usa otra copia.'
    }
}

function Read-LocalReceipt($Paths) {
    if (!(Test-Path -LiteralPath $Paths.Receipt)) { return }
    $item = Get-Item -LiteralPath $Paths.Receipt
    if ($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'El registro de procesos debe ser un archivo propio, no un enlace.'
    }
    Get-Content -LiteralPath $Paths.Receipt -Raw | ConvertFrom-Json
}

function Get-LocalProcess($Record, [string]$ExpectedName) {
    if (!$Record) { return }
    $child = Get-Process -Id $Record.pid -ErrorAction SilentlyContinue
    if (!$child) { return }
    if ($child.ProcessName -cne $ExpectedName -or $Record.name -cne $ExpectedName -or
        ([datetimeoffset]$child.StartTime).UtcDateTime.Ticks -ne ([datetimeoffset]$Record.startedAtUtc).UtcDateTime.Ticks) {
        throw 'El registro no coincide con el proceso actual. No se actuó sobre ese PID.'
    }
    $child
}

function Get-LocalIdentity([Diagnostics.Process]$Child) {
    @{ pid = $Child.Id; name = $Child.ProcessName; startedAtUtc = $Child.StartTime.ToUniversalTime().ToString('O') }
}

function Get-LoopbackPort([string]$Origin) {
    if ($Origin -cnotmatch '^http://127\.0\.0\.1:([1-9][0-9]{3,4})$' -or [int]$Matches[1] -gt 65535) {
        throw 'Solo se admite un origen HTTP en 127.0.0.1.'
    }
    [int]$Matches[1]
}

function Test-OwnedListener([int]$Port, [Diagnostics.Process]$Child) {
    if ($Child.HasExited) { return $false }
    $active = @(Get-NetTCPConnection -State Listen -OwningProcess $Child.Id -ErrorAction SilentlyContinue)
    $active.Count -eq 1 -and $active[0].LocalAddress -ceq '127.0.0.1' -and
        $active[0].LocalPort -eq $Port -and !$Child.HasExited
}

function Test-EndpointKey([string]$Key) {
    ($Key -replace '__', ':' -replace '^(ASPNETCORE|DOTNET)_', '') -imatch
        '^(?:(?:URLS|HTTPS?_PORTS|CONTENTROOT)(?::|$)|Kestrel:Endpoints(?::|$))'
}

function Test-EndpointConfiguration($Values, [string]$Prefix = '') {
    if ($Values -is [Collections.IDictionary]) {
        foreach ($key in $Values.Keys) {
            $path = if ($Prefix) { "$($Prefix):$key" } else { [string]$key }
            if ((Test-EndpointKey $path) -or (Test-EndpointConfiguration $Values[$key] $path)) { return $true }
        }
    }
    return $false
}

function Assert-ExclusiveLoopbackConfiguration([string]$ApiProject) {
    foreach ($key in [Environment]::GetEnvironmentVariables('Process').Keys) {
        if (Test-EndpointKey ([string]$key)) {
            throw 'Hay configuración heredada del host o de escucha. Usa una terminal limpia; no se inició ni restauró nada.'
        }
    }

    # The child process uses this content root and the Demo environment, so only these files can configure it.
    foreach ($name in @('appsettings.json', 'appsettings.Demo.json')) {
        $file = Join-Path $ApiProject $name
        if (!(Test-Path -LiteralPath $file -PathType Leaf)) { continue }
        try { $settings = Get-Content -LiteralPath $file -Raw | ConvertFrom-Json -AsHashtable }
        catch { throw 'No se pudo comprobar la configuración local de direcciones de escucha.' }
        if (Test-EndpointConfiguration $settings) {
            throw 'La configuración local redefine el host o sus direcciones de escucha. No se inició ni restauró nada.'
        }
    }
}

function Wait-OwnedHttp([string]$Origin, [string]$Route, [Diagnostics.Process]$Child) {
    $port = Get-LoopbackPort $Origin
    $deadline = [DateTime]::UtcNow.AddSeconds(45)
    while (!$Child.HasExited -and [DateTime]::UtcNow -lt $deadline) {
        if (Test-OwnedListener $port $Child) {
            try {
                $response = Invoke-WebRequest -Uri ($Origin + $Route) -NoProxy -MaximumRedirection 0 `
                    -ConnectionTimeoutSeconds 2 -OperationTimeoutSeconds 2
                if ($response.StatusCode -eq 200 -and (Test-OwnedListener $port $Child)) { return }
            } catch { }
        }
        Start-Sleep -Milliseconds 300
    }
    throw "No respondió el proceso propio en $Origin$Route. Consulta los logs locales."
}

function Confirm-FreePort([int]$Port) {
    $probe = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, $Port)
    try { $probe.Start() }
    catch { throw "El puerto 127.0.0.1:$Port está ocupado. Selecciona otro; no se detendrá el proceso actual." }
    finally { $probe.Stop() }
}

function Read-DemoProfile($Paths) {
    $file = Join-Path $Paths.Root 'backend/src/Helpdesk.Api/appsettings.Demo.json'
    (Get-Content -LiteralPath $file -Raw | ConvertFrom-Json).DemoUsers
}

function Invoke-LocalRequest([string]$Uri, [string]$Method = 'GET', [hashtable]$Headers, [string]$Body) {
    $request = @{
        Uri = $Uri; Method = $Method; NoProxy = $true; MaximumRedirection = 0; SkipHttpErrorCheck = $true
        ConnectionTimeoutSeconds = 3; OperationTimeoutSeconds = 8
    }
    if ($Headers) { $request.Headers = $Headers }
    if ($Body) { $request.Body = $Body; $request.ContentType = 'application/json' }
    try { Invoke-WebRequest @request }
    catch { throw 'Falló una comprobación HTTP de la demo local. No se mostraron la solicitud ni sus credenciales.' }
}

function Test-LocalHelpdesk($Paths, $Receipt, [Diagnostics.Process]$Api, [Diagnostics.Process]$Web) {
    Wait-OwnedHttp $Receipt.apiOrigin '/health/live' $Api
    Wait-OwnedHttp $Receipt.webOrigin '/' $Web
    if ((Invoke-LocalRequest "$($Receipt.apiOrigin)/swagger/index.html").StatusCode -ne 200) { throw 'Swagger UI no responde.' }
    $spec = Invoke-LocalRequest "$($Receipt.apiOrigin)/swagger/v1/swagger.json"
    if ($spec.StatusCode -ne 200) { throw 'El documento OpenAPI no responde.' }
    $operations = 0
    foreach ($entry in ($spec.Content | ConvertFrom-Json).paths.PSObject.Properties) {
        $operations += @($entry.Value.PSObject.Properties.Name | Where-Object { $_ -in @('get','post','put','patch','delete') }).Count
    }
    if ($operations -ne 13) { throw 'El documento OpenAPI no describe las 13 operaciones esperadas.' }
    if ((Invoke-LocalRequest "$($Receipt.webOrigin)/api/dashboard").StatusCode -ne 401) {
        throw 'El proxy no devuelve el 401 esperado para un dashboard anónimo.'
    }

    $profile = Read-DemoProfile $Paths
    $accounts = @(
        @{ login = $profile.First.Email; password = $profile.First.Password; role = 'Requester' },
        @{ login = $profile.Second.Email; password = $profile.Second.Password; role = 'Requester' },
        @{ login = 'demo.support'; password = $profile.Support.Password; role = 'Support' }
    )
    $ids = @()
    foreach ($account in $accounts) {
        if (!(Test-OwnedListener (Get-LoopbackPort $Receipt.webOrigin) $Web) -or
            !(Test-OwnedListener (Get-LoopbackPort $Receipt.apiOrigin) $Api)) {
            throw 'Cambió el proceso de la demo antes del login.'
        }
        $body = @{ email = $account.login; password = $account.password } | ConvertTo-Json -Compress
        $login = Invoke-LocalRequest "$($Receipt.webOrigin)/api/auth/login" -Method POST -Body $body
        if ($login.StatusCode -ne 200) {
            throw "Login sintético fallido (HTTP $($login.StatusCode)); no se restableció ninguna cuenta."
        }
        $token = ($login.Content | ConvertFrom-Json).accessToken
        if (!$token) { throw 'La respuesta de login no contiene un token válido.' }
        $auth = @{ Authorization = "Bearer $token" }
        $session = Invoke-LocalRequest "$($Receipt.webOrigin)/api/session" -Headers $auth
        if ($session.StatusCode -ne 200) { throw 'No se pudo verificar la sesión de demo.' }
        $identity = $session.Content | ConvertFrom-Json
        if (!$identity.id -or $identity.role -cne $account.role) { throw 'La sesión de demo no devolvió el rol esperado.' }
        $ids += $identity.id
        if ((Invoke-LocalRequest "$($Receipt.webOrigin)/api/dashboard" -Headers $auth).StatusCode -ne 200) {
            throw 'La API no pudo leer el dashboard con la sesión de prueba.'
        }
    }
    if (@($ids | Sort-Object -Unique).Count -ne 3) { throw 'Las tres cuentas no son identidades distintas.' }
    Write-Output 'API y Angular disponibles; Swagger 13 operaciones; tres logins, roles y dashboards correctos; anónimo 401.'
    Write-Output "Angular: $($Receipt.webOrigin) · API: $($Receipt.apiOrigin) · Swagger: $($Receipt.apiOrigin)/swagger/"
}

function Invoke-LocalTool([string]$Executable, [string[]]$Arguments) {
    & $Executable @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Falló $Executable con código $LASTEXITCODE. Revisa el comando anterior." }
}

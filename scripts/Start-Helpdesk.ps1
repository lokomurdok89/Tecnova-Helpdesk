#Requires -Version 7.4
[CmdletBinding()]
param(
    [ValidateRange(1024, 65535)][int]$ApiPort = 5080,
    [ValidateRange(1024, 65535)][int]$WebPort = 4200,
    [switch]$Offline,
    [switch]$SampleData
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Helpdesk.Local.ps1')

function Get-SetupTools {
    if (!$IsWindows) { throw 'La automatización utiliza PowerShell en Windows. Consulta la opción manual.' }
    $dotnet = (Get-Command dotnet -CommandType Application | Select-Object -First 1).Source
    $node = (Get-Command node -CommandType Application | Select-Object -First 1).Source
    $npm = (Get-Command npm.cmd -CommandType Application | Select-Object -First 1).Source
    Get-Command Get-NetTCPConnection | Out-Null
    $sdk = (& $dotnet --version).Trim()
    if ($LASTEXITCODE -ne 0 -or [int]($sdk.Split('.')[0]) -lt 8) { throw 'Se requiere un SDK compatible con net8.0.' }
    $frameworks = & $dotnet --list-runtimes
    if ($LASTEXITCODE -ne 0 -or !($frameworks -match '^Microsoft.NETCore.App 8\.0\.') -or
        !($frameworks -match '^Microsoft.AspNetCore.App 8\.0\.')) { throw 'Instala los runtimes .NET y ASP.NET Core 8.' }
    $nodeVersion = [version]((& $node --version).TrimStart('v'))
    if ($LASTEXITCODE -ne 0 -or ($nodeVersion.Major -ne 24 -and
        ($nodeVersion.Major -ne 22 -or $nodeVersion -lt [version]'22.12.0'))) {
        throw 'Se requiere Node 24 o Node 22.12+ de la rama 22.'
    }
    Write-Host ".NET SDK $sdk · Node $nodeVersion"
    @{ dotnet = $dotnet; node = $node; npm = $npm }
}

function Get-RestoreConfig($Paths) {
    if (!$Offline) { return (Join-Path $PSScriptRoot 'NuGet.Config') }
    $cache = $env:NUGET_PACKAGES
    if (!$cache) { $cache = Join-Path ([Environment]::GetFolderPath('UserProfile')) '.nuget/packages' }
    if (!(Test-Path -LiteralPath $cache -PathType Container)) { throw 'No se encontró la caché local de NuGet.' }
    $cache = [Security.SecurityElement]::Escape((Resolve-Path -LiteralPath $cache).Path)
    $config = Join-Path $Paths.Runtime "offline-$([guid]::NewGuid().ToString('N')).nuget.config"
    [IO.File]::WriteAllText($config, "<configuration><packageSources><clear/><add key=`"cache`" value=`"$cache`"/></packageSources></configuration>")
    $config
}

function Initialize-LocalBuild($Paths, $Tools) {
    $config = Get-RestoreConfig $Paths
    Push-Location (Join-Path $Paths.Root 'backend')
    try {
        Invoke-LocalTool $Tools.dotnet @('restore', 'Helpdesk.sln', '--configfile', $config)
        Invoke-LocalTool $Tools.dotnet @('build', 'Helpdesk.sln', '-c', 'Release', '--no-restore')
        if (!$Paths.SampleData) {
            Invoke-LocalTool $Tools.dotnet @('tool', 'restore', '--configfile', $config)
            $previous = $env:HELPDESK_SQLITE_PATH
            $env:HELPDESK_SQLITE_PATH = $Paths.Database
            try {
                Invoke-LocalTool $Tools.dotnet @('tool', 'run', 'dotnet-ef', 'database', 'update',
                    '--project', 'src/Helpdesk.Infrastructure', '--configuration', 'Release', '--no-build')
            } finally { $env:HELPDESK_SQLITE_PATH = $previous }
        }
    } finally { Pop-Location }

    if ($Paths.SampleData -and !(Test-Path -LiteralPath $Paths.Marker)) {
        Push-Location $Paths.Root
        try {
            $project = 'tools/demo-data/DemoSample.csproj'
            Invoke-LocalTool $Tools.dotnet @('restore', $project, '--configfile', $config)
            Invoke-LocalTool $Tools.dotnet @('build', $project, '-c', 'Release', '--no-restore')
            Invoke-LocalTool $Tools.dotnet @('tools/demo-data/bin/Release/net8.0/DemoSample.dll', '--demo-sample')
        } finally { Pop-Location }
        Assert-ManagedDatabase $Paths
    }

    Push-Location (Join-Path $Paths.Root 'frontend')
    try {
        $npmArguments = @('ci', '--ignore-scripts', '--no-audit', '--no-fund', '--registry=https://registry.npmjs.org')
        if ($Offline) { $npmArguments += '--offline' }
        Invoke-LocalTool $Tools.npm $npmArguments
        $angularEnvironment = @{
            NG_BUILD_MAX_WORKERS = '2'; NG_BUILD_PARALLEL_TS = '0'; RAYON_NUM_THREADS = '2'
        }
        $prior = @{}
        foreach ($key in $angularEnvironment.Keys) {
            $prior[$key] = [Environment]::GetEnvironmentVariable($key, 'Process')
            [Environment]::SetEnvironmentVariable($key, $angularEnvironment[$key], 'Process')
        }
        try { Invoke-LocalTool $Tools.node @('node_modules/@angular/cli/bin/ng.js', 'build') }
        finally {
            foreach ($key in $prior.Keys) { [Environment]::SetEnvironmentVariable($key, $prior[$key], 'Process') }
        }
    } finally { Pop-Location }
}

if ($ApiPort -eq $WebPort) { throw 'Los puertos de la API y Angular deben ser distintos.' }
if ($SampleData -and (($env:ASPNETCORE_ENVIRONMENT -and $env:ASPNETCORE_ENVIRONMENT -cne 'Demo') -or
        ($env:DOTNET_ENVIRONMENT -and $env:DOTNET_ENVIRONMENT -cne 'Demo'))) {
    throw 'La muestra solo está disponible para Demo. Usa una terminal sin un entorno de aplicación distinto.'
}
$projectRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$apiProject = Join-Path $projectRoot 'backend/src/Helpdesk.Api'
Assert-ExclusiveLoopbackConfiguration $apiProject
$tools = Get-SetupTools
$paths = Get-LocalWorkspace -Create -SampleData:$SampleData
$lock = Open-LocalLock $paths
$api = $null
$web = $null
try {
    Assert-ManagedDatabase $paths -Initialize
    Assert-InactiveOtherMode $paths
    $apiOrigin = "http://127.0.0.1:$ApiPort"
    $webOrigin = "http://127.0.0.1:$WebPort"
    $previous = Read-LocalReceipt $paths
    if ($previous) {
        $runningApi = Get-LocalProcess $previous.api 'dotnet'
        $runningWeb = Get-LocalProcess $previous.web 'node'
        if ($runningApi -or $runningWeb) {
            if (!$runningApi -or !$runningWeb -or $previous.apiOrigin -cne $apiOrigin -or $previous.webOrigin -cne $webOrigin) {
                throw 'Hay una instancia administrada parcialmente activa o con otros puertos; usa Stop-Helpdesk antes de reiniciar.'
            }
            Test-LocalHelpdesk $paths $previous $runningApi $runningWeb
            return
        }
    }

    Confirm-FreePort $ApiPort
    Confirm-FreePort $WebPort
    Initialize-LocalBuild $paths $tools
    Confirm-FreePort $ApiPort
    Confirm-FreePort $WebPort

    $dll = Join-Path $apiProject 'bin/Release/net8.0/Helpdesk.Api.dll'
    $profile = Read-DemoProfile $paths
    $api = Start-Process -FilePath $tools.dotnet -ArgumentList ('"{0}"' -f $dll) `
        -WorkingDirectory $apiProject -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput (Join-Path $paths.Runtime 'api.out.log') `
        -RedirectStandardError (Join-Path $paths.Runtime 'api.err.log') -Environment @{
            HELPDESK_SQLITE_PATH = $paths.Database; ASPNETCORE_URLS = $apiOrigin
            ASPNETCORE_ENVIRONMENT = 'Demo'; DOTNET_ENVIRONMENT = 'Demo'
            Jwt__SigningKey = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
            Jwt__Issuer = $null; Jwt__Audience = $null; Jwt__LifetimeMinutes = $null
            DemoUsers__First__Email = [string]$profile.First.Email; DemoUsers__First__Password = [string]$profile.First.Password
            DemoUsers__Second__Email = [string]$profile.Second.Email; DemoUsers__Second__Password = [string]$profile.Second.Password
            DemoUsers__Support__Password = [string]$profile.Support.Password
        }
    Wait-OwnedHttp $apiOrigin '/health/live' $api

    $server = Join-Path $paths.Root 'tools/demo-data/serve.mjs'
    $browser = Join-Path $paths.Root 'frontend/dist/helpdesk/browser'
    $web = Start-Process -FilePath $tools.node `
        -ArgumentList ('"{0}" "{1}" {2} {3}' -f $server, $browser, $WebPort, $ApiPort) `
        -WorkingDirectory $paths.Runtime -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput (Join-Path $paths.Runtime 'web.out.log') `
        -RedirectStandardError (Join-Path $paths.Runtime 'web.err.log')
    $receipt = @{ apiOrigin = $apiOrigin; webOrigin = $webOrigin; api = Get-LocalIdentity $api; web = Get-LocalIdentity $web }
    Test-LocalHelpdesk $paths $receipt $api $web
    $temporary = Join-Path $paths.Runtime "runtime-$([guid]::NewGuid().ToString('N')).tmp"
    $receipt | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $temporary -Encoding utf8
    [IO.File]::Move($temporary, $paths.Receipt, $true)
} catch {
    foreach ($child in @($web, $api) | Where-Object { $_ }) {
        if (!$child.HasExited) { Stop-Process -InputObject $child -ErrorAction Continue; [void]$child.WaitForExit(5000) }
    }
    throw
} finally { $lock.Dispose() }

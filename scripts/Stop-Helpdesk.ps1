#Requires -Version 7.4
[CmdletBinding()]
param([switch]$SampleData)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Helpdesk.Local.ps1')
$paths = Get-LocalWorkspace -SampleData:$SampleData
$lock = Open-LocalLock $paths
try {
    Assert-ManagedDatabase $paths
    $receipt = Read-LocalReceipt $paths
    $web = Get-LocalProcess $receipt.web 'node'
    $api = Get-LocalProcess $receipt.api 'dotnet'
    foreach ($child in @($web, $api) | Where-Object { $_ }) {
        if (!$child.HasExited) { Stop-Process -InputObject $child }
        if (!$child.WaitForExit(5000)) { throw 'No se confirmó el cierre de un proceso administrado.' }
    }
    Write-Output 'Instancia local detenida (o ya inactiva). Se conservaron SQLite y los logs.'
} finally { $lock.Dispose() }

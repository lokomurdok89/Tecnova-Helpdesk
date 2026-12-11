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
    $api = Get-LocalProcess $receipt.api 'dotnet'
    $web = Get-LocalProcess $receipt.web 'node'
    if (!$api -or !$web) { throw 'La instancia administrada no está activa. Ejecuta Start-Helpdesk.' }
    Test-LocalHelpdesk $paths $receipt $api $web
} finally { $lock.Dispose() }

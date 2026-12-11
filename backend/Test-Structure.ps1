#Requires -Version 7.4
# Run with PowerShell 7.4+ (bundled Roslyn) and the installed .NET SDK.
[CmdletBinding()]
param([switch]$SelfTest)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName Microsoft.CodeAnalysis
Add-Type -AssemblyName Microsoft.CodeAnalysis.CSharp

$apiProgramPath = 'src/Helpdesk.Api/Program.cs'
$identityPaths = @{
    AuthController       = 'src/Helpdesk.Api/Controllers/AuthController.cs'
    LoginRequest         = 'src/Helpdesk.Api/Contracts/Requests/LoginRequest.cs'
    LoginResponse        = 'src/Helpdesk.Api/Contracts/Responses/LoginResponse.cs'
    JwtAuthentication    = 'src/Helpdesk.Api/Authentication/JwtAuthentication.cs'
    JwtAccessTokenIssuer = 'src/Helpdesk.Infrastructure/Authentication/JwtAccessTokenIssuer.cs'
    JwtSettings          = 'src/Helpdesk.Infrastructure/Configuration/JwtSettings.cs'
}

function Test-CSharpStructure([string]$source, [string]$path) {
    $tree = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($source)
    $root = $tree.GetRoot()
    $syntaxErrors = $tree.GetDiagnostics() | Where-Object Severity -eq Error
    foreach ($syntaxError in $syntaxErrors) {
        "${path}: $syntaxError"
    }

    $types = $root.DescendantNodes() | Where-Object {
        $_ -is [Microsoft.CodeAnalysis.CSharp.Syntax.BaseTypeDeclarationSyntax] -or
        $_ -is [Microsoft.CodeAnalysis.CSharp.Syntax.DelegateDeclarationSyntax]
    }
    $principalTypes = @($types | Where-Object {
        $_.Parent -is [Microsoft.CodeAnalysis.CSharp.Syntax.CompilationUnitSyntax] -or
        $_.Parent -is [Microsoft.CodeAnalysis.CSharp.Syntax.BaseNamespaceDeclarationSyntax]
    })
    $fileName = [IO.Path]::GetFileNameWithoutExtension($path)
    $isTopLevelEntryPoint = $fileName -ceq 'Program' -and
        ($root.Members | Where-Object { $_ -is [Microsoft.CodeAnalysis.CSharp.Syntax.GlobalStatementSyntax] })
    if ($path -ceq $apiProgramPath -and (
            -not $isTopLevelEntryPoint -or
            $root.AttributeLists.Count -gt 0 -or
            ($root.Members | Where-Object { $_ -isnot [Microsoft.CodeAnalysis.CSharp.Syntax.GlobalStatementSyntax] }) -or
            ($root.DescendantNodes() | Where-Object { $_ -is [Microsoft.CodeAnalysis.CSharp.Syntax.LocalFunctionStatementSyntax] }))) {
        "${path}: keep only top-level composition statements; move declarations out of Program.cs."
    }
    if ($principalTypes.Count -eq 0 -and -not $isTopLevelEntryPoint) {
        "${path}: no principal type."
    }
    if ($principalTypes.Count -gt 1) {
        "${path}: multiple principal types ($($principalTypes.Identifier.ValueText -join ', '))."
    }
    foreach ($type in $principalTypes) {
        $name = $type.Identifier.ValueText
        $expectedPath = $identityPaths[$name]
        if ($expectedPath -and $path -cne $expectedPath) {
            "${path}: $name must be in $expectedPath."
        }
        # EF's timestamp prefixes the partial migration's filename, not its class name.
        if ($path -match '(^|[/\\])Migrations[/\\]\d{14}_' -and
            'Migration' -in @($type.BaseList.Types | ForEach-Object { $_.Type.ToString() })) {
            $fileName = $fileName -replace '^\d{14}_', ''
        }
        if ($fileName -cne $type.Identifier.ValueText) {
            "${path}: filename does not match $($type.Identifier.ValueText)."
        }
    }
    foreach ($type in $types) {
        $isClass = $type -is [Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax] -or
            ($type -is [Microsoft.CodeAnalysis.CSharp.Syntax.RecordDeclarationSyntax] -and
                $type.ClassOrStructKeyword.ValueText -ne 'struct')
        if (-not $isClass) { continue }
        $span = $type.GetLocation().GetLineSpan()
        $declaration = if ($type.Modifiers.Count -gt 0) { $type.Modifiers[0] } else { $type.Keyword }
        $start = $declaration.GetLocation().GetLineSpan().StartLinePosition.Line + 1
        $lines = $span.EndLinePosition.Line + 2 - $start
        $name = $type.Identifier.ValueText
        if ($type.Parent -is [Microsoft.CodeAnalysis.CSharp.Syntax.BaseTypeDeclarationSyntax]) {
            "${path}:${start}: nested class $name."
        }
        if ($lines -gt 250) {
            "${path}:${start}: class $name has $lines physical lines (maximum 250)."
        }
    }
}

if ($SelfTest) {
    foreach ($name in $identityPaths.Keys) {
        $source = "class $name {}"
        $expectedPath = $identityPaths[$name]
        $wrongPath = "src/Helpdesk.Api/$name.cs"
        $wrongViolations = @(Test-CSharpStructure $source $wrongPath)
        if (@(Test-CSharpStructure $source $expectedPath).Count -ne 0 -or
            $wrongViolations.Count -ne 1 -or
            $wrongViolations[0] -cne "${wrongPath}: $name must be in $expectedPath.") {
            throw "Identity placement self-test failed for $name."
        }
    }
    $composition = 'var builder = WebApplication.CreateBuilder(args);'
    if (@(Test-CSharpStructure $composition $apiProgramPath).Count -ne 0) {
        throw 'Program.cs self-test rejected top-level composition.'
    }
    foreach ($declaration in @('partial class Program {}', 'void Configure() {}')) {
        if (-not (@(Test-CSharpStructure "$composition $declaration" $apiProgramPath) -like '*move declarations out of Program.cs*')) {
            throw "Program.cs self-test failed to reject: $declaration"
        }
    }
    'Structure self-tests OK: six Identity paths and Program.cs (type and local function).'
    return
}

$files = @(Get-ChildItem "$PSScriptRoot/src", "$PSScriptRoot/tests" -Recurse -File -Filter '*.cs' |
    Where-Object FullName -NotMatch '[/\\](bin|obj)[/\\]' | Sort-Object FullName |
    ForEach-Object { [IO.Path]::GetRelativePath($PSScriptRoot, $_.FullName).Replace('\', '/') })
$checked = 0
$generated = 0
$violations = @(
    foreach ($path in $files) {
        $source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $path))
        if ($source -match '\A\s*(?://[^\r\n]*\r?\n\s*)*//\s*<auto-generated\b') {
            $generated++
            continue
        }
        $checked++
        Test-CSharpStructure $source $path
    }
    foreach ($expectedPath in (@($apiProgramPath) + @($identityPaths.Values | Sort-Object))) {
        if ($files -cnotcontains $expectedPath) {
            "${expectedPath}: required file is missing."
        }
    }
)

$allowedReferences = @{
    'Helpdesk.Api' = @('Helpdesk.Application', 'Helpdesk.Infrastructure')
    'Helpdesk.Application' = @('Helpdesk.Domain')
    'Helpdesk.Domain' = @()
    'Helpdesk.Infrastructure' = @('Helpdesk.Application', 'Helpdesk.Domain')
}
foreach ($layer in ($allowedReferences.Keys | Sort-Object)) {
    $project = Join-Path $PSScriptRoot "src/$layer/$layer.csproj"
    $json = dotnet msbuild $project -nologo -getItem:ProjectReference -p:Configuration=Release
    if ($LASTEXITCODE -ne 0) { throw "Could not evaluate references for $layer." }
    $allowedPaths = $allowedReferences[$layer] | ForEach-Object {
        [IO.Path]::GetFullPath((Join-Path $PSScriptRoot "src/$_/$_.csproj"))
    }
    foreach ($reference in ($json | ConvertFrom-Json).Items.ProjectReference) {
        if ($reference.FullPath -notin $allowedPaths) {
            $violations += "$layer has a disallowed project reference: $($reference.Identity)."
        }
    }
}

if ($violations.Count -gt 0) { throw ($violations -join [Environment]::NewLine) }
"Structure OK: $checked C# files checked, $generated generated files excluded; four project layers, Identity paths and Program.cs checked."

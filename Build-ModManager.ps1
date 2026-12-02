[CmdletBinding()]
param([string]$Output = (Join-Path $PSScriptRoot 'Explosiovania-Mod-Manager.exe'))

$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw '.NET Framework 4.x is required to build the Windows launcher.' }

$desktop = Join-Path $PSScriptRoot 'desktop'
$arguments = @(
    '/nologo', '/target:winexe', '/langversion:5', '/optimize+', '/utf8output',
    "/out:$Output",
    '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll',
    '/reference:System.Web.Extensions.dll',
    '/reference:System.IO.Compression.dll',
    '/reference:System.IO.Compression.FileSystem.dll',
    "/win32icon:$(Join-Path $desktop 'app.ico')",
    "/win32manifest:$(Join-Path $desktop 'app.manifest')",
    "/resource:$(Join-Path $PSScriptRoot 'bootstrap.gd'),bootstrap.gd",
    "/resource:$(Join-Path $PSScriptRoot 'bootstrap.tscn'),bootstrap.tscn"
)
$arguments += @(Get-ChildItem -LiteralPath $desktop -Filter '*.cs' -File | ForEach-Object FullName)
& $compiler @arguments
if ($LASTEXITCODE -ne 0) { throw "Compilation failed with exit code $LASTEXITCODE." }
Write-Output (Resolve-Path -LiteralPath $Output).Path

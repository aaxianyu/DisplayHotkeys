$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$sourceDir = Join-Path $root "src"
$outputDir = Join-Path $root "bin"
$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (-not (Test-Path $csc)) {
    $csc = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe"
}

if (-not (Test-Path $csc)) {
    throw ".NET Framework 4.x csc.exe was not found."
}

New-Item -ItemType Directory -Force -Path $outputDir | Out-Null
$sources = @(Get-ChildItem -Path $sourceDir -Filter "*.cs" | ForEach-Object { $_.FullName })
$output = Join-Path $outputDir "DisplayHotkeys.exe"

$compilerArgs = @(
    "/nologo",
    "/target:winexe",
    "/platform:anycpu",
    "/optimize+",
    "/codepage:65001",
    "/r:System.dll",
    "/r:System.Core.dll",
    "/r:System.Drawing.dll",
    "/r:System.Windows.Forms.dll",
    ("/win32icon:" + (Join-Path $root "app.ico")),
    ("/win32manifest:" + (Join-Path $root "app.manifest")),
    ("/out:" + $output)
) + $sources

& $csc @compilerArgs
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE."
}

Write-Host "Built: $output"
Get-Item $output | Select-Object Name, Length, LastWriteTime | Format-Table -AutoSize

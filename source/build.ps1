# SPDX-License-Identifier: GPL-3.0-only
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$dist = Join-Path $here 'dist'
$icon = Join-Path $here 'xiaoxie.ico'
$manifest = Join-Path $here 'app.manifest'
$outExe = Join-Path $dist 'XiaoXie.exe'

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
    $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $csc)) {
    throw '.NET Framework 4.x C# compiler was not found.'
}
if (-not (Test-Path -LiteralPath $icon)) {
    $python = Get-Command python -ErrorAction SilentlyContinue
    if (-not $python) { throw 'xiaoxie.ico is missing and Python is not available.' }
    & $python.Source (Join-Path $here 'make_icon.py') $icon
    if ($LASTEXITCODE -ne 0) { throw 'Icon generation failed.' }
}

New-Item -ItemType Directory -Force -Path $dist | Out-Null
$sources = Get-ChildItem -LiteralPath $here -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName }
$arguments = @(
    '/nologo',
    '/codepage:65001',
    '/target:winexe',
    '/platform:anycpu',
    '/optimize+',
    '/debug-',
    "/win32icon:$icon",
    "/win32manifest:$manifest",
    '/reference:System.dll',
    '/reference:System.Core.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Management.dll',
    '/reference:System.Windows.Forms.dll',
    "/out:$outExe"
) + $sources

& $csc @arguments
if ($LASTEXITCODE -ne 0) { throw "Compilation failed with exit code $LASTEXITCODE." }
Get-Item -LiteralPath $outExe | Select-Object FullName, Length, LastWriteTime

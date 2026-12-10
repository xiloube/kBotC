$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $csc)) {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (!(Test-Path $csc)) {
    throw 'csc.exe not found - .NET Framework 4.x is required.'
}

$sources = Get-ChildItem -Path (Join-Path $root 'src') -Recurse -Filter *.cs | ForEach-Object { $_.FullName }
$outDir = Split-Path $root -Parent
$out = Join-Path $outDir 'kBot.exe'
$icon = Join-Path $outDir 'kBot.ico'

$cscArgs = @(
    '/nologo',
    '/target:winexe',
    '/optimize+',
    "/out:$out",
    '/r:System.dll',
    '/r:System.Core.dll',
    '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll'
)
if (Test-Path $icon) {
    $cscArgs += "/win32icon:$icon"
}
$cscArgs += $sources

& $csc $cscArgs
if ($LASTEXITCODE -ne 0) {
    throw "Build failed with exit code $LASTEXITCODE"
}
Write-Host "Built $out"

$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "No se encontro csc.exe en $csc"
}

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root "src\SyncthingHeadless.cs"
$ico = Join-Path $root "src\syncthing.ico"
$syncthingExe = Join-Path $root "syncthing.exe"
$out = Join-Path $root "Syncthing-Headless.exe"

if (-not (Test-Path $syncthingExe)) {
    throw "No se encontro syncthing.exe en $syncthingExe"
}
if (-not (Test-Path $ico)) {
    throw "No se encontro syncthing.ico en $ico"
}

& $csc /nologo /optimize+ /platform:anycpu /target:winexe /win32icon:$ico /resource:"$syncthingExe,syncthing.exe" /out:$out /reference:System.Windows.Forms.dll $src
if ($LASTEXITCODE -ne 0) {
    throw "Error al compilar Syncthing-Headless.exe"
}

Write-Host "Compilado correctamente: $out"

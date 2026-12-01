<#
.SYNOPSIS
    Compilación integral (.NET 11 Debug + Release), ejecución de pruebas, empaquetado zero-dependencias
    (Instalador Inno Setup 7 + Paquete Portable ZIP) y generación de checksums SHA-256.
#>
[CmdletBinding()]
param(
    [switch]$SkipTests,
    [switch]$SkipDebug,
    [string]$Version = ""
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$RepoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $RepoRoot

try {
    if ([string]::IsNullOrWhiteSpace($Version)) {
        $Version = (Get-Content (Join-Path $RepoRoot "VERSION.txt") -Raw).Trim()
    }

    # Resolver SDK .NET 11 (prioriza instalación local de usuario con .NET 11)
    $userDotnet = Join-Path $env:LOCALAPPDATA "Microsoft\dotnet"
    if (Test-Path (Join-Path $userDotnet "dotnet.exe")) {
        $env:PATH = "$userDotnet;$env:PATH"
        $env:DOTNET_ROOT = $userDotnet
    }

    $sdkList = & dotnet --list-sdks
    if (-not ($sdkList | Select-String "^11\.")) {
        throw "No se detectó .NET 11 SDK. SDKs disponibles:`n$($sdkList -join "`n")"
    }

    # Resolver Inno Setup 7 (ISCC.exe)
    $isccCandidates = @(
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 7\ISCC.exe"),
        "C:\Program Files (x86)\Inno Setup 7\ISCC.exe",
        "C:\Program Files\Inno Setup 7\ISCC.exe"
    )
    $iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $iscc) {
        throw "No se encontró Inno Setup 7 (ISCC.exe)."
    }

    $sln = Join-Path $RepoRoot "SolicitudImportaciones.sln"
    $desktopProj = Join-Path $RepoRoot "src\SolicitudImportaciones.Desktop\SolicitudImportaciones.Desktop.csproj"
    $publishDir = Join-Path $RepoRoot "publish\win-x64"
    $portableDir = Join-Path $RepoRoot "publish\portable_stage"
    $outDir = Join-Path $RepoRoot "Instalador"

    Write-Host "=== [1/6] Restaurando solución .NET 11 ===" -ForegroundColor Cyan
    & dotnet restore $sln
    if ($LASTEXITCODE -ne 0) { throw "Error en dotnet restore." }

    if (-not $SkipDebug) {
        Write-Host "=== [2/6] Compilando configuración Debug ===" -ForegroundColor Cyan
        & dotnet build $sln -c Debug --no-restore
        if ($LASTEXITCODE -ne 0) { throw "Error en compilación Debug." }
    }

    Write-Host "=== [3/6] Compilando configuración Release ===" -ForegroundColor Cyan
    & dotnet build $sln -c Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw "Error en compilación Release." }

    if (-not $SkipTests) {
        Write-Host "=== [4/6] Ejecutando suite completa de pruebas automatizadas (Release) ===" -ForegroundColor Cyan
        & dotnet test $sln -c Release --no-build --blame-hang-timeout 30s
        if ($LASTEXITCODE -ne 0) { throw "Fallaron las pruebas automatizadas." }
    }

    Write-Host "=== [5/6] Publicando binario x64 Self-Contained (Zero Dependencias) ===" -ForegroundColor Cyan
    if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
    if (Test-Path $portableDir) { Remove-Item $portableDir -Recurse -Force }
    New-Item -ItemType Directory -Path $publishDir -Force | Out-Null
    New-Item -ItemType Directory -Path $outDir -Force | Out-Null

    # Limpia instaladores/zips previos de la carpeta de salida para reflejar exactamente el build actual
    Get-ChildItem $outDir -Filter "SolicitudImportaciones_Setup_*.exe" | Remove-Item -Force -ErrorAction SilentlyContinue
    Get-ChildItem $outDir -Filter "SolicitudImportaciones_Portable_*.zip" | Remove-Item -Force -ErrorAction SilentlyContinue

    & dotnet publish $desktopProj `
        -c Release `
        -r win-x64 `
        --self-contained true `
        -p:PublishSingleFile=false `
        -p:PublishReadyToRun=false `
        -p:DebugType=none `
        -p:DebugSymbols=false `
        -p:Version=$Version `
        -o $publishDir
    if ($LASTEXITCODE -ne 0) { throw "Error en dotnet publish win-x64." }

    # Eliminar símbolos residuales si existieran
    Get-ChildItem $publishDir -Recurse -Include *.pdb | Remove-Item -Force -ErrorAction SilentlyContinue

    Write-Host "=== [6/6] Generando Instalador Inno Setup 7 + Paquete Portable ZIP ===" -ForegroundColor Cyan
    & $iscc "/DAppVersion=$Version" "/DPublishDir=$publishDir" "/DOutputDir=$outDir" (Join-Path $RepoRoot "installer\SolicitudImportaciones.iss")
    if ($LASTEXITCODE -ne 0) { throw "Error compilando instalador con ISCC.exe." }

    # Empaquetar paquete portable con bandera portable.flag (Data/, Config/, Logs/ junto al ejecutable)
    Copy-Item -Path $publishDir -Destination $portableDir -Recurse -Force
    Set-Content -Path (Join-Path $portableDir "portable.flag") -Value "PORTABLE_MODE=TRUE`nVERSION=$Version" -Encoding UTF8
    Copy-Item -Path (Join-Path $RepoRoot "README.md") -Destination $portableDir -Force -ErrorAction SilentlyContinue
    Copy-Item -Path (Join-Path $RepoRoot "CHANGELOG.md") -Destination $portableDir -Force -ErrorAction SilentlyContinue
    Copy-Item -Path (Join-Path $RepoRoot "LICENSE") -Destination $portableDir -Force -ErrorAction SilentlyContinue

    $portableZip = Join-Path $outDir "SolicitudImportaciones_Portable_v${Version}_win-x64.zip"
    Compress-Archive -Path (Join-Path $portableDir "*") -DestinationPath $portableZip -CompressionLevel Optimal -Force

    # Checksums SHA-256 reales de los artefactos generados
    $setupExe = Join-Path $outDir "SolicitudImportaciones_Setup_v${Version}_x64_SelfContained.exe"
    $hashes = @()
    foreach ($file in @($setupExe, $portableZip)) {
        if (-not (Test-Path $file)) { throw "Artefacto esperado no encontrado: $file" }
        $h = Get-FileHash -Path $file -Algorithm SHA256
        $hashes += "$($h.Hash.ToLowerInvariant()) *$([System.IO.Path]::GetFileName($file))"
    }

    $checksumFile = Join-Path $outDir "checksums_sha256.txt"
    Set-Content -Path $checksumFile -Value $hashes -Encoding UTF8

    Write-Host "`nArtefactos generados correctamente (v$Version):" -ForegroundColor Green
    Get-ChildItem $outDir | Format-Table Name, @{Label="MB"; Expression={"{0:N2}" -f ($_.Length / 1MB)}}, LastWriteTime -AutoSize
}
finally {
    Pop-Location
}

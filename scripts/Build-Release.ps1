param(
    [switch]$SkipInstaller
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

function Assert-LastExitCode([string]$stepName) {
    if ($LASTEXITCODE -ne 0) {
        throw "Falló el paso '$stepName' con código de salida $LASTEXITCODE."
    }
}

function Get-PeInfo([string]$FilePath) {
    $bytes = [System.IO.File]::ReadAllBytes($FilePath)
    if ($bytes.Length -lt 64 -or $bytes[0] -ne 0x4D -or $bytes[1] -ne 0x5A) {
        throw "El archivo '$FilePath' no tiene firma PE/MZ válida."
    }

    $peOffset = [BitConverter]::ToInt32($bytes, 0x3C)
    if ([BitConverter]::ToUInt32($bytes, $peOffset) -ne 0x00004550) {
        throw "Cabecera PE inválida en '$FilePath'."
    }

    $coffOffset = $peOffset + 4
    $sectionCount = [BitConverter]::ToUInt16($bytes, $coffOffset + 2)
    $optHeaderSize = [BitConverter]::ToUInt16($bytes, $coffOffset + 16)
    $optHeaderOffset = $coffOffset + 20
    $magic = [BitConverter]::ToUInt16($bytes, $optHeaderOffset)

    if ($magic -eq 0x020B) {
        $archKind = "PE32+"
        $importRva = [BitConverter]::ToUInt32($bytes, $optHeaderOffset + 120)
        $importSize = [BitConverter]::ToUInt32($bytes, $optHeaderOffset + 124)
    } elseif ($magic -eq 0x010B) {
        $archKind = "PE32"
        $importRva = [BitConverter]::ToUInt32($bytes, $optHeaderOffset + 104)
        $importSize = [BitConverter]::ToUInt32($bytes, $optHeaderOffset + 108)
    } else {
        throw "Cabecera PE inválida en '$FilePath': Magic=0x$($magic.ToString('X4'))."
    }

    if ($importRva -eq 0 -or $importSize -eq 0) {
        return [pscustomobject]@{ Arch = $archKind; Imports = @() }
    }

    $sectionsOffset = $optHeaderOffset + $optHeaderSize
    $sections = for ($i = 0; $i -lt $sectionCount; $i++) {
        $sOff = $sectionsOffset + ($i * 40)
        [pscustomobject]@{
            VirtualSize = [BitConverter]::ToUInt32($bytes, $sOff + 8)
            VirtualAddr = [BitConverter]::ToUInt32($bytes, $sOff + 12)
            RawSize     = [BitConverter]::ToUInt32($bytes, $sOff + 16)
            RawPointer  = [BitConverter]::ToUInt32($bytes, $sOff + 20)
        }
    }

    $rvaToOffset = {
        param([uint32]$rva)
        foreach ($sec in $sections) {
            $span = [Math]::Max($sec.VirtualSize, $sec.RawSize)
            if ($rva -ge $sec.VirtualAddr -and $rva -lt ($sec.VirtualAddr + $span)) {
                return [int]($rva - $sec.VirtualAddr + $sec.RawPointer)
            }
        }
        return -1
    }

    $impFileOffset = & $rvaToOffset $importRva
    if ($impFileOffset -lt 0) {
        return [pscustomobject]@{ Arch = $archKind; Imports = @() }
    }

    $imports = New-Object System.Collections.Generic.List[string]
    $cursor = $impFileOffset
    while ($cursor + 20 -le $bytes.Length) {
        $origFirstThunk = [BitConverter]::ToUInt32($bytes, $cursor)
        $nameRva = [BitConverter]::ToUInt32($bytes, $cursor + 12)
        $firstThunk = [BitConverter]::ToUInt32($bytes, $cursor + 16)
        if ($origFirstThunk -eq 0 -and $nameRva -eq 0 -and $firstThunk -eq 0) {
            break
        }

        if ($nameRva -ne 0) {
            $nameOffset = & $rvaToOffset $nameRva
            if ($nameOffset -ge 0) {
                $end = $nameOffset
                while ($end -lt $bytes.Length -and $bytes[$end] -ne 0) { $end++ }
                $dllName = [System.Text.Encoding]::ASCII.GetString($bytes, $nameOffset, $end - $nameOffset)
                if (-not [string]::IsNullOrWhiteSpace($dllName)) {
                    $imports.Add($dllName)
                }
            }
        }

        $cursor += 20
    }

    return [pscustomobject]@{ Arch = $archKind; Imports = $imports }
}

$allowedOsDlls = @(
    'KERNEL32.dll','USER32.dll','GDI32.dll','ADVAPI32.dll','SHELL32.dll','ole32.dll','OLEAUT32.dll',
    'COMCTL32.dll','COMDLG32.dll','WS2_32.dll','bcrypt.dll','CRYPT32.dll','SHLWAPI.dll','WINMM.dll',
    'VERSION.dll','USERENV.dll','RPCRT4.dll','ntdll.dll','Secur32.dll','SETUPAPI.dll','WINSPOOL.DRV',
    'IMM32.dll','UxTheme.dll','dwmapi.dll','PROPSYS.dll','GdiPlus.dll','MSIMG32.dll','WLDAP32.dll',
    'Normaliz.dll','urlmon.dll','WINHTTP.dll','IPHLPAPI.dll','PSAPI.DLL','dbghelp.dll','cfgmgr32.dll',
    'bcryptPrimitives.dll'
)

Write-Host "=== 1. Restaurando dependencias (SISPRO.sln) ==="
dotnet restore SISPRO.sln
Assert-LastExitCode "dotnet restore SISPRO.sln"

Write-Host "=== 2. Compilando Debug x64 y x86 (0 errores, 0 advertencias) ==="
dotnet build SISPRO.sln -c Debug -p:Platform="Any CPU" --no-restore
Assert-LastExitCode "dotnet build Debug AnyCPU"
dotnet build SISPRO.sln -c Debug -p:Platform="x64" --no-restore
Assert-LastExitCode "dotnet build Debug x64"
dotnet build SISPRO.sln -c Debug -p:Platform="x86" --no-restore
Assert-LastExitCode "dotnet build Debug x86"

Write-Host "=== 3. Compilando Release x64 y x86 (0 errores, 0 advertencias) ==="
dotnet build SISPRO.sln -c Release -p:Platform="x64" --no-restore
Assert-LastExitCode "dotnet build Release x64"
dotnet build SISPRO.sln -c Release -p:Platform="x86" --no-restore
Assert-LastExitCode "dotnet build Release x86"
dotnet build SISPRO.sln -c Release -p:Platform="Any CPU" --no-restore
Assert-LastExitCode "dotnet build Release AnyCPU"

Write-Host "=== 4. Ejecutando suite completa de pruebas automatizadas ==="
dotnet test SISPRO.sln -c Release --no-build --verbosity minimal
Assert-LastExitCode "dotnet test Release"

[xml]$props = Get-Content (Join-Path $root "Directory.Build.props")
$appVersion = $props.Project.PropertyGroup.Version.Trim()
$releaseDate = ($props.Project.ItemGroup.AssemblyMetadata | Where-Object { $_.Include -eq 'ReleaseDate' } | Select-Object -First 1).Value
if ([string]::IsNullOrWhiteSpace($releaseDate)) { $releaseDate = Get-Date -Format "dd-MM-yyyy" }

$outDir = Join-Path $root "installer\Output"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$iscc = $null
if (-not $SkipInstaller) {
    $isccCmd = Get-Command "ISCC.exe" -ErrorAction SilentlyContinue
    $isccCandidates = @(
        "$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe",
        "C:\Program Files\Inno Setup 7\ISCC.exe",
        "C:\Program Files (x86)\Inno Setup 7\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
        "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        "C:\Program Files\Inno Setup 6\ISCC.exe",
        ($isccCmd?.Source)
    ) | Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
    $iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $iscc) {
        throw "No se encontró Inno Setup 7 ni 6 (ISCC.exe)."
    }
}

$checksumEntries = [System.Collections.Generic.List[string]]::new()

foreach ($arch in @("win-x64", "win-x86")) {
    Write-Host "=== 5. Publicando paquete autocontenido $arch (ReadyToRun + Zero Dependencias) ==="
    dotnet restore src\Sispro.UI\Sispro.UI.csproj -r $arch -p:PublishReadyToRun=true
    Assert-LastExitCode "dotnet restore $arch"
    $pubDir = Join-Path $root "publish\$arch"
    if (Test-Path $pubDir) { Remove-Item $pubDir -Recurse -Force }
    dotnet publish src\Sispro.UI\Sispro.UI.csproj -c Release -r $arch --self-contained true -p:PublishReadyToRun=true --no-restore -o $pubDir
    Assert-LastExitCode "dotnet publish $arch"
    if (-not (Test-Path (Join-Path $pubDir "SISPRO.exe"))) {
        throw "No se generó SISPRO.exe en '$pubDir'."
    }

    # Limpiar símbolos de depuración y XML de documentación antes de empaquetar
    Get-ChildItem $pubDir -Include *.pdb,*.xml -Recurse -File | Remove-Item -Force

    # Verificar cero dependencias nativas externas fuera de DLLs del SO Windows
    $expectedHostArch = if ($arch -eq "win-x64") { "PE32+" } else { "PE32" }
    foreach ($binName in @("SISPRO.exe", "e_sqlite3.dll", "coreclr.dll", "hostfxr.dll", "hostpolicy.dll", "Sispro.AccessWorker.exe")) {
        $binPath = Join-Path $pubDir $binName
        if (-not (Test-Path $binPath)) {
            throw "Falta binario autocontenido crítico '$binPath'."
        }
        $pe = Get-PeInfo $binPath
        $expectedArch = if ($binName -eq "Sispro.AccessWorker.exe") { "PE32" } else { $expectedHostArch }
        if ($pe.Arch -ne $expectedArch) {
            throw "Arquitectura PE inesperada en '$binName' ($arch): esperada $expectedArch, encontrada $($pe.Arch)."
        }

        foreach ($imp in $pe.Imports) {
            $isApiSet = $imp.StartsWith("api-ms-win-", [System.StringComparison]::OrdinalIgnoreCase) -or
                        $imp.StartsWith("ext-ms-win-", [System.StringComparison]::OrdinalIgnoreCase)
            $isWorkerManagedHost = ($binName -eq "Sispro.AccessWorker.exe") -and $imp.Equals("mscoree.dll", [System.StringComparison]::OrdinalIgnoreCase)
            $isAllowed = $allowedOsDlls | Where-Object { $_.Equals($imp, [System.StringComparison]::OrdinalIgnoreCase) }
            if (-not $isApiSet -and -not $isAllowed -and -not $isWorkerManagedHost) {
                throw "Dependencia nativa externa no permitida en '$binName' ($arch): '$imp'"
            }
        }
        Write-Host "PE Zero-Dep OK [$arch / $($pe.Arch)] ($binName): $($pe.Imports.Count) imports nativos del SO."
    }

    Write-Host "=== 6. Generando edición Portable Zero Dependencias $arch (ZIP) ==="
    $portableStage = Join-Path $root "publish\portable_stage_$arch"
    if (Test-Path $portableStage) { Remove-Item $portableStage -Recurse -Force }
    Copy-Item -Path $pubDir -Destination $portableStage -Recurse -Force
    Get-ChildItem $portableStage -Include *.pdb,*.xml -Recurse -File | Remove-Item -Force
    Get-ChildItem (Join-Path $portableStage "Data") -Filter "*-wal" -ErrorAction SilentlyContinue | Remove-Item -Force
    Get-ChildItem (Join-Path $portableStage "Data") -Filter "*-shm" -ErrorAction SilentlyContinue | Remove-Item -Force
    New-Item -ItemType Directory -Force -Path (Join-Path $portableStage "Data") | Out-Null
    New-Item -ItemType Directory -Force -Path (Join-Path $portableStage "Logs") | Out-Null
    New-Item -ItemType Directory -Force -Path (Join-Path $portableStage "Temp") | Out-Null

    @(
        "mode=portable"
        "product=SISPRO"
        "version=$appVersion"
        "arch=$arch"
        "date=$releaseDate"
    ) | Set-Content -Path (Join-Path $portableStage "portable.mode") -Encoding UTF8

    $readmePortableSrc = Join-Path $root "installer\Assets\LEEME_PORTABLE.txt"
    if (Test-Path $readmePortableSrc) {
        Copy-Item -Path $readmePortableSrc -Destination (Join-Path $portableStage "LEEME.txt") -Force
    }

    $portableZipName = "SISPRO_Portable_v${appVersion}_${arch}.zip"
    $portableZipPath = Join-Path $outDir $portableZipName
    if (Test-Path $portableZipPath) { Remove-Item $portableZipPath -Force }
    Compress-Archive -Path (Join-Path $portableStage "*") -DestinationPath $portableZipPath -CompressionLevel Optimal
    Remove-Item $portableStage -Recurse -Force
    $portableHash = (Get-FileHash $portableZipPath -Algorithm SHA256).Hash.ToLowerInvariant()
    Write-Host "Portable ZIP generado ($arch): $portableZipPath ($portableHash)"
    $checksumEntries.Add("$portableHash  $portableZipName")

    if (-not $SkipInstaller) {
        $verInfo = (Get-Item $iscc).VersionInfo
        $innoVer = if (-not [string]::IsNullOrWhiteSpace($verInfo.FileVersion) -and $verInfo.FileVersion -ne "0.0.0.0") {
            $verInfo.FileVersion.Trim()
        } else {
            $verInfo.ProductVersion.Trim()
        }
        Write-Host "=== 7. Compilando instalador Inno Setup ($innoVer) [$arch] ==="
        & $iscc "/DTargetArch=$arch" (Join-Path $root "installer\Setup_SISPRO.iss")
        Assert-LastExitCode "ISCC.exe ($arch)"

        $setupName = "SISPRO_Setup_v${appVersion}_${arch}.exe"
        $setupExe = Join-Path $outDir $setupName
        $setupHash = (Get-FileHash $setupExe -Algorithm SHA256).Hash.ToLowerInvariant()
        Write-Host "Instalador generado ($arch): $setupExe ($setupHash)"
        $checksumEntries.Add("$setupHash  $setupName")
    }
}

$checksumEntries = [System.Collections.Generic.List[string]]($checksumEntries | Sort-Object { $_.Split('  ')[-1] })
$checksumFile = Join-Path $outDir "checksums_sha256.txt"
$checksumEntries | Set-Content -Path $checksumFile -Encoding UTF8
Write-Host "Checksums guardados en: $checksumFile"

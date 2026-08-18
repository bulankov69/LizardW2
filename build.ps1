param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",

    # x86 = 32-bit game (Win32 in VC++); Both = Release\x64 and Release\x86
    [ValidateSet("x64", "x86", "Both")]
    [string]$Platform = "Both",

    # Optional overrides for x64 Il2Cpp Doorstop (when empty, auto-detect under Program Files\dotnet)
    [string]$CoreClrPath = "",
    [string]$CorlibDir = "",

    # Optional overrides for x86 Il2Cpp Doorstop (when empty, auto-detect under Program Files (x86)\dotnet)
    [string]$CoreClrPathX86 = "",
    [string]$CorlibDirX86 = ""
)

$ErrorActionPreference = "Stop"

function Remove-LizardBuildArtifacts {
    param(
        [Parameter(Mandatory)][string]$Root
    )

    Write-Host "==> Removing intermediate build folders (bin/obj, repo x64|Win32; .\Release is not deleted)..."

    $relativePaths = @(
        "x64"
        "Win32"
        "Core\DoorstopBootstrap\bin"
        "Core\DoorstopBootstrap\obj"
        "Core\Lizard.ManagedTools\bin"
        "Core\Lizard.ManagedTools\obj"
        "Core\Lizard\obj"
        "Core\LizardMetadataBridge\obj"
        "GUI\bin"
        "GUI\obj"
        "Tools\LizardInject\bin"
        "Tools\LizardInject\obj"
    )

    foreach ($rel in $relativePaths) {
        $full = Join-Path $Root $rel
        if (-not (Test-Path -LiteralPath $full)) {
            continue
        }
        Write-Host "    Remove-Item $rel"
        Remove-Item -LiteralPath $full -Recurse -Force -ErrorAction Stop
    }
}

function Resolve-MSBuild {
    $msbuildCmd = Get-Command msbuild -ErrorAction SilentlyContinue
    if ($msbuildCmd) {
        return $msbuildCmd.Source
    }

    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path $vswhere) {
        $installPath = & $vswhere -latest -requires Microsoft.Component.MSBuild -property installationPath
        if ($installPath) {
            $candidate = Join-Path $installPath "MSBuild\Current\Bin\MSBuild.exe"
            if (Test-Path $candidate) {
                return $candidate
            }
        }
    }

    throw "MSBuild not found. Run in Developer PowerShell for VS or install Visual Studio Build Tools."
}

function Resolve-CoreClrUnderRoot {
    param(
        [Parameter(Mandatory)][string]$RuntimeRoot
    )

    if (-not (Test-Path $RuntimeRoot)) {
        return $null
    }

    $runtimeDirs = Get-ChildItem -Path $RuntimeRoot -Directory -ErrorAction SilentlyContinue | Where-Object {
        $_.Name -like "10.*"
    } | Sort-Object { [version]$_.Name } -Descending

    if (-not $runtimeDirs -or $runtimeDirs.Count -eq 0) {
        return $null
    }

    $selectedDir = $runtimeDirs[0].FullName
    $selectedCoreClr = Join-Path $selectedDir "coreclr.dll"
    if (-not (Test-Path $selectedCoreClr)) {
        return $null
    }

    return @{
        CoreClrPath = $selectedCoreClr
        CorlibDir   = $selectedDir
    }
}

function Resolve-CoreClr64 {
    param(
        [string]$OverridePath,
        [string]$OverrideDir
    )

    if (-not [string]::IsNullOrWhiteSpace($OverridePath) -and -not [string]::IsNullOrWhiteSpace($OverrideDir)) {
        return @{
            CoreClrPath = $OverridePath
            CorlibDir   = $OverrideDir
        }
    }

    $runtimeRoot = Join-Path $env:ProgramFiles "dotnet\shared\Microsoft.NETCore.App"
    $r = Resolve-CoreClrUnderRoot -RuntimeRoot $runtimeRoot
    if (-not $r) {
        throw "Cannot auto-detect x64 CoreCLR: install .NET 10 runtime (x64) or pass -CoreClrPath and -CorlibDir."
    }
    return $r
}

function Resolve-CoreClr86 {
    param(
        [string]$OverridePath,
        [string]$OverrideDir
    )

    if (-not [string]::IsNullOrWhiteSpace($OverridePath) -and -not [string]::IsNullOrWhiteSpace($OverrideDir)) {
        return @{
            CoreClrPath = $OverridePath
            CorlibDir   = $OverrideDir
        }
    }

    $pf86 = ${env:ProgramFiles(x86)}
    if ([string]::IsNullOrWhiteSpace($pf86)) {
        throw "Cannot auto-detect x86 CoreCLR: %ProgramFiles(x86)% is unset."
    }

    $runtimeRoot = Join-Path $pf86 "dotnet\shared\Microsoft.NETCore.App"
    $r = Resolve-CoreClrUnderRoot -RuntimeRoot $runtimeRoot
    if (-not $r) {
        throw @"
Cannot auto-detect x86 CoreCLR under:
  $runtimeRoot

Install the x86 .NET 10 runtime (Windows Desktop or ASP.NET bundle includes it), or pass -CoreClrPathX86 and -CorlibDirX86.
"@
    }
    return $r
}

function Update-Il2CppConfig {
    param(
        [string]$ConfigPath,
        [string]$NewCoreClrPath,
        [string]$NewCorlibDir
    )

    $content = Get-Content -Path $ConfigPath -Raw
    $content = [regex]::Replace($content, "(?m)^coreclr_path=.*$", "coreclr_path=$NewCoreClrPath")
    $content = [regex]::Replace($content, "(?m)^corlib_dir=.*$", "corlib_dir=$NewCorlibDir")
    Set-Content -Path $ConfigPath -Value $content -Encoding UTF8
}

function Resolve-WinHttpPath {
    param(
        [Parameter(Mandatory)][ValidateSet("x64", "x86")][string]$Arch,
        [string]$Root
    )

    if ($Arch -eq "x64") {
        $primary = Join-Path $Root "res\winhttp_x64.dll"
        $fallback = Join-Path $Root "res\winhttp.dll"
        if (Test-Path $primary) { return $primary }
        if (Test-Path $fallback) { return $fallback }
        throw "x64 Doorstop proxy not found. Add res\winhttp_x64.dll or res\winhttp.dll (see Unity Doorstop releases)."
    }

    $x86path = Join-Path $Root "res\winhttp_x86.dll"
    if (-not (Test-Path $x86path)) {
        throw @"
x86 Doorstop proxy not found: $x86path

Download the x86 winhttp.dll from Unity Doorstop for Il2Cpp and save it as res\winhttp_x86.dll
"@
    }
    return $x86path
}

function Invoke-LizardPlatformArtifacts {
    param(
        [Parameter(Mandatory)][ValidateSet("x64", "x86")][string]$SolutionPlatform,
        [Parameter(Mandatory)][string]$NativeIntermediateFolder,
        [Parameter(Mandatory)][string]$OutReleaseDir,
        [Parameter(Mandatory)][string]$Root,
        [Parameter(Mandatory)][string]$Configuration,
        [Parameter(Mandatory)][string]$SlPath,
        [Parameter(Mandatory)][string]$MsbuildExe,
        [Parameter(Mandatory)][hashtable]$CoreClrInfo,
        [Parameter(Mandatory)][string]$ManagedDll,
        [Parameter(Mandatory)][string]$ManagedMonoDll,
        [Parameter(Mandatory)][string]$DoorstopCfgTemplate,
        [Parameter(Mandatory)][string]$DoorstopMonoCfgTemplate,
        [Parameter(Mandatory)][string]$WinHttpSrc
    )

    Write-Host "==> Building Lizard (native) [$Configuration|$SolutionPlatform]"
    & $MsbuildExe $SlPath /t:Lizard /p:Configuration=$Configuration /p:Platform=$SolutionPlatform
    if ($LASTEXITCODE -ne 0) {
        throw "Lizard build failed ($SolutionPlatform) with exit code $LASTEXITCODE"
    }

    Write-Host "==> Building LizardMetadataBridge (native) [$Configuration|$SolutionPlatform]"
    & $MsbuildExe $SlPath /t:LizardMetadataBridge /p:Configuration=$Configuration /p:Platform=$SolutionPlatform
    if ($LASTEXITCODE -ne 0) {
        throw "LizardMetadataBridge build failed ($SolutionPlatform) with exit code $LASTEXITCODE"
    }

    $nativeDll = Join-Path $Root "$NativeIntermediateFolder\$Configuration\Lizard.dll"
    if (-not (Test-Path $nativeDll)) {
        throw "Native output not found: $nativeDll"
    }

    $bridgeDll = Join-Path $Root "$NativeIntermediateFolder\$Configuration\LizardMetadataBridge.dll"
    if (-not (Test-Path $bridgeDll)) {
        throw "LizardMetadataBridge output not found: $bridgeDll"
    }

    New-Item -ItemType Directory -Path $OutReleaseDir -Force | Out-Null
    Copy-Item $nativeDll -Destination (Join-Path $OutReleaseDir "Lizard.dll") -Force
    Copy-Item $bridgeDll -Destination (Join-Path $OutReleaseDir "LizardMetadataBridge.dll") -Force
    Copy-Item $ManagedDll -Destination (Join-Path $OutReleaseDir "Doorstop.dll") -Force
    Copy-Item $ManagedMonoDll -Destination (Join-Path $OutReleaseDir "Doorstop.Mono.dll") -Force
    Copy-Item $DoorstopCfgTemplate -Destination (Join-Path $OutReleaseDir "doorstop_config.ini") -Force
    Copy-Item $DoorstopMonoCfgTemplate -Destination (Join-Path $OutReleaseDir "doorstop_config.mono.ini") -Force

    Copy-Item $WinHttpSrc -Destination (Join-Path $OutReleaseDir "winhttp.dll") -Force
    Write-Host "==> Copied winhttp.dll from: $WinHttpSrc"

    $releaseCfg = Join-Path $OutReleaseDir "doorstop_config.ini"
    Update-Il2CppConfig -ConfigPath $releaseCfg -NewCoreClrPath $CoreClrInfo.CoreClrPath -NewCorlibDir $CoreClrInfo.CorlibDir
    Write-Host "==> Updated [Il2Cpp] coreclr_path / corlib_dir for ${SolutionPlatform}: $($CoreClrInfo.CoreClrPath)"
}

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$slnPath = Join-Path $root "Lizard.sln"
$bootstrapProj = Join-Path $root "Core\DoorstopBootstrap\DoorstopBootstrap.csproj"
$injectProj = Join-Path $root "Tools\LizardInject\LizardInject.csproj"
$doorstopCfg = Join-Path $root "Core\DoorstopBootstrap\doorstop_config.ini"
$doorstopMonoCfg = Join-Path $root "Core\DoorstopBootstrap\doorstop_config.mono.ini"

if (-not (Test-Path $slnPath)) {
    throw "Solution not found: $slnPath"
}
if (-not (Test-Path $bootstrapProj)) {
    throw "Bootstrap project not found: $bootstrapProj"
}
if (-not (Test-Path $injectProj)) {
    throw "LizardInject project not found: $injectProj"
}
if (-not (Test-Path $doorstopCfg)) {
    throw "Doorstop config not found: $doorstopCfg"
}
if (-not (Test-Path $doorstopMonoCfg)) {
    throw "Doorstop Mono config not found: $doorstopMonoCfg"
}

$msbuild = Resolve-MSBuild

Write-Host "==> Building DoorstopBootstrap (managed, AnyCPU) [$Configuration]"
dotnet build $bootstrapProj -c $Configuration
if ($LASTEXITCODE -ne 0) {
    throw "DoorstopBootstrap build failed with exit code $LASTEXITCODE"
}

$managedDll = Join-Path $root "Core\DoorstopBootstrap\bin\$Configuration\net10.0\Doorstop.dll"
$managedMonoDll = Join-Path $root "Core\DoorstopBootstrap\bin\$Configuration\netstandard2.0\Doorstop.dll"
if (-not (Test-Path $managedDll)) {
    throw "Managed output not found: $managedDll"
}
if (-not (Test-Path $managedMonoDll)) {
    throw "Managed Mono (netstandard2.0) output not found: $managedMonoDll"
}

$targets = @()
switch ($Platform) {
    "x64" { $targets = @("x64") }
    "x86" { $targets = @("x86") }
    "Both" { $targets = @("x64", "x86") }
}

foreach ($t in $targets) {
    if ($t -eq "x64") {
        $core = Resolve-CoreClr64 -OverridePath $CoreClrPath -OverrideDir $CorlibDir
        $wh = Resolve-WinHttpPath -Arch "x64" -Root $root
        $outDir = Join-Path $root "Release\x64"
        Invoke-LizardPlatformArtifacts `
            -SolutionPlatform "x64" `
            -NativeIntermediateFolder "x64" `
            -OutReleaseDir $outDir `
            -Root $root `
            -Configuration $Configuration `
            -SlPath $slnPath `
            -MsbuildExe $msbuild `
            -CoreClrInfo $core `
            -ManagedDll $managedDll `
            -ManagedMonoDll $managedMonoDll `
            -DoorstopCfgTemplate $doorstopCfg `
            -DoorstopMonoCfgTemplate $doorstopMonoCfg `
            -WinHttpSrc $wh
        Write-Host "==> Publishing LizardInject [win-x64] -> $outDir"
        dotnet publish $injectProj -c $Configuration -r win-x64 -o $outDir --no-self-contained
        if ($LASTEXITCODE -ne 0) {
            throw "LizardInject publish failed (win-x64) with exit code $LASTEXITCODE"
        }
        Write-Host "==> x64 artifacts: $outDir"
    } else {
        $core86 = Resolve-CoreClr86 -OverridePath $CoreClrPathX86 -OverrideDir $CorlibDirX86
        $wh86 = Resolve-WinHttpPath -Arch "x86" -Root $root
        $outDir86 = Join-Path $root "Release\x86"
        Invoke-LizardPlatformArtifacts `
            -SolutionPlatform "x86" `
            -NativeIntermediateFolder "Win32" `
            -OutReleaseDir $outDir86 `
            -Root $root `
            -Configuration $Configuration `
            -SlPath $slnPath `
            -MsbuildExe $msbuild `
            -CoreClrInfo $core86 `
            -ManagedDll $managedDll `
            -ManagedMonoDll $managedMonoDll `
            -DoorstopCfgTemplate $doorstopCfg `
            -DoorstopMonoCfgTemplate $doorstopMonoCfg `
            -WinHttpSrc $wh86
        Write-Host "==> Publishing LizardInject [win-x86] -> $outDir86"
        dotnet publish $injectProj -c $Configuration -r win-x86 -o $outDir86 --no-self-contained
        if ($LASTEXITCODE -ne 0) {
            throw "LizardInject publish failed (win-x86) with exit code $LASTEXITCODE"
        }
        Write-Host "==> x86 artifacts: $outDir86"
    }
}

$launcherProj = Join-Path $root "GUI\LizardLauncher.csproj"
if (-not (Test-Path $launcherProj)) {
    throw "LizardLauncher project not found: $launcherProj"
}

$launcherOut = Join-Path $root "Release"
Write-Host "==> Publishing LizardLauncher [$Configuration] -> $launcherOut"
dotnet publish $launcherProj -c $Configuration -o $launcherOut
if ($LASTEXITCODE -ne 0) {
    throw "LizardLauncher publish failed with exit code $LASTEXITCODE"
}
Write-Host "==> Launcher: $(Join-Path $launcherOut 'LizardW2Hack.exe')"

Remove-LizardBuildArtifacts -Root $root

Write-Host "==> Build completed successfully."

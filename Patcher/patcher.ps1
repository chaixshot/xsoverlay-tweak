$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Windows.Forms

# --- Logging & Utility Helpers ---
$esc = [char]27
$cReset = "$esc[0m"
$cCyan = "$esc[36m"
$cYellow = "$esc[33m"
$cBrightAmber = "$esc[38;5;208m"
$cGreen = "$esc[32m"
$cMagenta = "$esc[35m"
$cRed = "$esc[31m"
$cGray = "$esc[90m"

function Write-Log([string]$message, [string]$type, [string]$foregroundColor) {
    if (-not [string]::IsNullOrWhiteSpace($foregroundColor)) {
        [Console]::ForegroundColor = [System.ConsoleColor]::$foregroundColor
    }

    if ($message -match '\[(INFO|WARN|WARNING|ERROR|SUCCESS)\]') {
        $extracted = $Matches[1].ToUpper()
        $type = switch ($extracted) {
            "INFO" { "Info" }
            "WARN" { "Warning" }
            "WARNING" { "Warning" }
            "ERROR" { "Error" }
            "SUCCESS" { "Success" }
            Default { $extracted }
        }
    }

    $message = $message -replace '(?m)^\s*\d{2}:\d{2}:\d{2}\.\d{3}\s*', '' -replace '\[(INFO|WARN|WARNING|ERROR|SUCCESS)\]\s*', ''

    if ($type -in $null, "") {
        [Console]::Write("`n $message")
    }
    else {
        $Color = switch ($type) {
            "Success" {
                $cGreen
            }
            "Warning" {
                $cYellow
            }
            "Error" {
                $cRed
            }
            "Action" {
                $cMagenta
            }
            "Interactive" {
                $type = ">> $type <<"
                $cBrightAmber
            }
            Default {
                $cGray
            }
        }

        [Console]::Write("`n ${Color}[$type] ${cReset}$message")
    }

    [Console]::ResetColor()
}

function Test-CommandExists([string]$Command) {
    return [bool](Get-Command $Command -ErrorAction SilentlyContinue)
}

function Wait-Continue([string]$action = "continue...") {
    Write-Log $action "Info"
    Read-Host | Out-Null
}

function Resolve-XSOverlayTargetDir([string]$SelectedPath) {
    if ([string]::IsNullOrWhiteSpace($SelectedPath) -or !(Test-Path $SelectedPath)) {
        return $null
    }

    # Case 1: User selected the XSOverlay root folder (e.g. ...\XSOverlay_Beta)
    $appCoreSubpath = Join-Path $SelectedPath "Modules\ApplicationCore"
    if (Test-Path $appCoreSubpath) {
        return $appCoreSubpath
    }

    # Case 2: User selected ...\Modules\ApplicationCore directly
    $leaf = Split-Path -Leaf $SelectedPath
    $parent = Split-Path -Parent $SelectedPath
    $parentLeaf = if ($parent) { Split-Path -Leaf $parent } else { "" }
    if ($leaf -ieq "ApplicationCore" -and $parentLeaf -ieq "Modules") {
        if ((Test-Path (Join-Path $SelectedPath "XSOverlay.App.dll")) -or (Test-Path (Join-Path $SelectedPath "XSOverlay.App.Original.dll"))) {
            return $SelectedPath
        }
    }

    return $null
}

function Get-XSOverlayInstallPathFromRegistry {
    $appId = "1173510" # XSOverlay Steam AppID
    $candidates = New-Object System.Collections.Generic.List[string]

    # Check Steam uninstall entries (32-bit and 64-bit views)
    $uninstallKeys = @(
        "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App $appId",
        "HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Steam App $appId"
    )
    foreach ($keyPath in $uninstallKeys) {
        if (Test-Path $keyPath) {
            $props = Get-ItemProperty -Path $keyPath -ErrorAction SilentlyContinue
            if ($props -and -not [string]::IsNullOrWhiteSpace($props.InstallLocation)) {
                $candidates.Add($props.InstallLocation.Trim())
            }
        }
    }

    # Check Steam client registry + libraryfolders.vdf + appmanifest_1173510.acf
    $steamKeys = @(
        @{ Path = "HKLM:\SOFTWARE\WOW6432Node\Valve\Steam"; Name = "InstallPath" },
        @{ Path = "HKLM:\SOFTWARE\Valve\Steam"; Name = "InstallPath" },
        @{ Path = "HKCU:\Software\Valve\Steam"; Name = "SteamPath" },
        @{ Path = "HKCU:\Software\Valve\Steam"; Name = "InstallPath" }
    )

    $steamRoot = $null
    foreach ($entry in $steamKeys) {
        if (Test-Path $entry.Path) {
            $val = (Get-ItemProperty -Path $entry.Path -Name $entry.Name -ErrorAction SilentlyContinue).$($entry.Name)
            if (-not [string]::IsNullOrWhiteSpace($val) -and (Test-Path $val)) {
                $steamRoot = ($val -replace '/', '\').Trim()
                break
            }
        }
    }

    if ($steamRoot) {
        $libraryPaths = New-Object System.Collections.Generic.List[string]
        $libraryPaths.Add($steamRoot)

        $vdfPath = Join-Path $steamRoot "steamapps\libraryfolders.vdf"
        if (Test-Path $vdfPath) {
            $vdfLines = Get-Content -Path $vdfPath -ErrorAction SilentlyContinue
            foreach ($line in $vdfLines) {
                if ($line -match '^\s*"path"\s+"([^"]+)"') {
                    $libPath = ($Matches[1] -replace '\\\\', '\').Trim()
                    if (-not [string]::IsNullOrWhiteSpace($libPath) -and (Test-Path $libPath)) {
                        $libraryPaths.Add($libPath)
                    }
                }
            }
        }

        foreach ($lib in ($libraryPaths | Select-Object -Unique)) {
            $manifestPath = Join-Path $lib "steamapps\appmanifest_$appId.acf"
            if (Test-Path $manifestPath) {
                $manifestContent = Get-Content -Path $manifestPath -Raw -ErrorAction SilentlyContinue
                if ($manifestContent -match '"installdir"\s+"([^"]+)"') {
                    $installDirName = ($Matches[1] -replace '\\\\', '\').Trim()
                    $fullInstallPath = Join-Path $lib "steamapps\common\$installDirName"
                    $candidates.Add($fullInstallPath)
                }
            }

            # Also check common folder names directly in case manifest is missing
            foreach ($folderName in @("XSOverlay_Beta", "XSOverlay")) {
                $directPath = Join-Path $lib "steamapps\common\$folderName"
                if (Test-Path $directPath) {
                    $candidates.Add($directPath)
                }
            }
        }
    }

    foreach ($candidate in ($candidates | Select-Object -Unique)) {
        if (-not [string]::IsNullOrWhiteSpace($candidate) -and (Test-Path $candidate)) {
            return $candidate
        }
    }

    return $null
}

# --- Patcher Script ---
$patcherDir = $PSScriptRoot
$repoDir = Split-Path -Parent $patcherDir

if (-not (Test-CommandExists "dotnet")) {
    throw "Required command 'dotnet' was not found in PATH."
}

$defaultRoot = "D:\Steam\steamapps\common\XSOverlay_Beta"
$detectedRoot = Get-XSOverlayInstallPathFromRegistry
$targetDir = $null

if ($detectedRoot) {
    $resolvedDetected = Resolve-XSOverlayTargetDir $detectedRoot
    if ($null -ne $resolvedDetected) {
        $targetDir = $resolvedDetected
        Write-Log "Auto-detected XSOverlay from registry: ${cCyan}${detectedRoot}${cReset}" "Success"
        Write-Log "Resolved target directory: ${cCyan}${targetDir}${cReset}" "Info"
    }
}

$initialDir = if ($detectedRoot -and (Test-Path $detectedRoot)) {
    $detectedRoot
}
elseif (Test-Path $defaultRoot) {
    $defaultRoot
}
else {
    "C:\"
}

if ($null -eq $targetDir) {
    if ($detectedRoot) {
        Write-Log "Found XSOverlay path in registry ('$detectedRoot'), but it does not contain a valid ApplicationCore module yet." "Warning"
    }
    else {
        Write-Log "Could not auto-detect XSOverlay installation from registry." "Warning"
    }
    $confirmation = "Please select the XSOverlay folder (e.g. ${cCyan}${defaultRoot}${cReset})."
    Write-Log $confirmation "Interactive"
    Wait-Continue "Press [${cYellow}Enter${cReset}] to open the folder picker..."

    while ($null -eq $targetDir) {
        $dialog = New-Object System.Windows.Forms.FolderBrowserDialog
        $dialog.Description = $confirmation
        $dialog.ShowNewFolderButton = $true
        $dialog.SelectedPath = $initialDir

        try {
            if ($dialog.ShowDialog() -ne [System.Windows.Forms.DialogResult]::OK) {
                throw "Folder selection cancelled."
            }
            $selectedRoot = $dialog.SelectedPath
        }
        finally {
            $dialog.Dispose()
        }

        $resolved = Resolve-XSOverlayTargetDir $selectedRoot
        if ($null -ne $resolved) {
            $targetDir = $resolved
            Write-Log "Selected target directory: $targetDir" "Success"
        }
        else {
            $initialDir = if (Test-Path $selectedRoot) { $selectedRoot } else { $initialDir }
            Write-Log "Invalid XSOverlay folder: '$selectedRoot' (missing Modules\ApplicationCore)." "Error"
            Wait-Continue "select the XSOverlay folder again..."
        }
    }
}

$modsTargetDir = Join-Path $targetDir "mods"
if (!(Test-Path $modsTargetDir)) {
    New-Item -ItemType Directory -Force -Path $modsTargetDir | Out-Null
    Write-Log "Created mods directory: $modsTargetDir" "Info"
}



Write-Log "Stopping running XSOverlay and Vuplex WebView processes..." "Action"
Get-Process *XSOverlay* -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Get-Process "Vuplex WebView" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 1

$remaining = Get-Process *XSOverlay* -ErrorAction SilentlyContinue
if ($remaining) {
    $names = ($remaining | ForEach-Object { "$($_.ProcessName)($($_.Id))" }) -join ", "
    throw "XSOverlay processes are still running and could not be stopped (possibly elevated): $names. Close XSOverlay or run patcher.ps1 as Administrator."
}

# XSOverlay is published trimmed (PublishTrimmed=true), which strips BCL types/methods
# required by Harmony-Fat 3.0.0.0-rc.8 (e.g. Environment.Version, AssemblyLoadContext,
# System.Reflection.Emit). Sync untrimmed .NET 10 runtime DLLs if a trimmed CoreLib is detected.
$dotnetShared = Join-Path $env:ProgramFiles "dotnet\shared"
$netCoreBase = Join-Path $dotnetShared "Microsoft.NETCore.App"
$aspNetBase = Join-Path $dotnetShared "Microsoft.AspNetCore.App"
$netCoreVerDir = Get-ChildItem $netCoreBase -Directory -Filter "10.0.*" -ErrorAction SilentlyContinue |
    Sort-Object { [version]($_.Name -replace '-.*$', '') } -Descending |
    Select-Object -First 1

if (-not $netCoreVerDir) {
    throw "Untrimmed .NET 10 runtime not found under $netCoreBase"
}

$targetCoreLib = Join-Path $targetDir "System.Private.CoreLib.dll"
$targetEmit = Join-Path $targetDir "System.Reflection.Emit.dll"
$needsUntrimmedRuntime = (!(Test-Path $targetEmit)) -or (!(Test-Path $targetCoreLib)) -or ((Get-Item $targetCoreLib).Length -lt 10MB)

if ($needsUntrimmedRuntime) {
    Write-Log "Replacing trimmed .NET 10 runtime DLLs in $targetDir with untrimmed $($netCoreVerDir.Name)..." "Warning"
    Copy-Item (Join-Path $netCoreVerDir.FullName "*.dll") $targetDir -Force

    $aspNetVerDir = Join-Path $aspNetBase $netCoreVerDir.Name
    if (!(Test-Path $aspNetVerDir)) {
        $aspNetFallback = Get-ChildItem $aspNetBase -Directory -Filter "10.0.*" -ErrorAction SilentlyContinue |
            Sort-Object { [version]($_.Name -replace '-.*$', '') } -Descending |
            Select-Object -First 1
        if ($aspNetFallback) {
            $aspNetVerDir = $aspNetFallback.FullName
        }
    }
    if ($aspNetVerDir -and (Test-Path $aspNetVerDir)) {
        Copy-Item (Join-Path $aspNetVerDir "*.dll") $targetDir -Force
    }
}



# Build XSOverlayPatcher from patcher.cs
$projDir = Join-Path $patcherDir "XSOverlayPatcher"
if (Test-Path $projDir) { Remove-Item $projDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $projDir | Out-Null

$csprojContent = @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>disable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
'@
Set-Content -Path (Join-Path $projDir "XSOverlayPatcher.csproj") -Value $csprojContent -Encoding UTF8
Copy-Item (Join-Path $patcherDir "patcher.cs") (Join-Path $projDir "Program.cs") -Force

Push-Location $projDir
try {
    Write-Log "Publishing XSOverlayPatcher..." "Info"
    dotnet publish -c Release --self-contained false
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed for XSOverlayPatcher with exit code $LASTEXITCODE"
    }
}
finally {
    Pop-Location
}

$pubDir = Join-Path $projDir "bin\Release\net10.0\publish"
if (!(Test-Path (Join-Path $pubDir "XSOverlayPatcher.dll"))) {
    $pubDir = Join-Path $projDir "bin\Release\net10.0"
}

$dllPath = Join-Path $pubDir "XSOverlayPatcher.dll"
if (!(Test-Path $dllPath)) {
    throw "Patcher build output not found at $pubDir."
}

# Back up original XSOverlay.App.dll only if it is not already our patcher
$origApp = Join-Path $targetDir "XSOverlay.App.Original.dll"
$currApp = Join-Path $targetDir "XSOverlay.App.dll"
if (Test-Path $currApp) {
    $currAsmName = [System.Reflection.AssemblyName]::GetAssemblyName($currApp).Name
    if ($currAsmName -ne "XSOverlayPatcher") {
        Copy-Item $currApp $origApp -Force
        Write-Log "Backed up original XSOverlay.App.dll -> XSOverlay.App.Original.dll" "Info"
    }
}
if (!(Test-Path $origApp)) {
    throw "Original XSOverlay.App.Original.dll not found at $origApp"
}

Copy-Item $dllPath $currApp -Force

Write-Log "Built and applied XSOverlay patcher" "Success"
Wait-Continue "Press [${cYellow}Enter${cReset}] to close..."

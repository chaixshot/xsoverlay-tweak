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

    $message = $message -replace '(?m)^\s*\d{2}:\d{2}:\d{2}\.\d{3}\s*', '' -replace '\[(INFO|WARN|WARNING|ERROR|SUCCESS)\]', ''

    if ($type -in $null, "") {
        [Console]::Write("`n $message")
    }
    else {
        $Color = switch ($type) {
            "Success" { $cGreen }
            "Warning" { $cYellow }
            "Error" { $cRed }
            "Action" { $cMagenta }
            "Interactive" {
                $type = ">> $type <<"
                $cBrightAmber
            }
            Default { $cGray }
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

            # Also check common folder names directly
            foreach ($folderName in @("XSOverlay_Beta", "XSOverlay")) {
                $directPath = Join-Path $lib "steamapps\common\$folderName"
                if (Test-Path $directPath) {
                    $candidates.Add($directPath)
                }
            }
        }
    }

    # Default common paths check fallback
    $defaultPaths = @(
        "D:\Steam\steamapps\common\XSOverlay_Beta",
        "C:\Program Files (x86)\Steam\steamapps\common\XSOverlay_Beta",
        "C:\Steam\steamapps\common\XSOverlay_Beta",
        "E:\Steam\steamapps\common\XSOverlay_Beta"
    )
    foreach ($dp in $defaultPaths) {
        if (Test-Path $dp) { $candidates.Add($dp) }
    }

    foreach ($candidate in ($candidates | Select-Object -Unique)) {
        if (-not [string]::IsNullOrWhiteSpace($candidate) -and (Test-Path $candidate)) {
            return $candidate
        }
    }

    return $null
}

# --- Auto-Patcher Execution ---
$scriptDir = $PSScriptRoot
Write-Log "Starting XSOverlay Auto-Patcher..." "Info"

# Step 1: Auto-detect XSOverlay
$detectedRoot = Get-XSOverlayInstallPathFromRegistry
$targetDir = $null

if ($detectedRoot) {
    $targetDir = Resolve-XSOverlayTargetDir $detectedRoot
    if ($targetDir) {
        Write-Log "Auto-detected XSOverlay installation: ${cCyan}${detectedRoot}${cReset}" "Success"
        Write-Log "Resolved target directory: ${cCyan}${targetDir}${cReset}" "Info"
    }
}

if ($null -eq $targetDir) {
    Write-Log "Could not automatically detect XSOverlay installation." "Warning"
    $confirmation = "Please select the XSOverlay folder (e.g. D:\Steam\steamapps\common\XSOverlay_Beta)."
    Write-Log $confirmation "Interactive"
    Wait-Continue "Press [${cYellow}Enter${cReset}] to open the folder picker..."

    while ($null -eq $targetDir) {
        $dialog = New-Object System.Windows.Forms.FolderBrowserDialog
        $dialog.Description = $confirmation
        $dialog.ShowNewFolderButton = $true

        try {
            if ($dialog.ShowDialog() -ne [System.Windows.Forms.DialogResult]::OK) {
                throw "Folder selection cancelled."
            }
            $selectedRoot = $dialog.SelectedPath
        }
        finally {
            $dialog.Dispose()
        }

        $targetDir = Resolve-XSOverlayTargetDir $selectedRoot
        if ($null -ne $targetDir) {
            Write-Log "Selected target directory: ${cCyan}${targetDir}${cReset}" "Success"
        }
        else {
            Write-Log "Invalid XSOverlay folder: '$selectedRoot' (missing Modules\ApplicationCore)." "Error"
            Wait-Continue "select the XSOverlay folder again..."
        }
    }
}

# Step 2: Deploy to XSOverlay_Beta\Modules\ApplicationCore\mods
$modsTargetDir = Join-Path $targetDir "mods"
if (!(Test-Path $modsTargetDir)) {
    New-Item -ItemType Directory -Force -Path $modsTargetDir | Out-Null
    Write-Log "Created mods directory: $modsTargetDir" "Info"
}

# Locate xsoverlay_tweak.dll
$tweakDllPaths = @(
    (Join-Path $scriptDir "mods\xsoverlay_tweak.dll"),
    (Join-Path $scriptDir "xsoverlay_tweak.dll"),
    (Join-Path $scriptDir "..\bin\Release\net10.0\xsoverlay_tweak.dll"),
    (Join-Path $scriptDir "..\bin\Debug\net10.0\xsoverlay_tweak.dll")
)

$sourceTweakDll = $null
foreach ($path in $tweakDllPaths) {
    if (Test-Path $path) {
        $sourceTweakDll = $path
        break
    }
}

if ($sourceTweakDll) {
    Copy-Item $sourceTweakDll (Join-Path $modsTargetDir "xsoverlay_tweak.dll") -Force
    Write-Log "Deployed xsoverlay_tweak.dll -> $modsTargetDir" "Success"

    # Copy 0Harmony.dll if present
    $harmonySource = Join-Path (Split-Path $sourceTweakDll -Parent) "0Harmony.dll"
    if (Test-Path $harmonySource) {
        Copy-Item $harmonySource (Join-Path $modsTargetDir "0Harmony.dll") -Force
    }
} else {
    Write-Log "Warning: xsoverlay_tweak.dll not found in patcher package." "Warning"
}

# Step 3: Stop running XSOverlay processes and replace XSOverlay.App.dll
Write-Log "Stopping running XSOverlay processes..." "Action"
Get-Process *XSOverlay* -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Get-Process "Vuplex WebView" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 1

# Locate patcher executable/dll
$patcherDllPaths = @(
    (Join-Path $scriptDir "XSOverlay.App.dll"),
    (Join-Path $scriptDir "XSOverlayPatcher.dll"),
    (Join-Path $scriptDir "..\Patcher\XSOverlayPatcher\bin\Release\net10.0\publish\XSOverlayPatcher.dll"),
    (Join-Path $scriptDir "..\Patcher\XSOverlayPatcher\bin\Release\net10.0\XSOverlayPatcher.dll")
)

$sourcePatcherDll = $null
foreach ($path in $patcherDllPaths) {
    if (Test-Path $path) {
        $sourcePatcherDll = $path
        break
    }
}

# If patcher DLL is not prebuilt and dotnet SDK is installed, build it
if (!$sourcePatcherDll -and (Test-CommandExists "dotnet")) {
    $patcherCsPath = Join-Path $scriptDir "patcher.cs"
    if (!(Test-Path $patcherCsPath)) {
        $patcherCsPath = Join-Path $scriptDir "..\Patcher\patcher.cs"
    }

    if (Test-Path $patcherCsPath) {
        $projDir = Join-Path $scriptDir "XSOverlayPatcher"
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
        Copy-Item $patcherCsPath (Join-Path $projDir "Program.cs") -Force

        Push-Location $projDir
        try {
            Write-Log "Publishing XSOverlayPatcher..." "Info"
            dotnet publish -c Release --self-contained false
            if ($LASTEXITCODE -eq 0) {
                $sourcePatcherDll = Join-Path $projDir "bin\Release\net10.0\publish\XSOverlayPatcher.dll"
                if (!(Test-Path $sourcePatcherDll)) {
                    $sourcePatcherDll = Join-Path $projDir "bin\Release\net10.0\XSOverlayPatcher.dll"
                }
            }
        }
        finally {
            Pop-Location
        }
    }
}

if (!$sourcePatcherDll -or !(Test-Path $sourcePatcherDll)) {
    throw "Patcher binary (XSOverlay.App.dll / XSOverlayPatcher.dll) not found."
}

# Copy untrimmed .NET 10 runtime DLLs if needed
$targetCoreLib = Join-Path $targetDir "System.Private.CoreLib.dll"
$targetEmit = Join-Path $targetDir "System.Reflection.Emit.dll"
$needsUntrimmedRuntime = (!(Test-Path $targetEmit)) -or (!(Test-Path $targetCoreLib))

if ($needsUntrimmedRuntime) {
    $dotnetShared = Join-Path $env:ProgramFiles "dotnet\shared"
    $netCoreBase = Join-Path $dotnetShared "Microsoft.NETCore.App"
    if (Test-Path $netCoreBase) {
        $netCoreVerDir = Get-ChildItem $netCoreBase -Directory -Filter "10.0.*" -ErrorAction SilentlyContinue |
            Sort-Object { [version]($_.Name -replace '-.*$', '') } -Descending |
            Select-Object -First 1

        if ($netCoreVerDir) {
            Write-Log "Copying untrimmed .NET 10 runtime DLLs to $targetDir..." "Info"
            Copy-Item (Join-Path $netCoreVerDir.FullName "*.dll") $targetDir -Force
        }
    }
}

# Backup original XSOverlay.App.dll
$origApp = Join-Path $targetDir "XSOverlay.App.Original.dll"
$currApp = Join-Path $targetDir "XSOverlay.App.dll"

if (Test-Path $currApp) {
    try {
        $currAsmName = [System.Reflection.AssemblyName]::GetAssemblyName($currApp).Name
        if ($currAsmName -ne "XSOverlayPatcher") {
            Copy-Item $currApp $origApp -Force
            Write-Log "Backed up original XSOverlay.App.dll -> XSOverlay.App.Original.dll" "Info"
        }
    }
    catch {
        if (!(Test-Path $origApp)) {
            Copy-Item $currApp $origApp -Force
            Write-Log "Backed up original XSOverlay.App.dll -> XSOverlay.App.Original.dll" "Info"
        }
    }
}

# Replace XSOverlay.App.dll
Copy-Item $sourcePatcherDll $currApp -Force
Write-Log "Successfully replaced XSOverlay.App.dll with patcher binary." "Success"

Write-Log "XSOverlay Auto-Patcher completed successfully!" "Success"
Wait-Continue "Press [${cYellow}Enter${cReset}] to exit..."

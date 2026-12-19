@echo off
setlocal

echo ==========================================
echo Setting up Git Submodules
echo ==========================================

echo [1/3] Updating root repository submodules...
git submodule update --init --recursive
if errorlevel 1 (
    echo [ERROR] Failed to update root submodules.
    pause
    exit /b 1
)

echo.
echo [2/3] Updating plugin-loader to latest origin/main...
if exist "%~dp0third-party\xsoverlay-plugin-loader" (
    cd /d "%~dp0third-party\xsoverlay-plugin-loader"
    git fetch origin main
    if errorlevel 1 (
        echo [ERROR] Failed to fetch origin/main for plugin-loader.
        cd /d "%~dp0"
        pause
        exit /b 1
    )
    git switch main
    git reset --hard origin/main
    if errorlevel 1 (
        echo [ERROR] Failed to reset plugin-loader to origin/main.
        cd /d "%~dp0"
        pause
        exit /b 1
    )
    echo.
    echo [3/3] Updating plugin-loader repository submodules...
    git submodule update --init --recursive
    if errorlevel 1 (
        echo [ERROR] Failed to update third-party\xsoverlay-plugin-loader submodules.
        cd /d "%~dp0"
        pause
        exit /b 1
    )
    cd /d "%~dp0"
) else (
    echo [WARNING] third-party\xsoverlay-plugin-loader directory not found. Skipping update.
)

echo.
echo ==========================================
echo Setup completed successfully!
echo ==========================================
pause

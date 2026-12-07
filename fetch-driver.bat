@echo off
chcp 65001 >nul
setlocal EnableDelayedExpansion
title 触控板手势控制台 - 驱动下载

:: ============================================================
::  从官方 Release 下载 mac-precision-touchpad 驱动
::  驱动不随本仓库分发（第三方版权），安装前需联网获取一次
:: ============================================================

cd /d "%~dp0"
set "ROOT=%~dp0"
set "PKGDIR=%ROOT%driver_pkg"
set "ZIP=%PKGDIR%\Drivers-amd64-ReleaseMSSigned.zip"
set "EXTRACT=%PKGDIR%\extracted"
set "INF=%EXTRACT%\drivers\amd64\AmtPtpDevice.inf"
set "URL=https://github.com/imbushuo/mac-precision-touchpad/releases/download/2105-3979/Drivers-amd64-ReleaseMSSigned.zip"

echo.
echo ╔══════════════════════════════════════════════════════════╗
echo ║        下载 mac-precision-touchpad 驱动                  ║
echo ║        来源: github.com/imbushuo/mac-precision-touchpad  ║
echo ╚══════════════════════════════════════════════════════════╝
echo.

:: ---------- 已存在则跳过 ----------
if exist "%INF%" (
    echo [跳过] 驱动已存在: %INF%
    echo.
    exit /b 0
)

echo [1/3] 创建目录...
if not exist "%PKGDIR%" mkdir "%PKGDIR%"

echo [2/3] 下载驱动包...
echo       %URL%
echo.
:: 优先用 curl（Win10 1803+ 自带），失败再退回 PowerShell
curl.exe -L --fail --retry 3 -o "%ZIP%" "%URL%"
if %errorlevel% neq 0 (
    echo       curl 失败，改用 PowerShell 下载...
    powershell -NoProfile -ExecutionPolicy Bypass -Command ^
      "$ProgressPreference='SilentlyContinue'; Invoke-WebRequest -Uri '%URL%' -OutFile '%ZIP%' -UseBasicParsing"
    if %errorlevel% neq 0 (
        echo.
        echo [错误] 下载失败。请检查网络，或手动下载后放到:
        echo        %ZIP%
        echo.
        echo        手动下载地址:
        echo        %URL%
        echo.
        pause
        exit /b 1
    )
)

if not exist "%ZIP%" (
    echo [错误] 下载的文件不存在。
    pause
    exit /b 1
)
echo       下载完成。

echo [3/3] 解压...
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "Expand-Archive -Path '%ZIP%' -DestinationPath '%EXTRACT%' -Force"
if %errorlevel% neq 0 (
    echo [错误] 解压失败。
    pause
    exit /b 1
)

if not exist "%INF%" (
    echo [错误] 解压后找不到 %INF%
    echo        请检查压缩包结构是否为 drivers\amd64\AmtPtpDevice.inf
    pause
    exit /b 1
)

echo.
echo ╔══════════════════════════════════════════════════════════╗
echo ║                   驱动准备完成                           ║
echo ╚══════════════════════════════════════════════════════════╝
echo.
echo   驱动位置: %INF%
echo   现在可以运行 Install.bat 了。
echo.
exit /b 0

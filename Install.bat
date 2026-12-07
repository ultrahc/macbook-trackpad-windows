@echo off
chcp 65001 >nul
setlocal EnableDelayedExpansion
title 触控板手势控制台 - 安装程序

:: ============================================================
::  一键安装：mac-precision-touchpad 驱动 + 触控板控制台
::  适用: MacBook (SPI 触控板) + Windows 10/11 (含 WinToGo)
:: ============================================================

cd /d "%~dp0"
set "ROOT=%~dp0"
set "APPDIR=%LOCALAPPDATA%\TrackpadConsole"
set "GUI_EXE=%APPDIR%\TrackpadGUI.exe"
set "INF=%ROOT%driver_pkg\extracted\drivers\amd64\AmtPtpDevice.inf"

:: ---------- 0. 自动提权 ----------
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo.
    echo [需要管理员权限] 正在重新启动并请求提权...
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

cls
echo.
echo ╔══════════════════════════════════════════════════════════╗
echo ║        触控板手势控制台  安装程序                        ║
echo ║        MacBook 触控板 → Windows 精确式触控板            ║
echo ╚══════════════════════════════════════════════════════════╝
echo.

:: ---------- 1. 环境检查 ----------
echo [1/6] 检查系统环境...
for /f "tokens=2 delims=[]" %%a in ('ver') do set "WINVER=%%a"
echo       Windows 版本: %WINVER%

:: 驱动不随仓库分发，缺失时自动从官方 Release 下载
if not exist "%INF%" (
    echo.
    echo       未找到本地驱动包，正在自动下载...
    call "%ROOT%fetch-driver.bat"
    if not exist "%INF%" (
        echo.
        echo [错误] 驱动准备失败，无法继续安装。
        echo        请先手动运行 fetch-driver.bat。
        echo.
        pause
        exit /b 1
    )
)
echo       驱动文件: OK

:: ---------- 2. 检测当前状态 ----------
echo.
echo [2/6] 检测触控板状态...
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$d = Get-PnpDevice -PresentOnly -ErrorAction SilentlyContinue | Where-Object { $_.FriendlyName -like '*Precision Touchpad*' }; if ($d) { Write-Host '       已安装精确式触控板驱动' -ForegroundColor Green } else { Write-Host '       未安装精确式触控板驱动' -ForegroundColor Yellow }"

:: ---------- 3. 装驱动 ----------
echo.
echo [3/6] 安装触控板驱动...
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$inf='%INF%'; $r = & pnputil.exe /add-driver $inf /install 2>&1; $r | ForEach-Object { Write-Host ('       ' + $_) }; if ($LASTEXITCODE -eq 0) { Write-Host '       驱动安装完成' -ForegroundColor Green } else { Write-Host '       驱动安装可能未成功' -ForegroundColor Yellow }"

:: ---------- 4. 装 GUI ----------
echo.
echo [4/6] 安装控制台程序...
:: 仓库不含编译产物（59MB），缺失时提示先编译
if not exist "%ROOT%TrackpadGUI\publish\TrackpadGUI.exe" (
    echo.
    echo [错误] 找不到编译好的控制台程序:
    echo        %ROOT%TrackpadGUI\publish\TrackpadGUI.exe
    echo.
    echo        本仓库不包含编译产物，请先自行编译（需要 .NET 10 SDK）:
    echo.
    echo          cd TrackpadGUI
    echo          dotnet publish -c Release -r win-x64 --self-contained true ^
    echo            -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
    echo.
    echo        或直接从本项目 Release 页面下载成品 exe 放到上述位置。
    echo.
    pause
    exit /b 1
)
if not exist "%APPDIR%" mkdir "%APPDIR%"
copy /y "%ROOT%TrackpadGUI\publish\TrackpadGUI.exe" "%GUI_EXE%" >nul
copy /y "%ROOT%assets\trackpad.ico" "%APPDIR%\trackpad.ico" >nul
if exist "%GUI_EXE%" (
    echo       已安装到: %APPDIR%
) else (
    echo       [错误] 程序文件复制失败
    pause
    exit /b 1
)

:: ---------- 5. 快捷方式 + 自启 ----------
echo.
echo [5/6] 创建快捷方式...

:: 桌面快捷方式
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$ws = New-Object -ComObject WScript.Shell; $s = $ws.CreateShortcut([Environment]::GetFolderPath('Desktop') + '\触控板手势控制台.lnk'); $s.TargetPath='%GUI_EXE%'; $s.WorkingDirectory='%APPDIR%'; $s.IconLocation='%APPDIR%\trackpad.ico,0'; $s.Description='MacBook 触控板手势设置'; $s.Save(); Write-Host '       桌面快捷方式: OK' -ForegroundColor Green"

:: 开始菜单
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$ws = New-Object -ComObject WScript.Shell; $dir = [Environment]::GetFolderPath('Programs') + '\触控板手势控制台'; if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir | Out-Null }; $s = $ws.CreateShortcut($dir + '\触控板手势控制台.lnk'); $s.TargetPath='%GUI_EXE%'; $s.WorkingDirectory='%APPDIR%'; $s.IconLocation='%APPDIR%\trackpad.ico,0'; $s.Save(); Write-Host '       开始菜单: OK' -ForegroundColor Green"

:: 开机自启（可选，默认开启）
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$k='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'; Set-ItemProperty -Path $k -Name 'TrackpadConsole' -Value '\"%GUI_EXE%\" --silent' -Type String; Write-Host '       开机自启: OK' -ForegroundColor Green"

:: ---------- 6. 备份与完成 ----------
echo.
echo [6/6] 记录安装信息...
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "Set-Content -Path '%APPDIR%\install-info.txt' -Value ('Installed: ' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + [Environment]::NewLine + 'Source: %ROOT%') -Encoding UTF8; Write-Host '       安装记录: OK'"

echo.
echo ╔══════════════════════════════════════════════════════════╗
echo ║                   安装完成                               ║
echo ╚══════════════════════════════════════════════════════════╝
echo.
echo   ✓ 触控板驱动已安装
echo   ✓ 控制台程序: %APPDIR%
echo   ✓ 桌面 + 开始菜单快捷方式已创建
echo   ✓ 开机自启已启用
echo.
echo ┌──────────────────────────────────────────────────────────┐
echo │  重要: 必须重启电脑，触控板手势才会生效                    │
echo │                                                          │
echo │  重启后:                                                  │
echo │    1. 双击桌面「触控板手势控制台」图标                    │
echo │    2. 点击「应用 macOS 手势」预设                         │
echo │    3. 四指左右滑 = 切换虚拟桌面                           │
echo └──────────────────────────────────────────────────────────┘
echo.
echo   卸载: 运行 Uninstall.bat
echo   回滚驱动: 运行 rollback.bat
echo.

choice /c YN /n /m "现在重启电脑? (Y/N): "
if %errorlevel%==1 (
    echo.
    echo 正在重启...
    shutdown /r /t 5 /c "触控板驱动安装完成，即将重启"
) else (
    echo.
    echo 请稍后手动重启电脑。
    echo.
    echo 按任意键启动控制台...
    pause >nul
    start "" "%GUI_EXE%"
)
exit /b 0

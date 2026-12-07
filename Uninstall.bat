@echo off
chcp 65001 >nul
setlocal EnableDelayedExpansion
title 触控板手势控制台 - 卸载程序

:: ============================================================
::  卸载：控制台程序 + 快捷方式 + 自启
::  注意: 驱动回滚请单独运行 rollback.bat
:: ============================================================

cd /d "%~dp0"
set "APPDIR=%LOCALAPPDATA%\TrackpadConsole"
set "GUI_EXE=%APPDIR%\TrackpadGUI.exe"

:: ---------- 自动提权 ----------
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo.
    echo [需要管理员权限] 正在请求提权...
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

cls
echo.
echo ╔══════════════════════════════════════════════════════════╗
echo ║           触控板手势控制台  卸载程序                      ║
echo ╚══════════════════════════════════════════════════════════╝
echo.
echo   将移除:
echo     - 控制台程序 (%APPDIR%)
echo     - 桌面 / 开始菜单快捷方式
echo     - 开机自启项
echo.
echo   不会移除:
echo     - 触控板驱动 (如需回滚请运行 rollback.bat)
echo     - 已保存的手势配置
echo.

choice /c YN /n /m "确认卸载? (Y/N): "
if %errorlevel% neq 1 (
    echo.
    echo 已取消。
    pause
    exit /b 0
)

echo.
echo [1/4] 结束运行中的进程...
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$p = Get-Process -Name 'TrackpadGUI' -ErrorAction SilentlyContinue; if ($p) { $p | Stop-Process -Force; Write-Host '       进程已结束' } else { Write-Host '       无运行中进程' }"

echo.
echo [2/4] 移除快捷方式...
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$paths = @([Environment]::GetFolderPath('Desktop') + '\触控板手势控制台.lnk', [Environment]::GetFolderPath('Programs') + '\触控板手势控制台'); foreach ($p in $paths) { if (Test-Path $p) { Remove-Item $p -Recurse -Force -ErrorAction SilentlyContinue; Write-Host ('       已删除: ' + $p) } }; Write-Host '       完成'"

echo.
echo [3/4] 移除开机自启...
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$k='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'; if (Get-ItemProperty -Path $k -Name 'TrackpadConsole' -ErrorAction SilentlyContinue) { Remove-ItemProperty -Path $k -Name 'TrackpadConsole' -Force; Write-Host '       自启项已移除' } else { Write-Host '       无自启项' }"

echo.
echo [4/4] 删除程序目录...
if exist "%APPDIR%" (
    powershell -NoProfile -ExecutionPolicy Bypass -Command ^
      "Remove-Item '%APPDIR%' -Recurse -Force -ErrorAction SilentlyContinue; if (Test-Path '%APPDIR%') { Write-Host '       部分文件被占用，重启后自动清理' -ForegroundColor Yellow } else { Write-Host '       已删除' }"
) else (
    echo       目录不存在
)

echo.
echo ╔══════════════════════════════════════════════════════════╗
echo ║                   卸载完成                               ║
echo ╚══════════════════════════════════════════════════════════╝
echo.
echo   触控板驱动仍然保留。
echo   如需回滚到 Boot Camp 官方驱动: 运行 rollback.bat
echo.
pause
exit /b 0

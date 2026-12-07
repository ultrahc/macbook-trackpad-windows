@echo off
chcp 65001 >nul
title 触控板手势控制台 - 驱动回滚

:: ============================================================
::  回滚：把触控板恢复成 Boot Camp 官方驱动
::  实际逻辑在 rollback.ps1，这里只负责提权 + 调用
:: ============================================================

cd /d "%~dp0"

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
echo ║              触控板驱动回滚                              ║
echo ║        恢复到 Boot Camp 官方驱动                         ║
echo ╚══════════════════════════════════════════════════════════╝
echo.
echo   将执行:
echo     1. 停用并移除 AmtPtp 驱动服务
echo     2. 从驱动存储删除 AmtPtp 驱动包
echo     3. 重新安装备份的 Boot Camp 驱动
echo     4. 重启触控板设备节点
echo.
echo   备份位置: %~dp0backup\driver_backup\
echo.

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0rollback.ps1"
set "RC=%errorlevel%"

echo.
if %RC% equ 0 (
    echo 回滚流程执行完毕。请重启电脑。
) else (
    echo 回滚过程出现异常 ^(退出码 %RC%^)。请查看日志:
    echo   %~dp0backup\logs\
)
echo.
pause
exit /b %RC%

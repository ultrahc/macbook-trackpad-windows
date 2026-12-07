# mac-precision-touchpad 一键回滚脚本
# 作用：把触控板恢复成 Boot Camp 官方驱动 (Apple SPI Trackpad 6.1.6700.0)
#
# 用法（管理员 PowerShell）:
#   .\rollback.ps1              # 交互确认后回滚
#   .\rollback.ps1 -Force       # 跳过确认，直接回滚
#   .\rollback.ps1 -CheckOnly   # 只检查当前状态，不做改动
#
# 回滚策略（按优先级自动选择）：
#   1. pnputil 删除 AmtPtp 驱动包 -> 设备自动回落到系统/厂商驱动
#   2. 重新添加备份的 oem3.inf 驱动包
#   3. 重启 HID 设备节点
#   4. 兜底：提示用系统还原点

[CmdletBinding()]
param(
    [switch]$Force,
    [switch]$CheckOnly
)

$ErrorActionPreference = 'Continue'   # 回滚要尽量走完，不因单点失败中断
$Root    = Split-Path -Parent $MyInvocation.MyCommand.Path
$LogDir  = Join-Path $Root 'backup\logs'
$LogFile = Join-Path $LogDir ("rollback_{0}.log" -f (Get-Date -Format 'yyyyMMdd_HHmmss'))

if (-not (Test-Path $LogDir)) { New-Item -ItemType Directory -Force -Path $LogDir | Out-Null }

function Log {
    param([string]$Msg, [string]$Level = 'INFO')
    $line = "[{0}] [{1}] {2}" -f (Get-Date -Format 'HH:mm:ss'), $Level, $Msg
    Write-Host $line
    Add-Content -Path $LogFile -Value $line -Encoding UTF8
}

function Section {
    param([string]$Title)
    Write-Host ""
    Write-Host ("=" * 70) -ForegroundColor Cyan
    Write-Host " $Title" -ForegroundColor Cyan
    Write-Host ("=" * 70) -ForegroundColor Cyan
    Log "=== $Title ==="
}

# ---------------- 0. 管理员检查 ----------------
Section "0. 环境检查"

$isAdmin = ([Security.Principal.WindowsPrincipal] `
    [Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator)

if (-not $isAdmin) {
    Log "当前不是管理员权限" 'ERROR'
    Write-Host "请以管理员身份运行 PowerShell。" -ForegroundColor Red
    exit 1
}
Log "管理员权限: OK"

# 自动识别 Apple SPI 触控板（不写死本机 InstanceId）
$target = $null
try {
    $candidates = @(Get-PnpDevice -PresentOnly -ErrorAction SilentlyContinue |
        Where-Object { $_.InstanceId -like 'SPI\VID_05AC&PID_*&MI_02*' })
    if ($candidates.Count -eq 1) {
        $target = $candidates[0].InstanceId
    }
    elseif ($candidates.Count -gt 1) {
        $pick = $candidates | Where-Object {
            $_.FriendlyName -like '*Trackpad*' -or $_.FriendlyName -like '*触控板*' -or $_.FriendlyName -like '*触摸板*'
        } | Select-Object -First 1
        if ($pick) { $target = $pick.InstanceId } else { $target = $candidates[0].InstanceId }
        Log ("发现 {0} 个 Apple SPI 设备，选用: {1}" -f $candidates.Count, $target) 'WARN'
    }
}
catch { Log ("枚举 SPI 设备失败: {0}" -f $_.Exception.Message) 'WARN' }

if (-not $target) {
    Log "未找到 Apple SPI 触控板设备，无法回滚" 'ERROR'
    Write-Host "未检测到 Apple SPI 触控板 (SPI\VID_05AC&PID_*&MI_02*)，无需回滚。" -ForegroundColor Yellow
    exit 1
}

Log ("目标设备: {0}" -f $target)
$bkInfDir = Join-Path $Root 'backup\driver_backup'

# ---------------- 1. 当前状态 ----------------
Section "1. 当前触控板状态"

$dev = Get-PnpDevice -InstanceId $target -ErrorAction SilentlyContinue
if ($dev) {
    $desc = (Get-PnpDeviceProperty -InstanceId $target -KeyName 'DEVPKEY_Device_DriverDesc'    -ErrorAction SilentlyContinue).Data
    $ver  = (Get-PnpDeviceProperty -InstanceId $target -KeyName 'DEVPKEY_Device_DriverVersion' -ErrorAction SilentlyContinue).Data
    $inf  = (Get-PnpDeviceProperty -InstanceId $target -KeyName 'DEVPKEY_Device_DriverInfPath'  -ErrorAction SilentlyContinue).Data
    Write-Host ("设备    : {0}" -f $dev.FriendlyName)
    Write-Host ("状态    : {0}" -f $dev.Status)
    Write-Host ("当前驱动: {0} {1}" -f $desc, $ver)
    Write-Host ("INF     : {0}" -f $inf)
    Log ("当前: {0} {1} INF={2} Status={3}" -f $desc, $ver, $inf, $dev.Status)

    $isAmtPtp = ($inf -like '*AmtPtp*') -or ($desc -like '*Precision Touch*')
} else {
    Write-Host "目标设备不在线！" -ForegroundColor Red
    Log "目标设备不在线" 'ERROR'
    $isAmtPtp = $false
}

Write-Host ""
$amtSvc = Get-Service -Name '*AmtPtp*' -ErrorAction SilentlyContinue
if ($amtSvc) {
    Write-Host "AmtPtp 服务：" -ForegroundColor Yellow
    $amtSvc | Select-Object Status, Name, DisplayName | Format-Table -AutoSize
    Log ("AmtPtp 服务: {0}" -f (($amtSvc | ForEach-Object { $_.Name }) -join ', '))
} else {
    Write-Host "未发现 AmtPtp 服务"
    Log "未发现 AmtPtp 服务"
}

if ($CheckOnly) {
    Section "仅检查模式结束"
    Write-Host "未做任何改动。" -ForegroundColor Cyan
    exit 0
}

# ---------------- 2. 确认 ----------------
Section "2. 回滚确认"

Write-Host "将执行以下回滚操作：" -ForegroundColor Yellow
Write-Host "  1. 停用并移除 AmtPtp 驱动服务"
Write-Host "  2. 从驱动存储删除 AmtPtp 驱动包"
Write-Host "  3. 重新安装备份的 Boot Camp 驱动 (oem3.inf)"
Write-Host "  4. 重启触控板设备节点"
Write-Host ""

if (-not $Force) {
    $ans = Read-Host "确认回滚？输入 YES 继续"
    if ($ans -ne 'YES') {
        Log "用户取消回滚"
        Write-Host "已取消。" -ForegroundColor Cyan
        exit 0
    }
}

# ---------------- 3. 步骤 1: 停用服务 ----------------
Section "3. 停用 AmtPtp 驱动服务"

$services = @('AmtPtpDeviceSpiKm', 'AmtPtpDeviceUsbKm', 'AmtPtpDeviceUsbUm', 'AmtPtpHidFilter')
foreach ($s in $services) {
    $svc = Get-Service -Name $s -ErrorAction SilentlyContinue
    if ($svc) {
        Log ("停用服务 {0} (当前 {1})" -f $s, $svc.Status)
        try {
            if ($svc.Status -eq 'Running') {
                Stop-Service -Name $s -Force -ErrorAction Stop
                Log "  已停止 $s"
            }
            Set-Service -Name $s -StartupType Disabled -ErrorAction SilentlyContinue
            Log "  已设为禁用 $s"
            Write-Host "  ✓ $s 已停用" -ForegroundColor Green
        } catch {
            Log ("  停用 {0} 失败: {1}" -f $s, $_.Exception.Message) 'WARN'
            Write-Host "  ! $s 停用失败（可忽略，后续删除驱动包会处理）" -ForegroundColor Yellow
        }
    } else {
        Log "服务 $s 不存在，跳过"
    }
}

# ---------------- 4. 步骤 2: 删除驱动包 ----------------
Section "4. 从驱动存储删除 AmtPtp 驱动包"

# 找出所有 AmtPtp 相关的 oemXX.inf
$oemList = @()
$enum = & pnputil.exe /enum-drivers 2>&1
$lines = $enum -split "`r?`n"
$curOem = $null
$curOrig = $null
for ($i = 0; $i -lt $lines.Count; $i++) {
    $l = $lines[$i]
    if ($l -match '^\s*发布名称:\s*(oem\d+\.inf)') { $curOem = $Matches[1]; $curOrig = $null }
    elseif ($l -match '^\s*原始名称:\s*(.+)$') { $curOrig = $Matches[1].Trim() }
    if ($curOem -and $curOrig -and $curOrig -like '*AmtPtp*') {
        $oemList += $curOem
        $curOem = $null; $curOrig = $null
    }
}
$oemList = $oemList | Select-Object -Unique

if ($oemList.Count -gt 0) {
    foreach ($oem in $oemList) {
        Log ("删除驱动包 $oem")
        Write-Host ">> 删除 $oem ..." -ForegroundColor Cyan
        $out = & pnputil.exe /delete-driver $oem /uninstall /force 2>&1
        $out | ForEach-Object { Log "  pnputil: $_" }
        Write-Host ("   " + ($out -join "`n   "))
    }
} else {
    Write-Host "驱动存储中未找到 AmtPtp 驱动包" -ForegroundColor Yellow
    Log "未找到 AmtPtp 驱动包"
}

# ---------------- 5. 步骤 3: 恢复 Boot Camp 驱动 ----------------
Section "5. 恢复 Boot Camp 驱动"

$oem3 = Join-Path $bkInfDir 'oem3.inf'
if (Test-Path $oem3) {
    Log "重新添加备份的 oem3.inf"
    Write-Host ">> 重新添加 oem3.inf (Apple SPI Trackpad)..." -ForegroundColor Cyan
    $out = & pnputil.exe /add-driver $oem3 2>&1
    $out | ForEach-Object { Log "  pnputil: $_" }
    Write-Host ("   " + ($out -join "`n   "))
} else {
    Write-Host "找不到备份的 oem3.inf: $oem3" -ForegroundColor Red
    Log "备份 INF 缺失" 'ERROR'
}

# ---------------- 6. 步骤 4: 重启设备节点 ----------------
Section "6. 重启触控板设备节点"

try {
    Log "禁用设备节点"
    Disable-PnpDevice -InstanceId $target -Confirm:$false -ErrorAction Stop
    Start-Sleep -Seconds 2
    Log "启用设备节点"
    Enable-PnpDevice -InstanceId $target -Confirm:$false -ErrorAction Stop
    Write-Host "✓ 设备节点已重启" -ForegroundColor Green
    Log "设备节点重启完成"
} catch {
    Log ("设备重启失败: {0}" -f $_.Exception.Message) 'WARN'
    Write-Host "! 设备重启失败（重启系统后生效）" -ForegroundColor Yellow
}

Start-Sleep -Seconds 3

# ---------------- 7. 验证 ----------------
Section "7. 回滚结果验证"

$dev3 = Get-PnpDevice -InstanceId $target -ErrorAction SilentlyContinue
if ($dev3) {
    $desc3 = (Get-PnpDeviceProperty -InstanceId $target -KeyName 'DEVPKEY_Device_DriverDesc'    -ErrorAction SilentlyContinue).Data
    $ver3  = (Get-PnpDeviceProperty -InstanceId $target -KeyName 'DEVPKEY_Device_DriverVersion' -ErrorAction SilentlyContinue).Data
    $inf3  = (Get-PnpDeviceProperty -InstanceId $target -KeyName 'DEVPKEY_Device_DriverInfPath'  -ErrorAction SilentlyContinue).Data
    Write-Host ("设备状态  : {0}" -f $dev3.Status)
    Write-Host ("驱动描述  : {0}" -f $desc3)
    Write-Host ("驱动版本  : {0}" -f $ver3)
    Write-Host ("INF       : {0}" -f $inf3)
    Log ("回滚后: {0} {1} INF={2} Status={3}" -f $desc3, $ver3, $inf3, $dev3.Status)

    $stillAmt = ($inf3 -like '*AmtPtp*') -or ($desc3 -like '*Precision Touch*')
    Write-Host ""
    if ($stillAmt) {
        Write-Host "✗ 驱动仍是 AmtPtp，回滚未完全生效" -ForegroundColor Red
        Write-Host "  请重启电脑后再次检查。" -ForegroundColor Yellow
        Log "回滚未完全生效" 'WARN'
    } else {
        Write-Host "✓ 已恢复到 Boot Camp 驱动" -ForegroundColor Green
        Log "回滚成功"
    }
} else {
    Write-Host "目标设备不在线！" -ForegroundColor Red
    Write-Host "请重启电脑。若仍异常，使用系统还原点恢复。" -ForegroundColor Yellow
    Log "设备不在线" 'ERROR'
}

$ptpKey = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Settings\HID\PrecisionTouchPad'
Write-Host ""
if (Test-Path $ptpKey) {
    Write-Host "注：精确式触控板设置键仍存在，重启后若仍存在可手动清理" -ForegroundColor Yellow
} else {
    Write-Host "✓ 精确式触控板设置键已消失（符合预期）" -ForegroundColor Green
}

# ---------------- 8. 兜底提示 ----------------
Section "回滚流程结束"

Write-Host "如果触控板仍然异常：" -ForegroundColor Yellow
Write-Host "  1. 重启电脑"
Write-Host "  2. 使用系统还原点："
Write-Host "     控制面板 -> 恢复 -> 打开系统还原"
Write-Host "     选择「Before mac-precision-touchpad install」"
Write-Host "  3. 手动恢复驱动文件（极端情况）："
Write-Host "     备份位于 backup\driver_backup\"
Write-Host ""
Write-Host "日志: $LogFile" -ForegroundColor Gray
Log "回滚流程结束"

exit 0

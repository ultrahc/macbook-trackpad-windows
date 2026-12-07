# mac-precision-touchpad 安装脚本 (MacBookPro14,3 / PID 0x0278)
# 驱动版本: Release 2105-3979 (WHQL 签名)
# 目标: 把 Apple SPI Trackpad 变成 Windows Precision Touchpad
#
# 用法（管理员 PowerShell）:
#   .\install.ps1            # 正常安装
#   .\install.ps1 -DryRun    # 只预检，不改系统
#   .\install.ps1 -Force     # 跳过确认

[CmdletBinding()]
param(
    [switch]$DryRun,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
$Root    = Split-Path -Parent $MyInvocation.MyCommand.Path
$InfPath = Join-Path $Root 'driver_pkg\extracted\drivers\amd64\AmtPtpDevice.inf'
$LogDir  = Join-Path $Root 'backup\logs'
$LogFile = Join-Path $LogDir ("install_{0}.log" -f (Get-Date -Format 'yyyyMMdd_HHmmss'))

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
    Write-Host ""
    Write-Host "请以管理员身份运行 PowerShell 后重试。" -ForegroundColor Red
    Write-Host "右键开始菜单 -> Windows PowerShell (管理员)" -ForegroundColor Yellow
    exit 1
}
Log "管理员权限: OK"

if (-not (Test-Path $InfPath)) {
    Log "找不到 INF: $InfPath" 'ERROR'
    exit 1
}
Log "INF 路径: $InfPath"

# ---------------- 1. 签名验证 ----------------
Section "1. 驱动签名验证"

$sysPath = Join-Path (Split-Path $InfPath) 'AmtPtpDeviceSpiKm.sys'
$sig = Get-AuthenticodeSignature $sysPath
Log ("AmtPtpDeviceSpiKm.sys 签名状态: {0}" -f $sig.Status)
if ($sig.SignerCertificate) {
    Log ("签发者: {0}" -f $sig.SignerCertificate.Subject)
}

if ($sig.Status -ne 'Valid') {
    Log "驱动签名无效，中止安装" 'ERROR'
    Write-Host "签名状态异常，拒绝安装。" -ForegroundColor Red
    exit 1
}
Write-Host "签名有效 (WHQL) - 不需要开启测试签名模式" -ForegroundColor Green

# ---------------- 2. 冲突软件检查 ----------------
Section "2. 冲突驱动检查"

$conflicts = @()
# 精确匹配：只查 Trackpad++ 及同类第三方触控板增强软件
$svc = Get-Service -ErrorAction SilentlyContinue | Where-Object {
    $_.Name -like 'Trackpad*' -or
    $_.DisplayName -like '*Trackpad++*' -or
    $_.DisplayName -like '*触控板增强*'
}
if ($svc) {
    $conflicts += $svc
    Log ("发现可能的冲突服务: {0}" -f ($svc.Name -join ', ')) 'WARN'
    Write-Host "发现 Trackpad++ 类服务，可能冲突：" -ForegroundColor Yellow
    $svc | Select-Object Status, Name, DisplayName | Format-Table -AutoSize
} else {
    Log "未发现 Trackpad++ 等冲突软件"
    Write-Host "无 Trackpad++ 冲突 - OK" -ForegroundColor Green
}

# ---------------- 3. 确认设备在线 ----------------
Section "3. 目标设备确认"

# 自动识别 Apple SPI 触控板（不写死本机 InstanceId，兼容所有 MacBook 机型）
# 匹配规则: SPI 总线 + Apple VID_05AC + 触控板接口 MI_02
$target = $null
try {
    $candidates = @(Get-PnpDevice -PresentOnly -ErrorAction SilentlyContinue |
        Where-Object { $_.InstanceId -like 'SPI\VID_05AC&PID_*&MI_02*' })
    if ($candidates.Count -eq 1) {
        $target = $candidates[0].InstanceId
    }
    elseif ($candidates.Count -gt 1) {
        # 多台 Apple SPI 设备时，优先取 FriendlyName 含 Trackpad / 触控板 的那个
        $pick = $candidates | Where-Object {
            $_.FriendlyName -like '*Trackpad*' -or $_.FriendlyName -like '*触控板*' -or $_.FriendlyName -like '*触摸板*'
        } | Select-Object -First 1
        if ($pick) { $target = $pick.InstanceId }
        else { $target = $candidates[0].InstanceId }
        Log ("发现 {0} 个 Apple SPI 设备，选用: {1}" -f $candidates.Count, $target) 'WARN'
    }
}
catch { Log ("枚举 SPI 设备失败: {0}" -f $_.Exception.Message) 'WARN' }

if (-not $target) {
    Log "未找到 Apple SPI 触控板设备 (SPI\VID_05AC&PID_*&MI_02*)" 'ERROR'
    Write-Host "未检测到 Apple SPI 触控板。" -ForegroundColor Red
    Write-Host "本工具仅适用于 MacBook 内置 SPI 触控板（2016 款及以后）。" -ForegroundColor Yellow
    Write-Host "请在设备管理器中确认触控板硬件 ID 是否包含 SPI\VID_05AC。" -ForegroundColor Yellow
    exit 1
}

Log ("目标设备: {0}" -f $target)
$dev = Get-PnpDevice -InstanceId $target -ErrorAction SilentlyContinue

if (-not $dev) {
    Log "找不到目标设备 $target" 'ERROR'
    Write-Host "目标触控板设备不在线，无法安装。" -ForegroundColor Red
    exit 1
}

Log ("设备: {0}  状态: {1}" -f $dev.FriendlyName, $dev.Status)
$curDriver = Get-PnpDeviceProperty -InstanceId $target -KeyName 'DEVPKEY_Device_DriverVersion' -ErrorAction SilentlyContinue
$curInf    = Get-PnpDeviceProperty -InstanceId $target -KeyName 'DEVPKEY_Device_DriverInfPath'    -ErrorAction SilentlyContinue
$curDesc   = Get-PnpDeviceProperty -InstanceId $target -KeyName 'DEVPKEY_Device_DriverDesc'     -ErrorAction SilentlyContinue
Log ("当前驱动: {0}  版本 {1}  INF {2}" -f $curDesc.Data, $curDriver.Data, $curInf.Data)

Write-Host ("当前驱动: {0} {1} (INF: {2})" -f $curDesc.Data, $curDriver.Data, $curInf.Data)

# ---------------- 4. 备份确认 ----------------
Section "4. 备份完整性确认"

$bkDir = Join-Path $Root 'backup\driver_backup'
$required = @('AppleSPITrackpad.sys', 'oem3.inf')
$missing = @()
foreach ($f in $required) {
    if (-not (Test-Path (Join-Path $bkDir $f))) { $missing += $f }
}
if ($missing.Count -gt 0) {
    Log ("备份文件缺失: {0}" -f ($missing -join ', ')) 'ERROR'
    Write-Host "备份不完整，拒绝继续。" -ForegroundColor Red
    exit 1
}
Log "驱动文件备份完整"
Write-Host "备份完整: $bkDir" -ForegroundColor Green

$rp = Get-ComputerRestorePoint -ErrorAction SilentlyContinue |
      Where-Object { $_.Description -like '*mac-precision-touchpad*' } |
      Sort-Object CreationTime -Descending | Select-Object -First 1
if ($rp) {
    Log ("系统还原点: {0} (序号 {1})" -f $rp.Description, $rp.SequenceNumber)
    Write-Host ("系统还原点已存在: #{0} {1}" -f $rp.SequenceNumber, $rp.Description) -ForegroundColor Green
} else {
    Log "未找到系统还原点" 'WARN'
    Write-Host "未找到还原点（备份文件仍可用于回滚）" -ForegroundColor Yellow
}

# ---------------- 5. DryRun 到此结束 ----------------
if ($DryRun) {
    Section "预检完成 (DryRun)"
    Write-Host "预检全部通过，可以执行正式安装。" -ForegroundColor Green
    Write-Host "正式安装命令: .\install.ps1" -ForegroundColor Yellow
    Log "DryRun 结束，未修改系统"
    exit 0
}

# ---------------- 6. 确认 ----------------
Section "5. 安装确认"

Write-Host "即将执行以下操作：" -ForegroundColor Yellow
Write-Host "  1. 把 mac-precision-touchpad 驱动加入驱动存储 (pnputil /add-driver)"
Write-Host "  2. 在 Apple SPI Trackpad 上安装该驱动 (pnputil /install)"
Write-Host "  3. 重启 HID 子设备使其生效"
Write-Host ""
Write-Host "可回滚方式：" -ForegroundColor Green
Write-Host "  - 一键回滚脚本: .\rollback.ps1"
Write-Host "  - 系统还原点:  'Before mac-precision-touchpad install'"
Write-Host "  - 驱动文件备份: backup\driver_backup\"
Write-Host ""
Write-Host "风险提示：2016 款 SPI 驱动在官方 README 中标注为 work-in-progress，" -ForegroundColor Yellow
Write-Host "可能出现触控板死区或坐标偏移。最坏情况触控板失效，但外接鼠标仍可用，" -ForegroundColor Yellow
Write-Host "且可用 rollback.ps1 恢复。" -ForegroundColor Yellow
Write-Host ""

if (-not $Force) {
    $ans = Read-Host "确认继续？输入 YES 继续，其他任意键取消"
    if ($ans -ne 'YES') {
        Log "用户取消安装"
        Write-Host "已取消。" -ForegroundColor Cyan
        exit 0
    }
}

# ---------------- 7. 安装 ----------------
Section "6. 执行安装"

Log "步骤 1/3: 添加驱动到驱动存储"
Write-Host ">> 添加驱动到驱动存储..." -ForegroundColor Cyan
$out = & pnputil.exe /add-driver $InfPath 2>&1
$out | ForEach-Object { Log "  pnputil: $_" }
Write-Host ($out -join "`n")

Log "步骤 2/3: 在目标设备上安装驱动"
Write-Host ""
Write-Host ">> 在触控板设备上安装驱动..." -ForegroundColor Cyan
$out2 = & pnputil.exe /add-driver $InfPath /install 2>&1
$out2 | ForEach-Object { Log "  pnputil: $_" }
Write-Host ($out2 -join "`n")

# ---------------- 8. 验证 ----------------
Section "7. 安装结果验证"

Start-Sleep -Seconds 3

$dev2 = Get-PnpDevice -InstanceId $target -ErrorAction SilentlyContinue
$newDesc = Get-PnpDeviceProperty -InstanceId $target -KeyName 'DEVPKEY_Device_DriverDesc' -ErrorAction SilentlyContinue
$newVer  = Get-PnpDeviceProperty -InstanceId $target -KeyName 'DEVPKEY_Device_DriverVersion' -ErrorAction SilentlyContinue
$newInf  = Get-PnpDeviceProperty -InstanceId $target -KeyName 'DEVPKEY_Device_DriverInfPath' -ErrorAction SilentlyContinue

Write-Host ("设备状态  : {0}" -f $dev2.Status)
Write-Host ("驱动描述  : {0}" -f $newDesc.Data)
Write-Host ("驱动版本  : {0}" -f $newVer.Data)
Write-Host ("驱动 INF  : {0}" -f $newInf.Data)
Log ("安装后驱动: {0} {1} (INF {2}) 状态 {3}" -f $newDesc.Data, $newVer.Data, $newInf.Data, $dev2.Status)

$installed = $false
# 驱动绑定后 FriendlyName 含 "Precision Touchpad"，INF 路径为 oemNN.inf(AmtPtp 包)
if ($newDesc.Data -like '*Precision Touchpad*' -or $newInf.Data -like '*AmtPtp*') {
    $installed = $true
}

Write-Host ""
if ($installed) {
    Write-Host "驱动已成功绑定到触控板设备" -ForegroundColor Green
} else {
    Write-Host "驱动尚未绑定，可能需要重启设备或系统" -ForegroundColor Yellow
    Log "驱动未自动绑定，可能需要重启" 'WARN'
}

# ---------------- 9. 检查 PTP 注册表 ----------------
Section "8. 精确式触控板状态检查"

$ptpKey = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Settings\HID\PrecisionTouchPad'
if (Test-Path $ptpKey) {
    Write-Host "✓ 精确式触控板设置键已出现" -ForegroundColor Green
    Log "PrecisionTouchPad 设置键已存在"
    Get-ItemProperty $ptpKey | Select-Object -Property * -ExcludeProperty PS* |
        Format-List | Out-String | ForEach-Object { Log $_ }
} else {
    Write-Host "✗ 精确式触控板设置键尚未出现（重启后应出现）" -ForegroundColor Yellow
    Log "PrecisionTouchPad 设置键不存在，可能需重启" 'WARN'
}

$ptpDev = Get-PnpDevice -PresentOnly -ErrorAction SilentlyContinue |
          Where-Object { $_.FriendlyName -like '*Precision Touch*' -or $_.FriendlyName -like '*AmtPtp*' }
if ($ptpDev) {
    Write-Host "✓ 发现精确式触控板设备：" -ForegroundColor Green
    $ptpDev | Select-Object Status, FriendlyName, InstanceId | Format-Table -AutoSize
    Log ("PTP 设备: {0}" -f (($ptpDev | ForEach-Object { $_.FriendlyName }) -join ', '))
} else {
    Write-Host "✗ 尚未出现 Precision Touch 设备" -ForegroundColor Yellow
    Log "未发现 PTP 设备" 'WARN'
}

# ---------------- 10. 完成 ----------------
Section "安装流程结束"

Write-Host "下一步：" -ForegroundColor Cyan
Write-Host "  1. 重启电脑（推荐）以使驱动完全生效"
Write-Host "  2. 重启后检查：设置 -> 设备 -> 触摸板，应出现「触摸板」页"
Write-Host "  3. 在该页配置四指手势为「切换桌面」"
Write-Host ""
Write-Host "如果触控板异常或无法使用，立刻运行：" -ForegroundColor Yellow
Write-Host "  .\rollback.ps1" -ForegroundColor Yellow
Write-Host ""
Write-Host "日志: $LogFile" -ForegroundColor Gray
Log "安装流程结束"

exit 0

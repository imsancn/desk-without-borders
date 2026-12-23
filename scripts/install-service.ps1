param(
    [switch]$Install,
    [switch]$Uninstall
)

$ErrorActionPreference = "Stop"

$serviceName = "MouseWithoutBorders.Service"
$displayName = "Mouse without Borders Standalone Service"
$exePath = Join-Path $PSScriptRoot "MouseWithoutBordersService.exe"

if (-not ($Install -xor $Uninstall)) {
    Write-Host "用法："
    Write-Host "  安装服务（需管理员权限）: .\install-service.ps1 -Install"
    Write-Host "  卸载服务（需管理员权限）: .\install-service.ps1 -Uninstall"
    exit 1
}

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Error "请使用管理员权限运行 PowerShell 后再执行此脚本。"
    exit 1
}

if ($Install) {
    if (-not (Test-Path $exePath)) {
        Write-Error "未找到 $exePath，请将本脚本放在编译输出目录中运行。"
        exit 1
    }

    if (Get-Service -Name $serviceName -ErrorAction SilentlyContinue) {
        Write-Host "检测到已存在服务 $serviceName，正在停止并重新注册..."
        Stop-Service -Name $serviceName -Force -ErrorAction SilentlyContinue
        sc.exe delete $serviceName | Out-Null
        Start-Sleep -Seconds 1
    }

    sc.exe create $serviceName binPath= "`"$exePath`"" DisplayName= "$displayName" start= demand | Out-Host
    if ($LASTEXITCODE -ne 0) {
        throw "创建服务失败。"
    }
    Write-Host "服务安装成功：$serviceName -> $exePath" -ForegroundColor Green
    Write-Host "提示：日常使用无需安装服务；仅在需要跨锁屏界面 / UAC 弹窗控制时才需要服务模式。"
}

if ($Uninstall) {
    if (Get-Service -Name $serviceName -ErrorAction SilentlyContinue) {
        Stop-Service -Name $serviceName -Force -ErrorAction SilentlyContinue
        sc.exe delete $serviceName | Out-Host
        Write-Host "已卸载服务：$serviceName" -ForegroundColor Green
    } else {
        Write-Host "服务 $serviceName 未安装。"
    }
}

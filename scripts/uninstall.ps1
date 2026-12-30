param(
    [switch]$LegacyOnly,
    [switch]$KeepSettings,
    [switch]$RemoveAppDir,
    [switch]$DryRun,
    [switch]$Force
)

$ErrorActionPreference = "Stop"

# Ensure UTF-8 console output for Chinese text
try {
    [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
} catch {
}

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
$isAdmin = $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)

$isRepoDir = (Test-Path (Join-Path $PSScriptRoot "..\Directory.Build.props")) -or
             (Test-Path (Join-Path $PSScriptRoot ".git")) -or
             (Test-Path (Join-Path $PSScriptRoot "..\.git"))

$script:CleanedCount = 0
$script:SkippedAdminCount = 0
$script:ErrorCount = 0

function Write-Step {
    param([string]$Message)
    Write-Host "`n==> $Message" -ForegroundColor Cyan
}

function Write-Action {
    param([string]$Message)
    if ($DryRun) {
        Write-Host "  [演练] 将清理：$Message" -ForegroundColor Yellow
    } else {
        Write-Host "  [已清理] $Message" -ForegroundColor Green
    }
    $script:CleanedCount++
}

function Write-NeedAdmin {
    param([string]$Message)
    Write-Warning "需要管理员权限才能清理：$Message"
    $script:SkippedAdminCount++
}

function Remove-TargetPath {
    param(
        [string]$Path,
        [string]$Label,
        [switch]$RequireAdmin
    )

    if (-not (Test-Path -LiteralPath $Path)) {
        return
    }

    if ($RequireAdmin -and -not $isAdmin) {
        Write-NeedAdmin "$Label ($Path)"
        return
    }

    if ($DryRun) {
        Write-Action "$Label ($Path)"
        return
    }

    try {
        Remove-Item -LiteralPath $Path -Recurse -Force -ErrorAction Stop
        Write-Action "$Label ($Path)"
    } catch {
        Write-Warning "清理失败：$Label ($Path) - $($_.Exception.Message)"
        $script:ErrorCount++
    }
}

function Remove-EmptyDirectory {
    param(
        [string]$Path,
        [string]$Label,
        [switch]$RequireAdmin
    )

    if (-not (Test-Path -LiteralPath $Path -PathType Container)) {
        return
    }

    $items = Get-ChildItem -LiteralPath $Path -Force -ErrorAction SilentlyContinue
    if ($items -and $items.Count -gt 0) {
        return
    }

    Remove-TargetPath -Path $Path -Label $Label -RequireAdmin:$RequireAdmin
}

# Print mode banner
Write-Host "==============================================" -ForegroundColor Cyan
Write-Host "  桌无界 (Desk without Borders) 卸载与清理工具" -ForegroundColor Cyan
Write-Host "==============================================" -ForegroundColor Cyan

if ($LegacyOnly) {
    Write-Host "模式：仅清理历史版本（MouseWithoutBorders / 旧版缓存与服务），保留当前桌无界 (DWB)"
} elseif ($KeepSettings) {
    Write-Host "模式：清理历史版本、日志、缓存与服务，保留当前桌无界 (DWB) 配置文件 (settings.json)"
} else {
    Write-Host "模式：完整清理历史版本及当前桌无界 (DWB) 的配置、日志、缓存与服务"
}

if ($RemoveAppDir) {
    if ($LegacyOnly) {
        Write-Host "选项：已忽略 -RemoveAppDir（-LegacyOnly 模式下不删除当前程序目录）" -ForegroundColor Yellow
    } else {
        Write-Host "选项：清理完成后删除当前程序目录 ($PSScriptRoot)"
    }
}

if ($DryRun) {
    Write-Host "提示：当前为演练模式 (-DryRun)，不会执行任何删除或修改。" -ForegroundColor Yellow
}

if (-not $isAdmin) {
    Write-Host "权限：当前为普通用户权限（将跳过需要管理员权限的服务/HKLM/Program Files/事件源清理）。" -ForegroundColor Yellow
} else {
    Write-Host "权限：管理员权限" -ForegroundColor Green
}

if (-not $DryRun -and -not $Force) {
    $answer = Read-Host "`n确认继续执行清理吗？(Y/N)"
    if ($answer -notmatch "^[Yy]$") {
        Write-Host "已取消操作。"
        exit 0
    }
}

# 1. Stop running processes
Write-Step "1. 检查并停止相关进程"
$processNames = @(
    "MouseWithoutBorders",
    "MouseWithoutBordersHelper",
    "MouseWithoutBordersService",
    "MouseWithoutBordersSvc"
)
if (-not $LegacyOnly) {
    $processNames += @("DWB", "DWBHelper", "DWBService")
}

$stoppedAny = $false
foreach ($procName in $processNames) {
    $procs = Get-Process -Name $procName -ErrorAction SilentlyContinue
    foreach ($proc in $procs) {
        if ($DryRun) {
            Write-Action "进程 $($proc.ProcessName) (PID=$($proc.Id))"
        } else {
            try {
                Stop-Process -Id $proc.Id -Force -ErrorAction Stop
                Write-Action "进程 $($proc.ProcessName) (PID=$($proc.Id))"
                $stoppedAny = $true
            } catch {
                Write-Warning "停止进程失败：$($proc.ProcessName) (PID=$($proc.Id)) - $($_.Exception.Message)"
                $script:ErrorCount++
            }
        }
    }
}
if ($stoppedAny -and -not $DryRun) {
    Start-Sleep -Milliseconds 500
}

# 2. Stop & delete Windows services
Write-Step "2. 检查并卸载 Windows 服务"
$serviceNames = @("MouseWithoutBorders.Service", "MouseWithoutBordersSvc")
if (-not $LegacyOnly) {
    $serviceNames += "DWB.Service"
}

foreach ($svcName in $serviceNames) {
    $svc = Get-Service -Name $svcName -ErrorAction SilentlyContinue
    if ($null -eq $svc) {
        continue
    }

    if ($DryRun) {
        Write-Action "Windows 服务 $svcName"
        continue
    }

    if (-not $isAdmin) {
        Write-NeedAdmin "Windows 服务 $svcName"
        continue
    }

    try {
        if ($svc.Status -ne "Stopped") {
            Stop-Service -Name $svcName -Force -ErrorAction SilentlyContinue
        }
        $deleteOut = sc.exe delete $svcName 2>&1
        if ($LASTEXITCODE -eq 0) {
            Write-Action "Windows 服务 $svcName"
        } else {
            Write-Warning "删除服务 $svcName 失败：$deleteOut"
            $script:ErrorCount++
        }
    } catch {
        Write-Warning "卸载服务 $svcName 失败：$($_.Exception.Message)"
        $script:ErrorCount++
    }
}

# 3. Clean config, log, cache, and temp directories/files
Write-Step "3. 清理配置、日志、缓存与临时文件"
$localAppData = [Environment]::GetFolderPath("LocalApplicationData")
$roamingAppData = [Environment]::GetFolderPath("ApplicationData")
$desktopDir = [Environment]::GetFolderPath("Desktop")
$tempDir = [System.IO.Path]::GetTempPath().TrimEnd('\', '/')
$programFiles = $env:ProgramFiles

# 3a. Legacy directories (always)
Remove-TargetPath -Path (Join-Path $localAppData "MouseWithoutBorders") -Label "旧版配置与日志目录"
Remove-TargetPath -Path (Join-Path $roamingAppData "MouseWithoutBorders") -Label "旧版漫游配置目录"
Remove-TargetPath -Path (Join-Path $tempDir "MouseWithoutBorders") -Label "旧版临时目录"
Remove-TargetPath -Path (Join-Path $desktopDir "MouseWithoutBorders") -Label "旧版桌面接收/截图目录"

if (-not [string]::IsNullOrWhiteSpace($programFiles)) {
    $legacyPfRoot = Join-Path $programFiles "MouseWithoutBorders"
    $legacyPfCaps = Join-Path $legacyPfRoot "ScreenCaptures"
    Remove-TargetPath -Path $legacyPfCaps -Label "旧版 Program Files 截图缓存" -RequireAdmin
    if ($DryRun) {
        if ((Test-Path -LiteralPath $legacyPfRoot) -and -not (Test-Path -LiteralPath $legacyPfCaps)) {
            Remove-EmptyDirectory -Path $legacyPfRoot -Label "旧版 Program Files 空目录" -RequireAdmin
        }
    } else {
        Remove-EmptyDirectory -Path $legacyPfRoot -Label "旧版 Program Files 空目录" -RequireAdmin
    }
}

# 3b. Current DWB directories (unless -LegacyOnly)
if (-not $LegacyOnly) {
    $dwbLocalDir = Join-Path $localAppData "DWB"
    if ($KeepSettings) {
        Remove-TargetPath -Path (Join-Path $dwbLocalDir "Logs") -Label "DWB 日志目录"
        if (Test-Path -LiteralPath $dwbLocalDir) {
            Get-ChildItem -LiteralPath $dwbLocalDir -File -ErrorAction SilentlyContinue |
                Where-Object { $_.Extension -in @(".tmp", ".bak") } |
                ForEach-Object {
                    Remove-TargetPath -Path $_.FullName -Label "DWB 临时/备份文件"
                }
        }
    } else {
        Remove-TargetPath -Path $dwbLocalDir -Label "DWB 配置与日志目录"
    }

    Remove-TargetPath -Path (Join-Path $tempDir "DWB") -Label "DWB 临时目录"

    $dwbDesktopDir = Join-Path $desktopDir "DWB"
    if ($KeepSettings) {
        Remove-TargetPath -Path (Join-Path $dwbDesktopDir "ScreenCaptures") -Label "DWB 桌面截图缓存"
    } else {
        Remove-TargetPath -Path $dwbDesktopDir -Label "DWB 桌面接收/截图目录"
    }

    if (-not [string]::IsNullOrWhiteSpace($programFiles)) {
        $dwbPfRoot = Join-Path $programFiles "DWB"
        $dwbPfCaps = Join-Path $dwbPfRoot "ScreenCaptures"
        Remove-TargetPath -Path $dwbPfCaps -Label "DWB Program Files 截图缓存" -RequireAdmin
        if ($DryRun) {
            if ((Test-Path -LiteralPath $dwbPfRoot) -and -not (Test-Path -LiteralPath $dwbPfCaps)) {
                Remove-EmptyDirectory -Path $dwbPfRoot -Label "DWB Program Files 空目录" -RequireAdmin
            }
        } else {
            Remove-EmptyDirectory -Path $dwbPfRoot -Label "DWB Program Files 空目录" -RequireAdmin
        }
    }
}

# 3c. Temp & local diagnostic/screenshot cache files
$tempFiles = @(
    (Join-Path $tempDir "MagicMouse.log"),
    (Join-Path $tempDir "FirewallError.log"),
    (Join-Path $tempDir "ScreenCaptureByMouseWithoutBorders.png")
)
if (-not $LegacyOnly) {
    $tempFiles += (Join-Path $tempDir "ScreenCaptureByDWB.png")
}

foreach ($tf in $tempFiles) {
    Remove-TargetPath -Path $tf -Label "临时诊断/截图文件"
}

Get-ChildItem -LiteralPath $tempDir -Filter "ScreenCapture-*.png" -File -ErrorAction SilentlyContinue | ForEach-Object {
    Remove-TargetPath -Path $_.FullName -Label "临时截图缓存"
}

if (-not $isRepoDir) {
    foreach ($localLog in @("MagicMouse.log", "FirewallError.log")) {
        Remove-TargetPath -Path (Join-Path $PSScriptRoot $localLog) -Label "程序目录诊断日志"
    }
}

# 4. Clean registry startup entries, legacy keys & EventLog sources
Write-Step "4. 清理开机启动项、历史注册表与事件日志源"

$runKeyTargets = @(
    @{ Path = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"; RequireAdmin = $false }
)
if ($isAdmin) {
    $runKeyTargets += @{ Path = "HKLM:\Software\Microsoft\Windows\CurrentVersion\Run"; RequireAdmin = $true }
}

$runValueNames = @("MouseWithoutBorders", "Mouse without Borders")
if (-not $LegacyOnly) {
    $runValueNames += @("DWB", "Desk without Borders")
}

foreach ($target in $runKeyTargets) {
    if (-not (Test-Path -LiteralPath $target.Path)) {
        continue
    }

    $props = Get-ItemProperty -LiteralPath $target.Path -ErrorAction SilentlyContinue
    if ($null -eq $props) {
        continue
    }

    foreach ($valName in $runValueNames) {
        if ($null -ne $props.PSObject.Properties[$valName]) {
            if ($DryRun) {
                Write-Action "开机启动项 $($target.Path)\$valName"
            } else {
                try {
                    Remove-ItemProperty -LiteralPath $target.Path -Name $valName -ErrorAction Stop
                    Write-Action "开机启动项 $($target.Path)\$valName"
                } catch {
                    Write-Warning "移除启动项失败：$($target.Path)\$valName - $($_.Exception.Message)"
                    $script:ErrorCount++
                }
            }
        }
    }
}

# Check HKLM Run key existence for non-admin notice
if (-not $isAdmin) {
    $hklmRun = "HKLM:\Software\Microsoft\Windows\CurrentVersion\Run"
    if (Test-Path -LiteralPath $hklmRun) {
        $props = Get-ItemProperty -LiteralPath $hklmRun -ErrorAction SilentlyContinue
        if ($null -ne $props) {
            foreach ($valName in $runValueNames) {
                if ($null -ne $props.PSObject.Properties[$valName]) {
                    Write-NeedAdmin "开机启动项 $hklmRun\$valName"
                }
            }
        }
    }
}

# Remove scheduled elevated startup tasks (\DeskWithoutBorders\AutoStart and legacy \DWB\AutoStart)
if (-not $LegacyOnly) {
    foreach ($taskName in @("DeskWithoutBorders\AutoStart", "DWB\AutoStart")) {
        & schtasks.exe /Query /TN $taskName *> $null
        if ($LASTEXITCODE -eq 0) {
            if ($isAdmin) {
                if ($DryRun) {
                    Write-Action "计划任务 $taskName"
                } else {
                    & schtasks.exe /Delete /TN $taskName /F *> $null
                    if ($LASTEXITCODE -eq 0) {
                        Write-Action "计划任务 $taskName"
                    } else {
                        Write-Warning "移除计划任务失败：$taskName"
                        $script:ErrorCount++
                    }
                }
            } else {
                Write-NeedAdmin "计划任务 $taskName"
            }
        }
    }
}

# Legacy registry keys (always)
Remove-TargetPath -Path "HKCU:\SOFTWARE\Microsoft\MouseWithoutBorders" -Label "旧版用户注册表项"
Remove-TargetPath -Path "HKLM:\SOFTWARE\Microsoft\MouseWithoutBorders" -Label "旧版系统注册表项" -RequireAdmin
Remove-TargetPath -Path "Registry::HKEY_USERS\S-1-5-19\SOFTWARE\Microsoft\MouseWithoutBorders" -Label "旧版 LocalService 注册表项" -RequireAdmin

# Windows EventLog sources
$eventSources = @("MouseWithoutBorders", "MouseWithoutBordersHelper")
if (-not $LegacyOnly) {
    $eventSources += @("DWB", "DWBHelper")
}

if ($isAdmin) {
    foreach ($src in $eventSources) {
        try {
            if ([System.Diagnostics.EventLog]::SourceExists($src)) {
                if ($DryRun) {
                    Write-Action "Windows 事件日志源 $src"
                } else {
                    [System.Diagnostics.EventLog]::DeleteEventSource($src)
                    Write-Action "Windows 事件日志源 $src"
                }
            }
        } catch {
            Write-Warning "检查/删除事件日志源失败：$src - $($_.Exception.Message)"
            $script:ErrorCount++
        }
    }
} else {
    Write-Host "  [提示] 如需同时清理 Windows 事件日志源（DWB / MouseWithoutBorders），请以管理员身份运行本脚本。" -ForegroundColor DarkGray
}

# 5. Detect old Microsoft Garage MSI installations (read-only)
Write-Step "5. 检测旧版 Microsoft Garage MSI 安装"
$uninstallRoots = @(
    "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*",
    "HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*"
)
$msiFound = $false
foreach ($root in $uninstallRoots) {
    Get-ItemProperty -Path $root -ErrorAction SilentlyContinue |
        Where-Object { $_.DisplayName -like "*Mouse without Borders*" } |
        ForEach-Object {
            $msiFound = $true
            Write-Warning "检测到旧版安装：$($_.DisplayName) $($_.DisplayVersion)"
            if ($_.UninstallString) {
                Write-Host "    建议卸载命令：$($_.UninstallString)" -ForegroundColor Yellow
            }
        }
}
if (-not $msiFound) {
    Write-Host "  未检测到旧版 Mouse without Borders MSI 安装。" -ForegroundColor DarkGray
}

# 6. Optional self-removal of program directory
if ($RemoveAppDir -and -not $LegacyOnly) {
    Write-Step "6. 清理当前程序目录"
    $hasExe = Test-Path -LiteralPath (Join-Path $PSScriptRoot "DWB.exe")
    if ($isRepoDir -or -not $hasExe) {
        Write-Warning "出于安全保护，仅在发布目录（包含 DWB.exe 且非源码仓库）中支持 -RemoveAppDir。已跳过删除：$PSScriptRoot"
    } elseif ($DryRun) {
        Write-Action "程序目录自身 ($PSScriptRoot)（实际执行时将在脚本退出约 2 秒后删除）"
    } else {
        Write-Host "  将在脚本退出约 2 秒后自动删除目录：$PSScriptRoot" -ForegroundColor Yellow
        $cmdArgs = "/c `"timeout /t 2 /nobreak >nul & rmdir /s /q `"$PSScriptRoot`"`""
        Start-Process -FilePath "cmd.exe" -ArgumentList $cmdArgs -WindowStyle Hidden
        $script:CleanedCount++
    }
}

# Summary
Write-Host "`n==============================================" -ForegroundColor Cyan
if ($DryRun) {
    Write-Host "演练完成：共发现 $($script:CleanedCount) 项可清理，跳过（需管理员权限）$($script:SkippedAdminCount) 项。" -ForegroundColor Yellow
    Write-Host "去掉 -DryRun 参数即可实际执行清理。" -ForegroundColor Yellow
} else {
    Write-Host "清理完成：共处理 $($script:CleanedCount) 项，跳过（需管理员权限）$($script:SkippedAdminCount) 项，失败 $($script:ErrorCount) 项。" -ForegroundColor Green
    if ($script:SkippedAdminCount -gt 0) {
        Write-Host "提示：请以管理员身份重新运行 PowerShell 执行本脚本，以清理上述需要管理员权限的项目。" -ForegroundColor Yellow
    }
}
Write-Host "==============================================" -ForegroundColor Cyan

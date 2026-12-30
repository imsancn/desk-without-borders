param(
    [string]$Version,
    [switch]$SkipZip,
    [string]$SyncDir,
    [string]$CloudUrl,
    [switch]$NoOpenCloud
)

$ErrorActionPreference = "Stop"

# Ensure dotnet CLI is on PATH
$dotnetDir = "C:\Program Files\dotnet"
if ((Test-Path "$dotnetDir\dotnet.exe") -and ($env:PATH -notlike "*$dotnetDir*")) {
    $env:PATH = "$dotnetDir;$env:PATH"
}

$repoRoot = Split-Path -Parent $PSScriptRoot
$distRoot = Join-Path $repoRoot "dist"

if ([string]::IsNullOrWhiteSpace($Version)) {
    [xml]$buildProps = Get-Content (Join-Path $repoRoot "Directory.Build.props")
    $Version = $buildProps.Project.PropertyGroup.Version
}
if ([string]::IsNullOrWhiteSpace($Version)) {
    throw "未能从 Directory.Build.props 读取 <Version>，请通过 -Version 参数指定。"
}
$versionTag = "v$($Version.Trim().TrimStart('v', 'V'))"

$projects = @(
    Join-Path $repoRoot "src\MouseWithoutBorders\MouseWithoutBorders.csproj"
    Join-Path $repoRoot "src\MouseWithoutBordersHelper\MouseWithoutBordersHelper.csproj"
    Join-Path $repoRoot "src\MouseWithoutBordersService\MouseWithoutBordersService.csproj"
)

$flavors = @(
    @{ Name = "DeskWithoutBorders-$versionTag-x64-lite"; SelfContained = "false" },
    @{ Name = "DeskWithoutBorders-$versionTag-x64-full"; SelfContained = "true"  }
)

if (-not (Test-Path $distRoot)) {
    New-Item -ItemType Directory -Path $distRoot -Force | Out-Null
} else {
    # Clean up legacy long-named artifacts so dist/ stays clean
    $legacyPatterns = @(
        "MouseWithoutBorders-*",
        "DWB-$versionTag-*",
        "DWB-$versionTag-FrameworkDependent-win-x64*",
        "DWB-$versionTag-SelfContained-win-x64*",
        "DWB-$versionTag-x64-fd*",
        "DWB-$versionTag-x64-sc*"
    )
    foreach ($pattern in $legacyPatterns) {
        Get-ChildItem -Path $distRoot -Filter $pattern -Force -ErrorAction SilentlyContinue | ForEach-Object {
            $itemPath = $_.FullName
            try {
                Remove-Item -Path $itemPath -Recurse -Force -ErrorAction Stop
            } catch {
                Write-Warning "无法删除旧目录/文件（可能被资源管理器或其它程序占用）：$itemPath"
            }
        }
    }
}

Write-Host "Building Desk without Borders $versionTag ..." -ForegroundColor Green

foreach ($flavor in $flavors) {
    $outDir = Join-Path $distRoot $flavor.Name
    if (-not (Test-Path $outDir)) {
        New-Item -ItemType Directory -Path $outDir -Force | Out-Null
    } else {
        # Clear files inside without deleting the folder itself (avoids Explorer directory-handle locks)
        Get-ChildItem -Path $outDir -Force -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force
    }
    Write-Host "`n=== Publishing $($flavor.Name) (self-contained=$($flavor.SelfContained)) ===" -ForegroundColor Cyan

    foreach ($proj in $projects) {
        Write-Host " -> $proj"
        & dotnet publish $proj `
            -c Release `
            -r win-x64 `
            --self-contained $flavor.SelfContained `
            -o $outDir `
            /p:DebugType=none `
            /p:DebugSymbols=false
        if ($LASTEXITCODE -ne 0) {
            throw "Publish failed for $proj ($($flavor.Name))"
        }
    }

    # Remove any stray PDBs
    Get-ChildItem -Path $outDir -Filter "*.pdb" -Recurse -ErrorAction SilentlyContinue | Remove-Item -Force

    # Copy helper scripts & license docs into package
    Copy-Item (Join-Path $repoRoot "LICENSE") -Destination $outDir -Force
    Copy-Item (Join-Path $repoRoot "THIRD_PARTY_NOTICES.md") -Destination $outDir -Force
    Copy-Item (Join-Path $repoRoot "UPSTREAM_COMMIT.txt") -Destination $outDir -Force
    Copy-Item (Join-Path $repoRoot "README.md") -Destination $outDir -Force
    Copy-Item (Join-Path $repoRoot "README.en.md") -Destination $outDir -Force
    Copy-Item (Join-Path $repoRoot "CHANGELOG.md") -Destination $outDir -Force
    Copy-Item (Join-Path $repoRoot "CHANGELOG.en.md") -Destination $outDir -Force
    Copy-Item (Join-Path $repoRoot "scripts\install-service.ps1") -Destination $outDir -Force
    Copy-Item (Join-Path $repoRoot "scripts\uninstall.ps1") -Destination $outDir -Force

    if (-not $SkipZip) {
        $zipPath = Join-Path $distRoot "$($flavor.Name).zip"
        Write-Host " -> Compressing to $zipPath"
        Compress-Archive -Path "$outDir\*" -DestinationPath $zipPath -CompressionLevel Optimal -Force
    }
}

$checksumPath = $null
if (-not $SkipZip) {
    $checksumLines = @()
    foreach ($flavor in $flavors) {
        $zp = Join-Path $distRoot "$($flavor.Name).zip"
        if (Test-Path -LiteralPath $zp) {
            $hash = (Get-FileHash -LiteralPath $zp -Algorithm SHA256).Hash.ToLowerInvariant()
            $fileName = Split-Path -Leaf $zp
            $checksumLines += "$hash  $fileName"
        }
    }

    if ($checksumLines.Count -gt 0) {
        $checksumPath = Join-Path $distRoot "DeskWithoutBorders-$versionTag-SHA256SUMS.txt"
        $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
        [System.IO.File]::WriteAllLines($checksumPath, $checksumLines, $utf8NoBom)
    }
}

Write-Host "`n=== Build Summary ===" -ForegroundColor Green
foreach ($flavor in $flavors) {
    $outDir = Join-Path $distRoot $flavor.Name
    $files = Get-ChildItem -Path $outDir -Recurse -File
    $folderMB = [math]::Round(($files | Measure-Object Length -Sum).Sum / 1MB, 2)
    $zipPath = Join-Path $distRoot "$($flavor.Name).zip"
    $zipMB = if (Test-Path $zipPath) { [math]::Round((Get-Item $zipPath).Length / 1MB, 2) } else { 0 }
    Write-Host ("{0}: {1} files, {2} MB uncompressed, {3} MB zip" -f $flavor.Name, $files.Count, $folderMB, $zipMB)
}
if ($checksumPath -and (Test-Path -LiteralPath $checksumPath)) {
    Write-Host "`nSHA-256 Checksums ($checksumPath):" -ForegroundColor Green
    Get-Content -LiteralPath $checksumPath | ForEach-Object { Write-Host "  $_" }
}

if (-not $SkipZip) {
    $localCfgPath = Join-Path $PSScriptRoot "upload.local.json"
    $localCfg = $null
    if (Test-Path -LiteralPath $localCfgPath) {
        try {
            $localCfg = Get-Content -LiteralPath $localCfgPath -Raw -Encoding UTF8 | ConvertFrom-Json
        } catch {
            Write-Warning "读取 $localCfgPath 失败：$($_.Exception.Message)"
        }
    }

    if ([string]::IsNullOrWhiteSpace($SyncDir)) {
        if ($null -ne $localCfg -and -not [string]::IsNullOrWhiteSpace($localCfg.syncDir)) {
            $SyncDir = [string]$localCfg.syncDir
        } elseif (-not [string]::IsNullOrWhiteSpace($env:DWB_SYNC_DIR)) {
            $SyncDir = $env:DWB_SYNC_DIR
        }
    }

    if ([string]::IsNullOrWhiteSpace($CloudUrl)) {
        if ($null -ne $localCfg -and -not [string]::IsNullOrWhiteSpace($localCfg.cloudUrl)) {
            $CloudUrl = [string]$localCfg.cloudUrl
        } elseif (-not [string]::IsNullOrWhiteSpace($env:DWB_CLOUD_URL)) {
            $CloudUrl = $env:DWB_CLOUD_URL
        } else {
            $CloudUrl = "https://pan.xunlei.com/?filter=done&path=%2Fgithub%2FDWB"
        }
    }

    $openCloud = $true
    if ($NoOpenCloud) {
        $openCloud = $false
    } elseif ($null -ne $localCfg -and $null -ne $localCfg.PSObject.Properties["openCloud"]) {
        $openCloud = [bool]$localCfg.openCloud
    }

    $zipPaths = @()
    foreach ($flavor in $flavors) {
        $zp = Join-Path $distRoot "$($flavor.Name).zip"
        if (Test-Path -LiteralPath $zp) {
            $zipPaths += $zp
        }
    }

    if (-not [string]::IsNullOrWhiteSpace($SyncDir) -and $zipPaths.Count -gt 0) {
        Write-Host "`n=== Syncing Release Archives ===" -ForegroundColor Cyan
        if (-not (Test-Path -LiteralPath $SyncDir)) {
            New-Item -ItemType Directory -Path $SyncDir -Force | Out-Null
        }
        $syncItems = @($zipPaths)
        if ($checksumPath -and (Test-Path -LiteralPath $checksumPath)) {
            $syncItems += $checksumPath
        }
        foreach ($zp in $syncItems) {
            $fileName = Split-Path -Leaf $zp
            $dest = Join-Path $SyncDir $fileName
            Copy-Item -LiteralPath $zp -Destination $dest -Force
            Write-Host " -> 已同步至 $dest" -ForegroundColor Green
        }
    }

    if ($openCloud -and -not [string]::IsNullOrWhiteSpace($CloudUrl)) {
        Write-Host "`n=== Opening Cloud Drive ===" -ForegroundColor Cyan
        Write-Host " -> 正在打开云盘目录页：$CloudUrl"
        Start-Process $CloudUrl
        if ([string]::IsNullOrWhiteSpace($SyncDir) -and $zipPaths.Count -gt 0) {
            Start-Process explorer.exe -ArgumentList "/select,`"$($zipPaths[0])`""
        }
    }
}

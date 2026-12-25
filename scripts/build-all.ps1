param(
    [string]$Version,
    [switch]$SkipZip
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
    @{ Name = "DWB-$versionTag-x64-lite"; SelfContained = "false" },
    @{ Name = "DWB-$versionTag-x64-full"; SelfContained = "true"  }
)

if (-not (Test-Path $distRoot)) {
    New-Item -ItemType Directory -Path $distRoot -Force | Out-Null
} else {
    # Clean up legacy long-named artifacts so dist/ stays clean
    $legacyPatterns = @(
        "MouseWithoutBorders-*",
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

Write-Host "Building DWB $versionTag ..." -ForegroundColor Green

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

Write-Host "`n=== Build Summary ===" -ForegroundColor Green
foreach ($flavor in $flavors) {
    $outDir = Join-Path $distRoot $flavor.Name
    $files = Get-ChildItem -Path $outDir -Recurse -File
    $folderMB = [math]::Round(($files | Measure-Object Length -Sum).Sum / 1MB, 2)
    $zipPath = Join-Path $distRoot "$($flavor.Name).zip"
    $zipMB = if (Test-Path $zipPath) { [math]::Round((Get-Item $zipPath).Length / 1MB, 2) } else { 0 }
    Write-Host ("{0}: {1} files, {2} MB uncompressed, {3} MB zip" -f $flavor.Name, $files.Count, $folderMB, $zipMB)
}

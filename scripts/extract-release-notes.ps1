param(
    [string]$Version,
    [string]$OutputPath = "dist\release-notes.md"
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($Version)) {
    [xml]$buildProps = Get-Content -LiteralPath (Join-Path $repoRoot "Directory.Build.props") -Encoding UTF8
    $Version = [string]$buildProps.Project.PropertyGroup.Version
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    throw "未能从 Directory.Build.props 读取 <Version>，请通过 -Version 参数指定。"
}

$versionTag = "v$($Version.Trim().TrimStart('v', 'V'))"

function Get-ChangelogSection {
    param(
        [string]$FilePath,
        [string]$Tag
    )

    if (-not (Test-Path -LiteralPath $FilePath)) {
        return $null
    }

    $lines = [System.IO.File]::ReadAllLines($FilePath, [System.Text.Encoding]::UTF8)
    $escapedTag = [regex]::Escape($Tag)
    $headerPattern = "^##\s+$escapedTag(?:\s|$)"

    $startIdx = -1
    for ($i = 0; $i -lt $lines.Length; $i++) {
        if ($lines[$i] -match $headerPattern) {
            $startIdx = $i + 1
            break
        }
    }

    if ($startIdx -lt 0) {
        return $null
    }

    $section = New-Object System.Collections.Generic.List[string]
    for ($i = $startIdx; $i -lt $lines.Length; $i++) {
        $line = $lines[$i]
        if ($line -match '^##\s+' -or $line -match '^---\s*$') {
            break
        }
        $section.Add($line)
    }

    while ($section.Count -gt 0 -and [string]::IsNullOrWhiteSpace($section[0])) {
        $section.RemoveAt(0)
    }
    while ($section.Count -gt 0 -and [string]::IsNullOrWhiteSpace($section[$section.Count - 1])) {
        $section.RemoveAt($section.Count - 1)
    }

    if ($section.Count -eq 0) {
        return $null
    }

    return ($section -join "`n")
}

$zhSection = Get-ChangelogSection -FilePath (Join-Path $repoRoot "CHANGELOG.md") -Tag $versionTag
$enSection = Get-ChangelogSection -FilePath (Join-Path $repoRoot "CHANGELOG.en.md") -Tag $versionTag

$parts = New-Object System.Collections.Generic.List[string]

if (-not [string]::IsNullOrWhiteSpace($zhSection)) {
    $parts.Add("## 更新日志 (简体中文)`n`n$zhSection")
} else {
    Write-Warning "CHANGELOG.md 中未找到 $versionTag 章节。"
}

if (-not [string]::IsNullOrWhiteSpace($enSection)) {
    $parts.Add("## Changelog (English)`n`n$enSection")
} else {
    Write-Warning "CHANGELOG.en.md 中未找到 $versionTag 章节。"
}

$downloadNotes = @"
### 下载说明 / Download Notes

- **``DeskWithoutBorders-$versionTag-x64-full.zip``**（推荐 / Recommended）：自包含完整版，自带 .NET 10 LTS 运行库，Windows 10/11 x64 解压即用。 / Self-contained with .NET 10 LTS runtime; extract and run on Windows 10/11 x64.
- **``DeskWithoutBorders-$versionTag-x64-lite.zip``**：精简版，需提前安装 [.NET 10.0 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0)。 / Compact build; requires .NET 10.0 Desktop Runtime (x64).
- **``DeskWithoutBorders-$versionTag-SHA256SUMS.txt``**：SHA-256 完整性校验文件（可使用 ``Get-FileHash <zip> -Algorithm SHA256`` 核对）。 / SHA-256 checksums for verifying archive integrity.
"@
$parts.Add($downloadNotes.TrimEnd())

$body = ($parts -join "`n`n---`n`n") + "`n"

$resolvedOut = if ([System.IO.Path]::IsPathRooted($OutputPath)) {
    $OutputPath
} else {
    Join-Path $repoRoot $OutputPath
}

$outDir = Split-Path -Parent $resolvedOut
if (-not [string]::IsNullOrWhiteSpace($outDir) -and -not (Test-Path -LiteralPath $outDir)) {
    New-Item -ItemType Directory -Path $outDir -Force | Out-Null
}

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText($resolvedOut, $body, $utf8NoBom)

Write-Host "Generated bilingual release notes for $versionTag -> $resolvedOut" -ForegroundColor Green

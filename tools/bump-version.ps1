<#
  版本递增脚本（小改动 / 大版本）

  小改动：4.0 -> 4.1
    .\tools\bump-version.ps1 -Part minor -Note "修复 HUD 闪烁"

  大版本：4.x -> 5.0
    .\tools\bump-version.ps1 -Part major -Note "新增多人模式"

  加 -NoPush 只做本地提交和标签，不推送 GitHub。
#>
[CmdletBinding()]
param(
    [ValidateSet('minor', 'major')]
    [string]$Part = 'minor',

    [Parameter(Mandatory = $true)]
    [string]$Note,

    [switch]$NoPush
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$versionPath = Join-Path $repo 'VERSION'
$settingsPath = Join-Path $repo 'ProjectSettings\ProjectSettings.asset'
$changelogPath = Join-Path $repo 'CHANGELOG.md'
$readmePath = Join-Path $repo 'README.md'
$utf8 = New-Object System.Text.UTF8Encoding($false)

if (-not (Test-Path $versionPath)) { throw "找不到 $versionPath" }

$old = ([IO.File]::ReadAllText($versionPath)).Trim()
if ($old -notmatch '^(\d+)\.(\d+)$') { throw "VERSION 格式应为 主.次，当前是：$old" }

$major = [int]$Matches[1]
$minor = [int]$Matches[2]
if ($Part -eq 'major') {
    $major++
    $minor = 0
} else {
    $minor++
}
$new = "${major}.${minor}"
$today = (Get-Date).ToString('yyyy-MM-dd')

[IO.File]::WriteAllText($versionPath, "$new`n", $utf8)

if (Test-Path $settingsPath) {
    $text = [IO.File]::ReadAllText($settingsPath)
    $text = [regex]::Replace($text, '(?m)^(\s*bundleVersion:\s*)\S+\s*$', ('${1}' + $new))
    [IO.File]::WriteAllText($settingsPath, $text, $utf8)
} else {
    Write-Warning "没找到 ProjectSettings.asset，跳过 bundleVersion"
}

if (Test-Path $changelogPath) {
    $cl = [IO.File]::ReadAllText($changelogPath)
    $entry = "## v$new —— $today`r`n`r`n- $Note`r`n`r`n"
    $idx = $cl.IndexOf('## v')
    if ($idx -ge 0) {
        $cl = $cl.Insert($idx, $entry)
    } else {
        $cl = $cl.TrimEnd() + "`r`n`r`n" + $entry
    }
    [IO.File]::WriteAllText($changelogPath, $cl, $utf8)
}

if (Test-Path $readmePath) {
    $rd = [IO.File]::ReadAllText($readmePath)
    $rd = [regex]::Replace($rd, '(?m)^当前版本：\*\*v\d+\.\d+\*\*(（\d{4}-\d{2}-\d{2}）)?', "当前版本：**v$new**（$today）")
    [IO.File]::WriteAllText($readmePath, $rd, $utf8)
}

Push-Location $repo
try {
    git add -A
    if ($LASTEXITCODE -ne 0) { throw 'git add 失败' }

    git commit -m "v${new}: $Note"
    if ($LASTEXITCODE -ne 0) { throw 'git commit 失败' }

    git tag -a "v$new" -m "v${new}: $Note"
    if ($LASTEXITCODE -ne 0) { throw "git tag v$new 失败" }

    if (-not $NoPush) {
        git push origin main
        if ($LASTEXITCODE -ne 0) { throw 'git push main 失败' }

        git push origin "v$new"
        if ($LASTEXITCODE -ne 0) { throw "git push v$new 失败" }

        $gh = (Get-Command gh -ErrorAction SilentlyContinue).Source
        if (-not $gh -and (Test-Path 'C:\Program Files\GitHub CLI\gh.exe')) {
            $gh = 'C:\Program Files\GitHub CLI\gh.exe'
        }
        if ($gh) {
            & $gh release create "v$new" --title "v$new $Note" --notes-from-tag
            if ($LASTEXITCODE -ne 0) { Write-Warning "gh release create v$new 失败：标签已推，Release 可稍后手动补" }
        } else {
            Write-Warning '未找到 gh，跳过 GitHub Release 创建'
        }
    }
} finally {
    Pop-Location
}

Write-Host "已发布 v$new"

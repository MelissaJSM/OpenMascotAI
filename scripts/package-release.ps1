<#
.SYNOPSIS
  Builds/ 포터블 빌드 → GitHub Release 첨부용 zip + .sha256 (스펙 2026-08-21 §1, 허용 목록 2026-09-29 R5).
.DESCRIPTION
  클라 zip은 허용 목록만 담는다 — exe·런타임 DLL·크래시 핸들러·version.txt·D3D12/·OpenMascotAI_Data/(ARM64 플러그인·
  키워드 모델 제외)·CharacterPacks/, 그리고 저장소 루트에 있으면 THIRD_PARTY_NOTICES.md·LICENSE. 빌드 폴더에 쌓이는
  개발자 개인 데이터(Jarvis/·settings*.json·Characters/)·옛 빌드(stream_check/·LuciaProject*)·디버그 배치 파일은
  목록에 없으므로 자동으로 빠진다(제외 목록 방식은 새로 생긴 폴더를 놓쳤다).
  빌드 신선도: exe 옆 version.txt(Editor/PlayerBuild가 빌드 뒤 기록)가 없거나 릴리스 버전과 다르면 멈춘다.
  서버 zip은 git이 추적하는 서버 파일에서 tests/·devtools/·docs/·CLAUDE.md를 뺀다(G8 — 업데이트 때 기존 설치본에서
  그 파일들이 지워지는 것이 의도). 저장소 루트의 고지 파일(THIRD_PARTY_NOTICES.md·LICENSE)도 클라 zip처럼 zip 루트에 넣는다
  (묶음 S10 — ffmpeg.zip 등 서버가 받는 자산의 GPL 고지). 서버 폴더에 같은 이름이 있으면(LICENSE — 같은 MIT 본문) 그쪽 하나만
  넣고, 고지 파일도 release-manifest.json에 실려 업데이트로 설치본에 들어간다. 엔트리 이름은 UTF-8(한글 캐릭터 파일명 보존),
  구분자는 '/'.
  도트 소싱(. .\scripts\package-release.ps1)하면 함수·목록만 싣고 끝난다 — 허용 목록 판정을 가짜 폴더로 시험할 때 쓴다.
.EXAMPLE
  .\scripts\package-release.ps1                     # 버전 = ProjectSettings.asset 의 bundleVersion
  .\scripts\package-release.ps1 -Version 1.2.6      # 버전 지정
#>
param(
  [string]$BuildDir = (Join-Path $PSScriptRoot "..\OpenMascotAI_Client\Builds"),
  [string]$OutDir   = (Join-Path $PSScriptRoot "..\dist"),
  [string]$Version  = ""
)

# ── 허용 목록 (R5) ───────────────────────────────────────────────────────────────
# 빌드 폴더 루트에서 담는 파일 — Unity IL2CPP 플레이어 런타임 + 버전 표식(Intro/Model/ReleaseLayout.VersionFileName).
$ClientRootFiles = @('OpenMascotAI.exe', 'UnityPlayer.dll', 'GameAssembly.dll', 'baselib.dll', 'UnityCrashHandler64.exe', 'version.txt')
# 빌드 폴더 루트에서 통째로 담는 폴더.
$ClientRootDirs = @('D3D12', 'OpenMascotAI_Data', 'CharacterPacks')
# 위 폴더 안에서도 빼는 곳 — ReleaseLayout.PrunedBuildDirs와 같다(PlayerBuild가 빌드 뒤 지우지만, 옛 빌드 폴더를 대비해 한 번 더).
$ClientExcludedDirs = @('OpenMascotAI_Data/Plugins/ARM64', 'OpenMascotAI_Data/StreamingAssets/Keyword')
# 위 폴더 안에서 빼는 파일 — ReleaseLayout.PrunedBuildFiles와 같다(빌드한 PC 이름이 적힌 build_info).
$ClientExcludedFiles = @('OpenMascotAI_Data/StreamingAssets/build_info')
# 저장소 루트에서 복사해 zip 루트에 넣는 고지 파일(없으면 건너뜀).
$RepoNoticeFiles = @('THIRD_PARTY_NOTICES.md', 'LICENSE')
# 서버 zip에서 빼는 추적 파일(G8) — 폴더 접두어와 루트 파일.
$ServerExcludedPrefixes = @('tests/', 'devtools/', 'docs/')
$ServerExcludedFiles = @('CLAUDE.md')
# exe 옆 버전 표식 파일 이름(Intro/Model/ReleaseLayout.VersionFileName).
$VersionFileName = 'version.txt'

function Test-ClientExcludedPath {
  <# .SYNOPSIS 빌드 폴더 기준 '/' 상대경로가 제외 폴더(ARM64·Keyword) 안이거나 제외 파일(build_info)인가. #>
  param([Parameter(Mandatory)][string]$Rel)
  foreach ($x in $ClientExcludedDirs) {
    if ($Rel -ieq $x -or $Rel.StartsWith("$x/", [System.StringComparison]::OrdinalIgnoreCase)) { return $true }
  }
  foreach ($f in $ClientExcludedFiles) { if ($Rel -ieq $f) { return $true } }
  return $false
}

function Add-ClientDirEntries {
  <# .SYNOPSIS 폴더를 재귀로 훑어 파일과 빈 폴더를 엔트리 목록에 더한다(상대경로는 이름을 이어 붙여 만든다 — 8.3 짧은 경로와 섞여도 안전). #>
  param([string]$DirPath, [string]$Rel, [System.Collections.Generic.List[object]]$Into)
  $children = @(Get-ChildItem -LiteralPath $DirPath -Force)
  if ($children.Count -eq 0) {
    $Into.Add([pscustomobject]@{ Source = $DirPath; Entry = "$Rel/"; IsDir = $true })
    return
  }
  foreach ($c in $children) {
    $childRel = "$Rel/$($c.Name)"
    if (Test-ClientExcludedPath $childRel) { continue }
    if ($c.PSIsContainer) { Add-ClientDirEntries -DirPath $c.FullName -Rel $childRel -Into $Into }
    else { $Into.Add([pscustomobject]@{ Source = $c.FullName; Entry = $childRel; IsDir = $false }) }
  }
}

function Get-ClientReleaseEntries {
  <# .SYNOPSIS 클라 zip에 담을 엔트리(Source 전체 경로·Entry '/' 상대경로·IsDir) — 허용 목록만, 빌드 폴더의 나머지는 모두 뺀다. #>
  param([Parameter(Mandatory)][string]$BuildDir, [string]$RepoRoot = "")
  $list = New-Object 'System.Collections.Generic.List[object]'
  foreach ($f in $ClientRootFiles) {
    $p = Join-Path $BuildDir $f
    if (Test-Path -LiteralPath $p -PathType Leaf) { $list.Add([pscustomobject]@{ Source = $p; Entry = $f; IsDir = $false }) }
  }
  foreach ($d in $ClientRootDirs) {
    $p = Join-Path $BuildDir $d
    if (Test-Path -LiteralPath $p -PathType Container) { Add-ClientDirEntries -DirPath $p -Rel $d -Into $list }
  }
  if ($RepoRoot) {
    foreach ($n in $RepoNoticeFiles) {
      $p = Join-Path $RepoRoot $n
      if (Test-Path -LiteralPath $p -PathType Leaf) { $list.Add([pscustomobject]@{ Source = $p; Entry = $n; IsDir = $false }) }
    }
  }
  return ,$list
}

function Get-ClientSkippedTopLevel {
  <# .SYNOPSIS 빌드 폴더 루트에서 허용 목록 밖이라 빠지는 이름들(패키징 로그용). #>
  param([Parameter(Mandatory)][string]$BuildDir)
  $allowed = @($ClientRootFiles + $ClientRootDirs)
  return @(Get-ChildItem -LiteralPath $BuildDir -Force | Where-Object { $allowed -notcontains $_.Name } | ForEach-Object { $_.Name })
}

function Test-ServerReleasePath {
  <# .SYNOPSIS git ls-files 상대경로('/')가 서버 zip에 들어가는가 — tests/·devtools/·docs/·루트 CLAUDE.md는 뺀다(G8). #>
  param([Parameter(Mandatory)][string]$Rel)
  foreach ($p in $ServerExcludedPrefixes) {
    if ($Rel.StartsWith($p, [System.StringComparison]::OrdinalIgnoreCase)) { return $false }
  }
  foreach ($f in $ServerExcludedFiles) { if ($Rel -ieq $f) { return $false } }
  return $true
}

function Get-ServerReleaseEntries {
  <# .SYNOPSIS 서버 zip에 담을 엔트리(Source 전체 경로·Entry '/' 상대경로) — git 추적 파일 중 Test-ServerReleasePath를 통과하고
     작업 트리에 있는 것(정렬)과, 저장소 루트의 고지 파일($RepoNoticeFiles)을 zip 루트에. 서버 폴더에 같은 이름이 이미 있으면
     (서버 LICENSE) 그쪽을 두고 루트 사본은 넣지 않는다 — 같은 이름 엔트리가 둘이 되지 않게. 고지 파일이 없으면 건너뛴다. #>
  param([Parameter(Mandatory)][string]$ServerRoot, [string[]]$TrackedFiles = @(), [string]$RepoRoot = "")
  $list = New-Object 'System.Collections.Generic.List[object]'
  foreach ($rel in @($TrackedFiles | Where-Object { $_ -and (Test-ServerReleasePath $_) } | Sort-Object)) {
    $full = Join-Path $ServerRoot $rel
    if (Test-Path -LiteralPath $full -PathType Leaf) { $list.Add([pscustomobject]@{ Source = $full; Entry = $rel }) }   # 추적되지만 작업 트리에 없는 파일은 건너뜀
  }
  if ($RepoRoot) {
    foreach ($n in $RepoNoticeFiles) {
      if (@($list | Where-Object { $_.Entry -ieq $n }).Count -gt 0) { continue }
      $p = Join-Path $RepoRoot $n
      if (Test-Path -LiteralPath $p -PathType Leaf) { $list.Add([pscustomobject]@{ Source = $p; Entry = $n }) }
    }
  }
  return ,$list
}

function New-ServerReleaseZip {
  <# .SYNOPSIS 엔트리를 zip(UTF-8 엔트리명)에 담고 release-manifest.json(경로·sha256·크기 — 업데이트 적용기가 이 목록만 덮어쓰고
     검증한다)을 더한다. 매니페스트에 실은 파일 수를 돌려준다. #>
  param([Parameter(Mandatory)]$Entries, [Parameter(Mandatory)][string]$ZipPath, [Parameter(Mandatory)][string]$Version)
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  Add-Type -AssemblyName System.IO.Compression
  $manifestEntries = @()
  if (Test-Path -LiteralPath $ZipPath) { Remove-Item -LiteralPath $ZipPath -Force }
  $szip = [System.IO.Compression.ZipFile]::Open($ZipPath, [System.IO.Compression.ZipArchiveMode]::Create, [System.Text.Encoding]::UTF8)
  try {
    foreach ($e in $Entries) {
      $h = (Get-FileHash -LiteralPath $e.Source -Algorithm SHA256).Hash.ToLowerInvariant()
      $manifestEntries += [ordered]@{ path = $e.Entry; sha256 = $h; size = (Get-Item -LiteralPath $e.Source).Length }
      [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($szip, $e.Source, $e.Entry, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
    $manifest = [ordered]@{ version = $Version; files = @($manifestEntries) } | ConvertTo-Json -Depth 4 -Compress
    $entry = $szip.CreateEntry("release-manifest.json")
    $w = New-Object System.IO.StreamWriter($entry.Open(), (New-Object System.Text.UTF8Encoding($false)))
    try { $w.Write($manifest) } finally { $w.Dispose() }
  }
  finally { $szip.Dispose() }
  return $manifestEntries.Count
}

function Read-BuildVersion {
  <# .SYNOPSIS exe 옆 version.txt의 버전(첫 비어 있지 않은 줄) — 파일이 없으면 $null. #>
  param([Parameter(Mandatory)][string]$BuildDir)
  $p = Join-Path $BuildDir $VersionFileName
  if (-not (Test-Path -LiteralPath $p -PathType Leaf)) { return $null }
  foreach ($line in [System.IO.File]::ReadAllLines($p)) {
    $v = $line.Trim().Trim([char]0xFEFF).Trim()
    if ($v) { return $v }
  }
  return ""
}

function Assert-BuildVersion {
  <# .SYNOPSIS 빌드 신선도 — version.txt가 없거나 릴리스 버전과 다르면 "다시 빌드하라"로 멈춘다. #>
  param([Parameter(Mandatory)][string]$BuildDir, [Parameter(Mandatory)][string]$Version)
  $built = Read-BuildVersion -BuildDir $BuildDir
  if ($null -eq $built) {
    throw "$VersionFileName 없음: $BuildDir — 옛 빌드일 수 있다. Unity에서 PlayerBuild.Win64(메뉴 Tools/OpenMascotAI/Build Player (Win64))로 다시 빌드한 뒤 실행"
  }
  if ($built -ne $Version) {
    throw "빌드 버전 불일치: $VersionFileName=$built, 릴리스=$Version — PlayerBuild.Win64로 다시 빌드한 뒤 실행"
  }
}

# 도트 소싱이면 함수·목록만 싣고 끝낸다(시험용).
if ($MyInvocation.InvocationName -eq '.') { return }

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.IO.Compression

if (-not $Version) {
  $ps = Join-Path $PSScriptRoot "..\OpenMascotAI_Client\ProjectSettings\ProjectSettings.asset"
  $m = Select-String -Path $ps -Pattern '^\s*bundleVersion:\s*(\S+)' | Select-Object -First 1
  if (-not $m) { throw "bundleVersion을 찾지 못함: $ps" }
  $Version = $m.Matches[0].Groups[1].Value
}
$Version  = $Version.TrimStart('v','V')

# 서버 버전 원천(Core/__version__.py)과 일치해야 한다 — 릴리스 태그 하나로 클라·서버 zip을 묶는다(스펙 §1).
$verPy = Join-Path $PSScriptRoot "..\OpenMascotAI_Server\Core\__version__.py"
$mv = Select-String -Path $verPy -Pattern '__version__\s*=\s*"([^"]+)"' | Select-Object -First 1
if (-not $mv) { throw "서버 __version__ 을 찾지 못함: $verPy" }
$serverVersion = $mv.Matches[0].Groups[1].Value
if ($serverVersion -ne $Version) { throw "버전 불일치: 클라 bundleVersion=$Version, 서버 __version__=$serverVersion — 둘을 같게 맞추고 다시 실행" }

$BuildDir = (Resolve-Path $BuildDir).Path
if (-not (Test-Path (Join-Path $BuildDir "OpenMascotAI.exe"))) { throw "OpenMascotAI.exe 없음: $BuildDir" }
Assert-BuildVersion -BuildDir $BuildDir -Version $Version
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path

New-Item -ItemType Directory -Force $OutDir | Out-Null
$OutDir  = (Resolve-Path $OutDir).Path
$zipName = "OpenMascotAI-v$Version-win64.zip"
$zipPath = Join-Path $OutDir $zipName

# 1) 허용 목록 엔트리 — 빌드 폴더의 나머지(개인 데이터·옛 빌드·디버그 파일)는 담지 않는다.
$entries = Get-ClientReleaseEntries -BuildDir $BuildDir -RepoRoot $repoRoot
if (-not ($entries | Where-Object { $_.Entry -eq 'OpenMascotAI.exe' })) { throw "허용 목록에 exe가 없음 — 목록 확인" }
$skipped = Get-ClientSkippedTopLevel -BuildDir $BuildDir
if ($skipped.Count -gt 0) { Write-Host "    제외(허용 목록 밖): $($skipped -join ', ')" }

# 2) zip — exe가 zip 루트. UTF-8 엔트리명.
# NOTE: Windows PowerShell 5.1(.NET Framework)의 ZipFile.CreateFromDirectory는 엔트리 이름 구분자로
# '\'(백슬래시)를 그대로 남긴다(.NET Framework 버그 — .NET Core/5+에서는 '/'). ZIP 스펙(APPNOTE)은
# 항상 '/'를 요구하며, 클라이언트/타 플랫폼 압축 해제기가 백슬래시를 디렉터리 구분자로 인식하지
# 못할 수 있다. 그래서 파일 단위로 엔트리를 만들며 구분자를 '/'로 강제한다(엔트리 이름은 목록이 이미 '/').
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
$zip = [System.IO.Compression.ZipFile]::Open($zipPath, [System.IO.Compression.ZipArchiveMode]::Create, [System.Text.Encoding]::UTF8)
try {
  foreach ($e in $entries) {
    if ($e.IsDir) { $zip.CreateEntry($e.Entry) | Out-Null }   # 빈 폴더도 담는다
    else { [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $e.Source, $e.Entry, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null }
  }
}
finally {
  $zip.Dispose()
}

# 3) sha256 — sha256sum 형식 "<hex>  <파일명>" (클라이언트는 첫 토큰만 읽는다)
$hash = (Get-FileHash $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
[System.IO.File]::WriteAllText("$zipPath.sha256", "$hash  $zipName`n", (New-Object System.Text.UTF8Encoding($false)))

# ── 서버 zip: git이 추적하는 서버 파일(tests/·devtools/·docs/·CLAUDE.md 제외) + 루트 고지 파일 + release-manifest.json (스펙 §1, G8, S10) ──
$serverRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\OpenMascotAI_Server")).Path
$serverZipName = "OpenMascotAI-server-v$Version.zip"
$serverZipPath = Join-Path $OutDir $serverZipName
$files = & git -C $serverRoot ls-files
if ($LASTEXITCODE -ne 0 -or -not $files) { throw "git ls-files 실패 — 서버 파일 목록을 얻지 못함" }
$serverEntries = Get-ServerReleaseEntries -ServerRoot $serverRoot -TrackedFiles @($files) -RepoRoot $repoRoot
$serverNotices = @($serverEntries | Where-Object { $RepoNoticeFiles -icontains $_.Entry } | ForEach-Object { $_.Entry })
Write-Host "    서버: 추적 $(@($files).Count)개 중 담는 것 $($serverEntries.Count)개 (tests/·devtools/·docs/·CLAUDE.md 제외, zip 루트 고지: $($serverNotices -join '·'))"
foreach ($n in $RepoNoticeFiles) {
  if ($serverNotices -inotcontains $n) { Write-Warning "서버 zip에 $n 없음 — 저장소 루트에 그 파일이 있는지 확인" }
}
$serverCount = New-ServerReleaseZip -Entries $serverEntries -ZipPath $serverZipPath -Version $Version
$shash = (Get-FileHash $serverZipPath -Algorithm SHA256).Hash.ToLowerInvariant()
[System.IO.File]::WriteAllText("$serverZipPath.sha256", "$shash  $serverZipName`n", (New-Object System.Text.UTF8Encoding($false)))
Write-Host "OK  $serverZipPath  ($([math]::Round((Get-Item $serverZipPath).Length / 1MB, 1))MB, $serverCount files)"
Write-Host "    $serverZipPath.sha256  $shash"

$size = [math]::Round((Get-Item $zipPath).Length / 1MB)
Write-Host "OK  $zipPath  (${size}MB, $($entries.Count) entries)"
Write-Host "    $zipPath.sha256  $hash"
$global:LASTEXITCODE = 0   # git 등 네이티브 명령의 종료 코드가 세션에 남지 않게
Write-Host "다음: GitHub Release 'v$Version' 을 만들고 네 파일(클라 zip/sha256 + 서버 zip/sha256)을 첨부한다 (테스트는 프리릴리스로 — latest 에 안 잡힌다)."

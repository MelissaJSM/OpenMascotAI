<#
.SYNOPSIS
  dist 의 릴리스 자산 4개를 GitHub 릴리스 v<버전> 으로 올리고 확인한다(스펙 2026-12-02 release-1.0.0 §3-2). gh(GitHub CLI) 필요.
.DESCRIPTION
  올리기(-Promote 없이):
    1) 검사 — 자산 4개(package-release.ps1 이름 규칙)가 dist 에 있음, 각 .sha256 의 첫 토큰 = zip 의 SHA-256 이고 둘째 토큰 = zip 이름,
       릴리스 설명 파일이 비어 있지 않음, gh 로그인, 태그 v<버전> 과 그 릴리스가 원격에 없음, -Target 커밋(기본 HEAD)이 원격 main 에 있음.
       하나라도 어긋나면 아무것도 올리지 않고 멈춘다.
    2) gh release create — -Prerelease 면 프리릴리스(releases/latest 에 잡히지 않아 앱의 업데이트 확인에 안 보인다), 아니면 정식(--latest).
    3) 확인 — API 의 자산 이름·크기·digest 를 로컬과 대조하고, 저장소가 공개면 로그인 없이 받아 해시를 다시 대조한다.
  -Promote: 프리릴리스를 정식(최신)으로 바꾸고, 로그인 없이 releases/latest 가 그 태그인지 확인한다.
  실패하면 어디까지 했는지 출력하고 멈춘다. 지우거나 덮어쓰지 않는다 — 복구는 docs/release-checklist.md 6절.
  도트 소싱하면 함수만 싣고 끝난다(scripts/release/test_release_scripts.py).
.EXAMPLE
  .\scripts\publish-release.ps1 -Version 1.0.0 -NotesFile docs\release-notes\v1.0.0.md -Prerelease
.EXAMPLE
  .\scripts\publish-release.ps1 -Version 1.0.0 -Promote
#>
param(
  [string]$Version = "",
  [string]$NotesFile = "",
  [switch]$Prerelease,
  [switch]$Promote,
  [string]$Target = "",
  [string]$DistDir = (Join-Path $PSScriptRoot "..\dist"),
  [string]$Repo = "MelissaJSM/OpenMascotAI",
  [string]$Gh = "gh"
)

. (Join-Path $PSScriptRoot "release\release-common.ps1")   # Get-NormalizedVersion · Get-ReleaseAssetNames

function Test-Sidecar {
  <# .SYNOPSIS zip 과 그 .sha256 사이드카 대조 → @{ Ok; Reason; Hash }. 사이드카는 sha256sum 꼴 "<hex>  <이름>"(이름 앞 '*' 허용, hex 대소문자 무시). #>
  param([Parameter(Mandatory)][string]$ZipPath, [Parameter(Mandatory)][string]$ShaPath)
  if (-not (Test-Path -LiteralPath $ZipPath -PathType Leaf)) { return [pscustomobject]@{ Ok = $false; Reason = "zip 없음: $ZipPath"; Hash = "" } }
  if (-not (Test-Path -LiteralPath $ShaPath -PathType Leaf)) { return [pscustomobject]@{ Ok = $false; Reason = "사이드카 없음: $ShaPath"; Hash = "" } }
  $hash = (Get-FileHash -LiteralPath $ZipPath -Algorithm SHA256).Hash.ToLowerInvariant()
  $line = @([System.IO.File]::ReadAllLines($ShaPath) | Where-Object { $_.Trim() }) | Select-Object -First 1
  $tokens = @("$line".Trim().TrimStart([char]0xFEFF) -split '\s+')
  if ($tokens.Count -lt 2 -or $tokens[0] -notmatch '^[0-9a-fA-F]{64}$') {
    return [pscustomobject]@{ Ok = $false; Reason = "사이드카 형식이 다름: $ShaPath"; Hash = $hash }
  }
  if ($tokens[0].ToLowerInvariant() -ne $hash) { return [pscustomobject]@{ Ok = $false; Reason = "해시가 다름: $(Split-Path $ZipPath -Leaf)"; Hash = $hash } }
  $name = $tokens[1].TrimStart('*')
  if ($name -ne (Split-Path $ZipPath -Leaf)) { return [pscustomobject]@{ Ok = $false; Reason = "사이드카의 파일 이름이 다름: $name"; Hash = $hash } }
  return [pscustomobject]@{ Ok = $true; Reason = ""; Hash = $hash }
}

function Get-LocalAssets {
  <# .SYNOPSIS dist 의 자산 4개 → 목록(Name·Path·Size·Sha256, 이름 순서는 Get-ReleaseAssetNames). 빠진 파일이나 어긋난 사이드카가 있으면 이유를 모두 모아 던진다. #>
  param([Parameter(Mandatory)][string]$DistDir, [Parameter(Mandatory)][string]$Version)
  $names = Get-ReleaseAssetNames -Version $Version
  $problems = New-Object System.Collections.Generic.List[string]
  $list = New-Object System.Collections.Generic.List[object]
  foreach ($n in $names) {
    $p = Join-Path $DistDir $n
    if (-not (Test-Path -LiteralPath $p -PathType Leaf)) { $problems.Add("파일 없음: $p"); continue }
    $list.Add([pscustomobject]@{ Name = $n; Path = (Resolve-Path -LiteralPath $p).Path; Size = (Get-Item -LiteralPath $p).Length
                                 Sha256 = (Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant() })
  }
  foreach ($zip in @($names | Where-Object { $_ -like '*.zip' })) {
    $z = Join-Path $DistDir $zip
    if ((Test-Path -LiteralPath $z) -and (Test-Path -LiteralPath "$z.sha256")) {
      $r = Test-Sidecar -ZipPath $z -ShaPath "$z.sha256"
      if (-not $r.Ok) { $problems.Add($r.Reason) }
    }
  }
  if ($problems.Count -gt 0) { throw ("릴리스 자산 검사 실패 — " + ($problems -join " / ")) }
  return ,$list
}

function Compare-ReleaseAssets {
  <# .SYNOPSIS 로컬 자산(Name·Size·Sha256)과 API 자산(name·size·digest)을 대조해 문제 문장 목록을 돌려준다(빈 목록 = 일치).
     digest 가 없거나 null 이면 그 자산의 digest 대조만 건너뛴다. 원격에만 있는 자산도 문제로 본다. #>
  param([Parameter(Mandatory)][object[]]$Local, [Parameter(Mandatory)][AllowEmptyCollection()][object[]]$Remote)
  $problems = New-Object System.Collections.Generic.List[string]
  foreach ($l in $Local) {
    $r = @($Remote | Where-Object { $_.name -eq $l.Name }) | Select-Object -First 1
    if ($null -eq $r) { $problems.Add("원격에 없음: $($l.Name)"); continue }
    if ([int64]$r.size -ne [int64]$l.Size) { $problems.Add("크기가 다름: $($l.Name) (로컬 $($l.Size), 원격 $($r.size))") }
    $d = "$($r.digest)"
    if ($d -and $d -ne "sha256:$($l.Sha256)") { $problems.Add("digest 가 다름: $($l.Name) ($d)") }
  }
  foreach ($r in $Remote) {
    if (@($Local | Where-Object { $_.Name -eq $r.name }).Count -eq 0) { $problems.Add("예상 밖 원격 자산: $($r.name)") }
  }
  return ,$problems
}

function Test-NotesFile {
  <# .SYNOPSIS 릴리스 설명 파일이 있고 비어 있지 않으면 그 전체 경로, 아니면 던진다. #>
  param([Parameter(Mandatory)][AllowEmptyString()][string]$Path)
  if (-not $Path -or -not (Test-Path -LiteralPath $Path -PathType Leaf)) { throw "릴리스 설명 파일이 없습니다: '$Path'" }
  if (-not ([System.IO.File]::ReadAllText($Path)).Trim()) { throw "릴리스 설명 파일이 비어 있습니다: $Path" }
  return (Resolve-Path -LiteralPath $Path).Path
}

function Invoke-Gh {
  <# .SYNOPSIS gh 를 실행하고 표준 출력 줄을 돌려준다. 종료 코드가 0 이 아니면 $What 과 함께 던진다. #>
  param([Parameter(Mandatory)][string]$What, [Parameter(Mandatory)][string[]]$GhArgs)
  $out = & $Gh @GhArgs
  if ($LASTEXITCODE -ne 0) { throw "$What 실패(gh 종료 코드 $LASTEXITCODE)" }
  return $out
}

function Test-AnonymousDownload {
  <# .SYNOPSIS 각 자산을 로그인 없이 browser_download_url 로 받아 로컬 해시와 대조 — 문제 문장 목록(빈 목록 = 모두 같음). 받은 파일은 지운다. #>
  param([Parameter(Mandatory)][object[]]$Local, [Parameter(Mandatory)][object[]]$Remote, [Parameter(Mandatory)][string]$WorkDir)
  $ProgressPreference = 'SilentlyContinue'   # 5.1 의 진행 막대는 큰 파일 받기를 크게 늦춘다
  New-Item -ItemType Directory -Force $WorkDir | Out-Null
  $problems = New-Object System.Collections.Generic.List[string]
  foreach ($l in $Local) {
    $r = @($Remote | Where-Object { $_.name -eq $l.Name }) | Select-Object -First 1
    $dst = Join-Path $WorkDir $l.Name
    try {
      Invoke-WebRequest -UseBasicParsing -Uri $r.browser_download_url -OutFile $dst -UserAgent "OpenMascotAI-release-check"
      if ((Get-FileHash -LiteralPath $dst -Algorithm SHA256).Hash.ToLowerInvariant() -ne $l.Sha256) { $problems.Add("받은 파일의 해시가 다름: $($l.Name)") }
    }
    catch { $problems.Add("로그인 없이 받지 못함: $($l.Name) — $($_.Exception.Message)") }
    finally { Remove-Item -LiteralPath $dst -Force -ErrorAction SilentlyContinue }
  }
  return ,$problems
}

# 도트 소싱이면 함수만 싣고 끝낸다(시험용).
if ($MyInvocation.InvocationName -eq '.') { return }

$ErrorActionPreference = "Stop"
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
$v = Get-NormalizedVersion $Version
$tag = "v$v"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path

if ($Promote) {
  Write-Host "1/2 $tag 를 정식(최신) 릴리스로 바꿈"
  Invoke-Gh -What "정식 전환" -GhArgs @("release", "edit", $tag, "--repo", $Repo, "--prerelease=false", "--latest") | Out-Null
  Write-Host "2/2 로그인 없이 releases/latest 확인(최대 2분)"
  $latestTag = ""
  for ($i = 0; $i -lt 12; $i++) {
    try {
      $latestTag = (Invoke-RestMethod -Uri "https://api.github.com/repos/$Repo/releases/latest" -UserAgent "OpenMascotAI-release-check" `
                    -Headers @{ Accept = "application/vnd.github+json" }).tag_name
    } catch { $latestTag = "" }
    if ($latestTag -eq $tag) { break }
    Start-Sleep -Seconds 10
  }
  if ($latestTag -ne $tag) { throw "releases/latest 가 $tag 가 아님(받은 값 '$latestTag') — 저장소가 공개인지, 더 새 정식 릴리스가 있는지 확인" }
  Write-Host "OK  releases/latest = $tag"
  return
}

$notes = Test-NotesFile -Path $NotesFile
$DistDir = (Resolve-Path $DistDir).Path
Write-Host "1/6 자산 검사 — $DistDir"
$local = Get-LocalAssets -DistDir $DistDir -Version $v
Write-Host "2/6 gh 로그인 확인"
Invoke-Gh -What "gh 로그인 확인(먼저 gh auth login)" -GhArgs @("auth", "status") | Out-Null
Write-Host "3/6 태그·릴리스 중복 확인"
$existingTag = & git -C $repoRoot ls-remote --tags origin "refs/tags/$tag"
if ($LASTEXITCODE -ne 0) { throw "git ls-remote 실패" }
if ($existingTag) { throw "태그 $tag 가 이미 원격에 있음 — 같은 버전을 다시 올리지 않는다(docs/release-checklist.md 6절 복구)" }
$prevEap = $ErrorActionPreference; $ErrorActionPreference = 'Continue'   # 5.1: 넘긴 네이티브 stderr 가 Stop 에서 예외가 되지 않게
& $Gh release view $tag --repo $Repo *> $null
$viewCode = $LASTEXITCODE
$ErrorActionPreference = $prevEap
if ($viewCode -eq 0) { throw "릴리스 $tag 가 이미 있음(초안 포함) — gh release view $tag --repo $Repo 로 확인" }
Write-Host "4/6 대상 커밋이 원격 main 에 있는지"
if (-not $Target) { $Target = (& git -C $repoRoot rev-parse HEAD).Trim() }
& git -C $repoRoot fetch -q origin main
if ($LASTEXITCODE -ne 0) { throw "git fetch origin main 실패" }
$remoteMain = (& git -C $repoRoot rev-parse FETCH_HEAD).Trim()
& git -C $repoRoot merge-base --is-ancestor $Target $remoteMain
if ($LASTEXITCODE -ne 0) { throw "대상 커밋 $Target 이 원격 main($remoteMain)에 없음 — main 에 합쳐 푸시한 뒤 다시" }
$kind = if ($Prerelease) { "프리릴리스" } else { "정식" }
Write-Host "5/6 릴리스 만들기 — $tag ($kind, 대상 $Target)"
$createArgs = @("release", "create", $tag) + @($local | ForEach-Object { $_.Path }) +
              @("--repo", $Repo, "--target", $Target, "--title", "OpenMascotAI $tag", "--notes-file", $notes)
if ($Prerelease) { $createArgs += "--prerelease" } else { $createArgs += "--latest" }
Invoke-Gh -What "릴리스 만들기(일부만 올라갔을 수 있다 — gh release view $tag --repo $Repo)" -GhArgs $createArgs | Out-Null
Write-Host "6/6 올라간 자산 확인"
$rel = ((Invoke-Gh -What "릴리스 조회" -GhArgs @("api", "repos/$Repo/releases/tags/$tag")) -join "`n") | ConvertFrom-Json
$problems = Compare-ReleaseAssets -Local $local -Remote @($rel.assets)
if ($problems.Count -gt 0) { throw ("올라간 자산이 로컬과 다름 — " + ($problems -join " / ")) }
$isPrivate = ((Invoke-Gh -What "저장소 공개 여부 조회" -GhArgs @("api", "repos/$Repo", "--jq", ".private")) -join "").Trim()
if ($isPrivate -eq "false") {
  $dl = Test-AnonymousDownload -Local $local -Remote @($rel.assets) -WorkDir (Join-Path ([IO.Path]::GetTempPath()) "omai-release-check")
  if ($dl.Count -gt 0) { throw ("로그인 없이 받기 확인 실패 — " + ($dl -join " / ")) }
  Write-Host "    로그인 없이 받은 4개 파일의 해시가 로컬과 같음"
} else { Write-Host "    저장소가 비공개라 로그인 없이 받기 확인은 건너뜀" }
Write-Host "OK  $($rel.html_url)"

<#
.SYNOPSIS
  dist 의 릴리스 자산 4개를 GitHub 릴리스 v<버전> 으로 올리고 확인한다(스펙 2026-12-02 release-1.0.0 §3-2). gh(GitHub CLI) 필요.
.DESCRIPTION
  올리기(-Promote·-VerifyOnly 없이) — 1~4 가 검사이고, 하나라도 어긋나면 아무것도 올리지 않고 멈춘다:
    1) 자산 4개(package-release.ps1 이름 규칙)가 dist 에 있음, 각 .sha256 의 첫 토큰 = zip 의 SHA-256 이고 둘째 토큰 = zip 이름,
       릴리스 설명 파일이 비어 있지 않음.
    2) gh 로그인.
    3) 태그 v<버전> 이 https://github.com/<-Repo>.git 에 없고 그 릴리스(초안 포함)도 없음 — gh 가 'release not found' 라고 할 때만
       없다고 보고, 다른 오류(네트워크·권한)면 멈춘다.
    4) -Target 커밋(기본 HEAD — 전체 커밋 해시로 풀어 쓴다)이 그 저장소의 main 에 있음.
    5) gh release create — -Prerelease 면 프리릴리스(releases/latest 에 잡히지 않아 앱의 업데이트 확인에 안 보인다), 아니면 정식(--latest).
    6) 확인 — API 의 자산 이름·크기·digest(ASCII 필드만 받는다)를 로컬과 대조하고, 저장소가 공개면 로그인 없이 받아 해시를 다시 대조한다.
  -VerifyOnly: 3~5 를 건너뛰고(만들지 않는다) 이미 있는 릴리스 v<버전> 에 6 만 다시 한다 — 6 에서 실패했을 때 지우지 않고 확인만
    다시 하는 길. 같은 dist 자산이 있어야 한다(설명 파일은 필요 없음). -Promote·-Prerelease 와 함께 쓸 수 없다.
  -Promote: 먼저 릴리스 상태를 읽어 초안이면 멈추고(먼저 게시), 이미 정식이고 최신이면 바꾸지 않는다. 그 밖에는 정식(최신)으로
    바꾼다. 끝으로 로그인 없이 releases/latest 가 그 태그인지 확인한다.
  gh 는 UTF-8 로 내므로 본 흐름 동안 [Console]::OutputEncoding 을 UTF-8 로 두고, 끝나면(실패해도) 원래 값으로 되돌린다.
  실패하면 어디까지 했는지 출력하고 멈춘다. 지우거나 덮어쓰지 않는다 — 복구는 docs/release-checklist.md 6절.
  도트 소싱하면 함수만 싣고 끝난다(scripts/release/test_release_scripts.py — 본 흐름은 가짜 gh 와 로컬 원격으로 시험).
.EXAMPLE
  .\scripts\publish-release.ps1 -Version 1.0.0 -NotesFile docs\release-notes\v1.0.0.md -Prerelease
.EXAMPLE
  .\scripts\publish-release.ps1 -Version 1.0.0 -VerifyOnly

  올리기가 6/6(확인)에서 실패했을 때 — 이미 있는 v1.0.0 을 만들거나 지우지 않고 6 단계 확인만 다시 한다.
.EXAMPLE
  .\scripts\publish-release.ps1 -Version 1.0.0 -Promote
#>
param(
  [string]$Version = "",
  [string]$NotesFile = "",
  [switch]$Prerelease,
  [switch]$Promote,
  [switch]$VerifyOnly,
  [string]$Target = "",
  [string]$DistDir = (Join-Path $PSScriptRoot "..\dist"),
  [string]$Repo = "MelissaJSM/OpenMascotAI",
  [string]$Gh = "gh"
)

. (Join-Path $PSScriptRoot "release\release-common.ps1")   # Get-NormalizedVersion · Get-ReleaseAssetNames

function Test-Sidecar {
  <# .SYNOPSIS zip 과 그 .sha256 사이드카 대조 → @{ Ok; Reason; Hash }. 사이드카는 sha256sum 꼴 "<hex>  <이름>"(이름 앞 '*' 허용, hex 대소문자 무시).
     상대 경로는 PowerShell 위치 기준으로 푼다(.NET 은 프로세스 현재 폴더 기준이라 Set-Location 뒤에는 둘이 다르다). #>
  param([Parameter(Mandatory)][string]$ZipPath, [Parameter(Mandatory)][string]$ShaPath)
  if (-not (Test-Path -LiteralPath $ZipPath -PathType Leaf)) { return [pscustomobject]@{ Ok = $false; Reason = "zip 없음: $ZipPath"; Hash = "" } }
  if (-not (Test-Path -LiteralPath $ShaPath -PathType Leaf)) { return [pscustomobject]@{ Ok = $false; Reason = "사이드카 없음: $ShaPath"; Hash = "" } }
  $ZipPath = (Resolve-Path -LiteralPath $ZipPath).ProviderPath
  $ShaPath = (Resolve-Path -LiteralPath $ShaPath).ProviderPath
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
    $list.Add([pscustomobject]@{ Name = $n; Path = (Resolve-Path -LiteralPath $p).ProviderPath; Size = (Get-Item -LiteralPath $p).Length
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
  <# .SYNOPSIS 릴리스 설명 파일이 있고 비어 있지 않으면 그 전체 경로, 아니면 던진다. 상대 경로는 PowerShell 위치 기준(Test-Sidecar 와 같은 까닭). #>
  param([Parameter(Mandatory)][AllowEmptyString()][string]$Path)
  if (-not $Path -or -not (Test-Path -LiteralPath $Path -PathType Leaf)) { throw "릴리스 설명 파일이 없습니다: '$Path'" }
  $full = (Resolve-Path -LiteralPath $Path).ProviderPath
  if (-not ([System.IO.File]::ReadAllText($full)).Trim()) { throw "릴리스 설명 파일이 비어 있습니다: $full" }
  return $full
}

function Get-PromoteAction {
  <# .SYNOPSIS -Promote 전 판정 — 'edit'(정식·최신으로 바꿈) 또는 'verify'(이미 정식이고 최신 — 바꾸지 않고 확인만). 초안이면 던진다.
     $LatestTag 는 지금 releases/latest 의 태그(정식일 때만 조회, 모르면 빈 값). #>
  param([Parameter(Mandatory)][string]$Tag, [bool]$IsDraft, [bool]$IsPrerelease, [string]$LatestTag = "")
  if ($IsDraft) { throw "릴리스 $Tag 는 초안이라 정식으로 바꾸지 않음 — 먼저 게시(자산을 확인한 뒤 gh release edit $Tag --draft=false)" }
  if (-not $IsPrerelease -and $LatestTag -eq $Tag) { return 'verify' }
  return 'edit'
}

function Invoke-NativeCapture {
  <# .SYNOPSIS 네이티브 명령을 돌려 @{ ExitCode; Out(표준 출력 줄); Err(표준 오류 줄) } 을 돌려준다.
     stderr 는 2>&1 로 받아 ErrorRecord 를 글자로 바꾼다 — 그동안만 ErrorActionPreference 를 Continue 로 둬
     5.1 에서 stderr 한 줄이 Stop 예외가 되지 않게 한다. #>
  param([Parameter(Mandatory)][string]$Exe, [Parameter(Mandatory)][string[]]$ArgList)
  $prevEap = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
  try { $all = @(& $Exe @ArgList 2>&1); $code = $LASTEXITCODE }
  finally { $ErrorActionPreference = $prevEap }
  $isErr = { $_ -is [System.Management.Automation.ErrorRecord] }
  return [pscustomobject]@{ ExitCode = $code
                            Out = @($all | Where-Object { -not (& $isErr) } | ForEach-Object { "$_" })
                            Err = @($all | Where-Object $isErr | ForEach-Object { "$_" }) }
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
if ($VerifyOnly -and ($Promote -or $Prerelease)) { throw "-VerifyOnly 는 -Promote·-Prerelease 와 함께 쓸 수 없습니다(이미 있는 릴리스를 확인만 한다)" }
$v = Get-NormalizedVersion $Version
$tag = "v$v"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).ProviderPath
$remoteUrl = "https://github.com/$Repo.git"   # 태그 확인·main 받기도 -Repo 와 같은 저장소로(origin 이 다른 곳일 수 있다)

# gh 는 UTF-8 로 낸다 — 5.1 은 네이티브 출력을 [Console]::OutputEncoding(한국어 Windows 는 CP949)으로 풀어서
# 한글이 섞인 JSON 이 깨진다. 본 흐름 동안만 UTF-8 로 두고 끝나면(실패해도) 원래 값으로 되돌린다.
$prevOutputEncoding = [Console]::OutputEncoding
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
try {
  if ($Promote) {
    Write-Host "1/3 $tag 상태 확인"
    # gh release view 는 초안도 찾는다(API 의 releases/tags/<태그> 는 초안을 찾지 못한다).
    $state = ((Invoke-Gh -What "릴리스 상태 조회" -GhArgs @("release", "view", $tag, "--repo", $Repo, "--json", "isDraft,isPrerelease",
                                                          "--jq", "{draft: .isDraft, prerelease: .isPrerelease}")) -join "`n") | ConvertFrom-Json
    $latestNow = ""
    if (-not $state.draft -and -not $state.prerelease) {
      $latestNow = ((Invoke-Gh -What "최신 릴리스 조회" -GhArgs @("api", "repos/$Repo/releases/latest", "--jq", ".tag_name")) -join "").Trim()
    }
    $action = Get-PromoteAction -Tag $tag -IsDraft ([bool]$state.draft) -IsPrerelease ([bool]$state.prerelease) -LatestTag $latestNow
    if ($action -eq 'edit') {
      Write-Host "2/3 $tag 를 정식(최신) 릴리스로 바꿈"
      Invoke-Gh -What "정식 전환" -GhArgs @("release", "edit", $tag, "--repo", $Repo, "--prerelease=false", "--latest") | Out-Null
    } else { Write-Host "2/3 $tag 는 이미 정식이고 최신 — 바꾸지 않고 확인만" }
    Write-Host "3/3 로그인 없이 releases/latest 확인(최대 2분)"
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

  if (-not $VerifyOnly) { $notes = Test-NotesFile -Path $NotesFile }
  $DistDir = (Resolve-Path $DistDir).ProviderPath
  Write-Host "1/6 자산 검사 — $DistDir"
  $local = Get-LocalAssets -DistDir $DistDir -Version $v
  Write-Host "2/6 gh 로그인 확인"
  Invoke-Gh -What "gh 로그인 확인(먼저 gh auth login)" -GhArgs @("auth", "status") | Out-Null
  if ($VerifyOnly) {
    Write-Host "3~5/6 건너뜀(-VerifyOnly) — 이미 있는 $tag 를 만들지 않고 확인만"
  } else {
    Write-Host "3/6 태그·릴리스 중복 확인"
    $ls = Invoke-NativeCapture -Exe "git" -ArgList @("-C", $repoRoot, "ls-remote", "--tags", $remoteUrl, "refs/tags/$tag")
    if ($ls.ExitCode -ne 0) { throw "git ls-remote $remoteUrl 실패 — $(@($ls.Err) -join ' ')" }
    if (@($ls.Out | Where-Object { $_.Trim() }).Count -gt 0) {
      throw "태그 $tag 가 이미 원격에 있음 — 같은 버전을 다시 올리지 않는다(docs/release-checklist.md 6절 복구)"
    }
    # gh 는 없는 릴리스에 'release not found'(stderr, 종료 코드 1)를 낸다 — 그것만 '없음'으로 보고, 다른 실패(네트워크·권한)는 멈춘다.
    $view = Invoke-NativeCapture -Exe $Gh -ArgList @("release", "view", $tag, "--repo", $Repo)
    if ($view.ExitCode -eq 0) { throw "릴리스 $tag 가 이미 있음(초안 포함) — gh release view $tag --repo $Repo 로 확인" }
    $viewText = (@($view.Err) + @($view.Out)) -join " / "
    if ($view.ExitCode -ne 1 -or $viewText -notmatch 'release not found') {
      throw "릴리스 존재 여부를 확인하지 못함(네트워크·권한?) — gh 종료 코드 $($view.ExitCode): $viewText"
    }
    Write-Host "4/6 대상 커밋이 원격 main 에 있는지"
    # -Target(기본 HEAD)을 전체 커밋 해시로 푼다 — 짧은 해시·브랜치 이름이 gh 에서 다른 것으로 풀리지 않게.
    if (-not $Target) { $Target = "HEAD" }
    $rp = Invoke-NativeCapture -Exe "git" -ArgList @("-C", $repoRoot, "rev-parse", "--verify", "$Target^{commit}")
    $targetSha = "$(@($rp.Out) | Select-Object -First 1)".Trim()
    if ($rp.ExitCode -ne 0 -or $targetSha -notmatch '^[0-9a-f]{40,64}$') {
      throw "대상 커밋을 찾지 못함: '$Target' — 커밋 해시·브랜치·태그 이름을 확인($(@($rp.Err) -join ' '))"
    }
    $fetch = Invoke-NativeCapture -Exe "git" -ArgList @("-C", $repoRoot, "fetch", "-q", $remoteUrl, "main")
    if ($fetch.ExitCode -ne 0) { throw "git fetch $remoteUrl main 실패 — $(@($fetch.Err) -join ' ')" }
    $remoteMain = "$(@((Invoke-NativeCapture -Exe "git" -ArgList @("-C", $repoRoot, "rev-parse", "FETCH_HEAD")).Out) | Select-Object -First 1)".Trim()
    $mb = Invoke-NativeCapture -Exe "git" -ArgList @("-C", $repoRoot, "merge-base", "--is-ancestor", $targetSha, $remoteMain)
    if ($mb.ExitCode -eq 1) { throw "대상 커밋 $targetSha 이 원격 main($remoteMain)에 없음 — main 에 합쳐 푸시한 뒤 다시" }
    if ($mb.ExitCode -ne 0) { throw "git merge-base 실패 — $(@($mb.Err) -join ' ')" }
    $kind = if ($Prerelease) { "프리릴리스" } else { "정식" }
    Write-Host "5/6 릴리스 만들기 — $tag ($kind, 대상 $targetSha)"
    $createArgs = @("release", "create", $tag) + @($local | ForEach-Object { $_.Path }) +
                  @("--repo", $Repo, "--target", $targetSha, "--title", "OpenMascotAI $tag", "--notes-file", $notes)
    if ($Prerelease) { $createArgs += "--prerelease" } else { $createArgs += "--latest" }
    Invoke-Gh -What "릴리스 만들기(일부만 올라갔을 수 있다 — gh release view $tag --repo $Repo)" -GhArgs $createArgs | Out-Null
    Write-Host "    만들어짐 — 아래 확인이 실패해도 지우지 말고 -VerifyOnly 로 확인만 다시(잘못 올라갔으면 docs/release-checklist.md 6절 복구)"
  }
  Write-Host "6/6 올라간 자산 확인"
  # ASCII 필드만 받는다 — 릴리스 설명(body)·작성자 이름 같은 한글이 섞이지 않게(콘솔 인코딩과 함께 이중 안전장치).
  $relJq = '{html_url, prerelease, draft, assets: [.assets[] | {name, size, digest, browser_download_url}]}'
  $rel = ((Invoke-Gh -What "릴리스 조회" -GhArgs @("api", "repos/$Repo/releases/tags/$tag", "--jq", $relJq)) -join "`n") | ConvertFrom-Json
  $problems = Compare-ReleaseAssets -Local $local -Remote @($rel.assets)
  if ($problems.Count -gt 0) { throw ("올라간 자산이 로컬과 다름 — " + ($problems -join " / ")) }
  $isPrivate = ((Invoke-Gh -What "저장소 공개 여부 조회" -GhArgs @("api", "repos/$Repo", "--jq", ".private")) -join "").Trim()
  if ($isPrivate -eq "false") {
    $dl = Test-AnonymousDownload -Local $local -Remote @($rel.assets) -WorkDir (Join-Path ([IO.Path]::GetTempPath()) "omai-release-check")
    if ($dl.Count -gt 0) { throw ("로그인 없이 받기 확인 실패 — " + ($dl -join " / ")) }
    Write-Host "    로그인 없이 받은 4개 파일의 해시가 로컬과 같음"
  } else { Write-Host "    저장소가 비공개라 로그인 없이 받기 확인은 건너뜀" }
  $relKind = if ($rel.draft) { "초안" } elseif ($rel.prerelease) { "프리릴리스" } else { "정식" }
  Write-Host "OK  $($rel.html_url) ($relKind)"
} finally {
  [Console]::OutputEncoding = $prevOutputEncoding
}

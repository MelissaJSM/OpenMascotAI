<#
.SYNOPSIS
  Builds/ 포터블 빌드 → GitHub Release 첨부용 zip + .sha256 (스펙 2026-08-21 §1).
.DESCRIPTION
  zip 루트에 OpenMascotAI.exe 가 오도록 빌드 폴더를 그대로 담되, dev 전용 폴더·옛 산출물·
  사용자 데이터·업데이트 작업 폴더·로그는 뺀다. 엔트리 이름은 UTF-8(한글 캐릭터 파일명 보존).
.EXAMPLE
  .\scripts\package-release.ps1                     # 버전 = ProjectSettings.asset 의 bundleVersion
  .\scripts\package-release.ps1 -Version 1.2.6      # 버전 지정
#>
param(
  [string]$BuildDir = (Join-Path $PSScriptRoot "..\OpenMascotAI_Client\Builds"),
  [string]$OutDir   = (Join-Path $PSScriptRoot "..\dist"),
  [string]$Version  = ""
)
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

# 제외 — 이름 기준(robocopy /XD /XF). dev 전용·옛 산출물·사용자 데이터·업데이트 작업 폴더·로그.
# 사용자 데이터 폴더는 루트 기준 절대경로로(이름 매칭이 트리 어디서든 걸리지 않게), dev 전용·옛 산출물은 이름 패턴으로.
$excludeDirs  = @('*_BackUpThisFolder_ButDontShipItWithYourGame','*_BurstDebugInformation_DoNotShip','LuciaProject*') + @('Characters','_update','Captures','dist' | ForEach-Object { Join-Path $BuildDir $_ })
# settings_old.json = 설정 마이그레이션 백업(사용자 데이터). error.png 등 루트에 떨어진 잡파일은 개별 지정(*.png는 CharacterPacks 텍스처까지 막으므로 금지).
$excludeFiles = @('LuciaProject*','settings.json','settings_old.json','error.png','*.log')

New-Item -ItemType Directory -Force $OutDir | Out-Null
$OutDir  = (Resolve-Path $OutDir).Path
$zipName = "OpenMascotAI-v$Version-win64.zip"
$zipPath = Join-Path $OutDir $zipName
$staging = Join-Path $env:TEMP ("om-release-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory $staging | Out-Null
# $env:TEMP는 8.3(짧은) 경로일 수 있는데(예: RPIO_D~1) Get-ChildItem의 .FullName은 항상 긴 경로를 반환한다.
# 아래 substring이 두 형태를 섞어 자르면 엔트리 이름이 깨지므로, 실제 경로로 정규화해 둔다.
$staging = (Get-Item -LiteralPath $staging).FullName
try {
  # 1) 필터 복사 (빈 폴더 포함). robocopy 종료 코드 8 이상만 실패.
  & robocopy $BuildDir $staging /E /NFL /NDL /NJH /NJS /NP /XD @excludeDirs /XF @excludeFiles | Out-Null
  if ($LASTEXITCODE -ge 8) { throw "robocopy 실패 (코드 $LASTEXITCODE)" }
  if (-not (Test-Path (Join-Path $staging "OpenMascotAI.exe"))) { throw "스테이징에 exe가 없음 — 제외 규칙 확인" }

  # 2) zip — exe가 zip 루트. UTF-8 엔트리명.
  # NOTE: Windows PowerShell 5.1(.NET Framework)의 ZipFile.CreateFromDirectory는 엔트리 이름 구분자로
  # '\'(백슬래시)를 그대로 남긴다(.NET Framework 버그 — .NET Core/5+에서는 '/'). ZIP 스펙(APPNOTE)은
  # 항상 '/'를 요구하며, 클라이언트/타 플랫폼 압축 해제기가 백슬래시를 디렉터리 구분자로 인식하지
  # 못할 수 있다. 그래서 CreateFromDirectory 대신 파일 단위로 엔트리를 만들며 구분자를 '/'로 강제한다.
  if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
  $zip = [System.IO.Compression.ZipFile]::Open($zipPath, [System.IO.Compression.ZipArchiveMode]::Create, [System.Text.Encoding]::UTF8)
  try {
    Get-ChildItem -LiteralPath $staging -Recurse -File | ForEach-Object {
      $rel = $_.FullName.Substring($staging.Length + 1) -replace '\\', '/'
      [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $_.FullName, $rel, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
    # 빈 폴더도 담는다(robocopy /E가 스테이징에 남겨둔 것과 동일하게).
    Get-ChildItem -LiteralPath $staging -Recurse -Directory | ForEach-Object {
      if (-not (Get-ChildItem -LiteralPath $_.FullName -Force | Select-Object -First 1)) {
        $rel = ($_.FullName.Substring($staging.Length + 1) -replace '\\', '/') + '/'
        $zip.CreateEntry($rel) | Out-Null
      }
    }
  }
  finally {
    $zip.Dispose()
  }

  # 3) sha256 — sha256sum 형식 "<hex>  <파일명>" (클라이언트는 첫 토큰만 읽는다)
  $hash = (Get-FileHash $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
  [System.IO.File]::WriteAllText("$zipPath.sha256", "$hash  $zipName`n", (New-Object System.Text.UTF8Encoding($false)))
}
finally {
  Remove-Item $staging -Recurse -Force -ErrorAction SilentlyContinue
}

# ── 서버 zip: git이 추적하는 서버 파일 + release-manifest.json (스펙 §1) ─────────────────
$serverRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\OpenMascotAI_Server")).Path
$serverZipName = "OpenMascotAI-server-v$Version.zip"
$serverZipPath = Join-Path $OutDir $serverZipName
$files = & git -C $serverRoot ls-files
if ($LASTEXITCODE -ne 0 -or -not $files) { throw "git ls-files 실패 — 서버 파일 목록을 얻지 못함" }
$entries = @()
if (Test-Path $serverZipPath) { Remove-Item $serverZipPath -Force }
$szip = [System.IO.Compression.ZipFile]::Open($serverZipPath, [System.IO.Compression.ZipArchiveMode]::Create, [System.Text.Encoding]::UTF8)
try {
  foreach ($rel in ($files | Sort-Object)) {
    $full = Join-Path $serverRoot $rel
    if (-not (Test-Path -LiteralPath $full -PathType Leaf)) { continue }   # 추적되지만 작업 트리에 없는 파일은 건너뜀
    $h = (Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash.ToLowerInvariant()
    $entries += [ordered]@{ path = $rel; sha256 = $h; size = (Get-Item -LiteralPath $full).Length }
    [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($szip, $full, $rel, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
  }
  $manifest = [ordered]@{ version = $Version; files = @($entries) } | ConvertTo-Json -Depth 4 -Compress
  $entry = $szip.CreateEntry("release-manifest.json")
  $w = New-Object System.IO.StreamWriter($entry.Open(), (New-Object System.Text.UTF8Encoding($false)))
  try { $w.Write($manifest) } finally { $w.Dispose() }
}
finally { $szip.Dispose() }
$shash = (Get-FileHash $serverZipPath -Algorithm SHA256).Hash.ToLowerInvariant()
[System.IO.File]::WriteAllText("$serverZipPath.sha256", "$shash  $serverZipName`n", (New-Object System.Text.UTF8Encoding($false)))
Write-Host "OK  $serverZipPath  ($([math]::Round((Get-Item $serverZipPath).Length / 1MB, 1))MB, $($entries.Count) files)"
Write-Host "    $serverZipPath.sha256  $shash"

$size = [math]::Round((Get-Item $zipPath).Length / 1MB)
Write-Host "OK  $zipPath  (${size}MB)"
Write-Host "    $zipPath.sha256  $hash"
$global:LASTEXITCODE = 0   # robocopy 종료 코드(1=복사함)가 세션에 남지 않게
Write-Host "다음: GitHub Release 'v$Version' 을 만들고 네 파일(클라 zip/sha256 + 서버 zip/sha256)을 첨부한다 (테스트는 프리릴리스로 — latest 에 안 잡힌다)."

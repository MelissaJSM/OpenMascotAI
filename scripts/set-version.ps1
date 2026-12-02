<#
.SYNOPSIS
  클라이언트 bundleVersion 과 서버 __version__ 을 한 번에 바꾼다(스펙 2026-12-02 release-1.0.0 §3-1).
.DESCRIPTION
  -Version 은 x.y.z(앞자리 0 없는 숫자 셋)만 받는다 — 앞의 v 는 뗀다. 두 파일에서 바꿀 줄이 각각 정확히 하나여야 하고,
  하나라도 어긋나면 아무것도 쓰지 않고 멈춘다(두 값이 어긋난 채 남지 않게 둘 다 먼저 계산한 뒤 쓴다).
  줄 끝(CRLF/LF)과 BOM 유무는 그대로 두고, 임시 파일에 쓴 뒤 바꿔치기한다(원자적 쓰기). 두 번째 파일 쓰기가 실패하면
  (예: 읽기 전용) 먼저 쓴 파일을 원래 글로 되돌리고 임시 파일을 남기지 않은 채 그 오류로 멈춘다.
  -Root 는 시험용(기본값 = 이 스크립트가 든 저장소). 도트 소싱하면 함수만 싣고 끝난다(scripts/release/test_release_scripts.py).
.EXAMPLE
  .\scripts\set-version.ps1 -Version 1.0.1
#>
param(
  [string]$Version = "",
  [string]$Root = (Join-Path $PSScriptRoot "..")
)

. (Join-Path $PSScriptRoot "release\release-common.ps1")   # Get-NormalizedVersion

# 버전이 사는 두 파일(저장소 기준)과 그 줄 — 그룹 1 = 앞부분, 그룹 2 = 버전, 그룹 3 = 뒷부분(줄 끝 CR 또는 닫는 따옴표).
$ClientVersionFile    = 'OpenMascotAI_Client/ProjectSettings/ProjectSettings.asset'
$ServerVersionFile    = 'OpenMascotAI_Server/Core/__version__.py'
$ClientVersionPattern = '(?m)^([ \t]*bundleVersion:[ \t]*)(\S+)(\r?)$'
$ServerVersionPattern = '(?m)^(__version__[ \t]*=[ \t]*")([^"\r\n]*)(")'

function Set-VersionInText {
  <# .SYNOPSIS $Text 안에서 $Pattern 에 맞는 줄(정확히 하나)의 버전만 $Version 으로 바꾼 글을 돌려준다. 0개·2개 이상이면 던진다. #>
  param([Parameter(Mandatory)][AllowEmptyString()][string]$Text, [Parameter(Mandatory)][string]$Pattern,
        [Parameter(Mandatory)][string]$Version, [string]$Label = "버전 줄")
  $ms = [regex]::Matches($Text, $Pattern)
  if ($ms.Count -ne 1) { throw "${Label}: 바꿀 줄이 정확히 하나가 아닙니다(찾은 수 $($ms.Count))" }
  $m = $ms[0]
  return $Text.Substring(0, $m.Index) + $m.Groups[1].Value + $Version + $m.Groups[3].Value + $Text.Substring($m.Index + $m.Length)
}

function Read-TextFile {
  <# .SYNOPSIS UTF-8 파일 → @{ Text; Bom }. BOM 은 떼어 Text 에 넣지 않는다(쓸 때 Bom 값으로 되살린다). 잘못된 UTF-8 이면 던진다. #>
  param([Parameter(Mandatory)][string]$Path)
  $bytes = [System.IO.File]::ReadAllBytes($Path)
  $bom = ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)
  $start = if ($bom) { 3 } else { 0 }
  $text = (New-Object System.Text.UTF8Encoding($false, $true)).GetString($bytes, $start, $bytes.Length - $start)
  return [pscustomobject]@{ Text = $text; Bom = $bom }
}

function Write-TextFileAtomic {
  <# .SYNOPSIS $Text 를 UTF-8(Bom 이면 BOM 을 붙여)로 '<Path>.tmp' 에 쓴 뒤 원본과 바꿔치기한다 — 중간에 죽어도 원본은 온전하다.
     실패하면(예: 원본이 읽기 전용이라 바꿔치기가 거부됨) 임시 파일을 지우고 그 오류를 그대로 던진다. #>
  param([Parameter(Mandatory)][string]$Path, [Parameter(Mandatory)][AllowEmptyString()][string]$Text, [bool]$Bom = $false)
  $tmp = "$Path.tmp"
  try {
    [System.IO.File]::WriteAllText($tmp, $Text, (New-Object System.Text.UTF8Encoding($Bom)))
    [System.IO.File]::Replace($tmp, $Path, [NullString]::Value)
  } catch {
    Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
    throw
  }
}

# 도트 소싱이면 함수만 싣고 끝낸다(시험용).
if ($MyInvocation.InvocationName -eq '.') { return }

$ErrorActionPreference = "Stop"
$v = Get-NormalizedVersion $Version
$rootFull = (Resolve-Path $Root).Path
$targets = @(
  @{ Path = (Join-Path $rootFull $ClientVersionFile); Pattern = $ClientVersionPattern; Label = 'bundleVersion' },
  @{ Path = (Join-Path $rootFull $ServerVersionFile); Pattern = $ServerVersionPattern; Label = '__version__' }
)
# 둘 다 먼저 계산 — 하나라도 실패하면 아무 파일도 쓰지 않는다.
$planned = @(foreach ($t in $targets) {
  $f = Read-TextFile -Path $t.Path
  [pscustomobject]@{ Path = $t.Path; Bom = $f.Bom; Original = $f.Text
                     Text = (Set-VersionInText -Text $f.Text -Pattern $t.Pattern -Version $v -Label $t.Label) }
})
# 쓰다가 실패하면 이미 쓴 파일을 원래 글(같은 BOM)로 되돌린 뒤 그 오류를 다시 던진다 — 두 값이 어긋난 채 남지 않게.
$written = New-Object System.Collections.Generic.List[object]
try {
  foreach ($p in $planned) { Write-TextFileAtomic -Path $p.Path -Text $p.Text -Bom $p.Bom; $written.Add($p) }
} catch {
  $failure = $_
  for ($i = $written.Count - 1; $i -ge 0; $i--) {
    $w = $written[$i]
    try { Write-TextFileAtomic -Path $w.Path -Text $w.Original -Bom $w.Bom; Write-Warning "쓰기 실패로 되돌림: $($w.Path)" }
    catch { Write-Warning "되돌리지 못함 — 손으로 원래 버전으로 고칠 것: $($w.Path) ($($_.Exception.Message))" }
  }
  throw $failure
}
Write-Host "버전 $v 로 바꿈 — $ClientVersionFile · $ServerVersionFile"

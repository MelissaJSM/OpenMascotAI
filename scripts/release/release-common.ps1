<#
.SYNOPSIS
  릴리스 스크립트 공통 함수 — 버전 꼴 검사와 릴리스 자산 이름(스펙 2026-12-02 release-1.0.0 §3).
.DESCRIPTION
  scripts/set-version.ps1·scripts/publish-release.ps1 이 도트 소싱한다. param 블록이 없어 불러 온 쪽의 변수를 건드리지 않는다.
  자산 이름은 scripts/package-release.ps1 이 만드는 이름과 같아야 한다(scripts/release/test_release_scripts.py 가 대조).
#>

function Get-NormalizedVersion {
  <# .SYNOPSIS 'v1.2.3'·' 1.2.3 ' → '1.2.3'. x.y.z(앞자리 0 없는 숫자 셋)가 아니면 던진다. #>
  param([Parameter(Mandatory)][AllowEmptyString()][string]$Text)
  $v = $Text.Trim()
  if ($v.StartsWith('v') -or $v.StartsWith('V')) { $v = $v.Substring(1) }
  if ($v -notmatch '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$') { throw "버전은 x.y.z 꼴(숫자 셋)이어야 합니다: '$Text'" }
  return $v
}

function Get-ReleaseAssetNames {
  <# .SYNOPSIS 릴리스 v<버전> 에 붙는 자산 4개 이름 — 캐릭터 앱 zip·사이드카, 서버 zip·사이드카(package-release.ps1 과 같은 규칙). #>
  param([Parameter(Mandatory)][string]$Version)
  $v = Get-NormalizedVersion $Version
  return @("OpenMascotAI-v$v-win64.zip", "OpenMascotAI-v$v-win64.zip.sha256",
           "OpenMascotAI-server-v$v.zip", "OpenMascotAI-server-v$v.zip.sha256")
}

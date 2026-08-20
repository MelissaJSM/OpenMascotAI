# LuciaToastListener.dll 스파이크: PowerShell을 호스트로 리스너를 돌리고,
# PowerShell 자신의 AUMID로 테스트 토스트를 쏜 뒤 DLL이 감지하는지 확인한다.
$ErrorActionPreference = "Stop"
$dllPath = Join-Path $PSScriptRoot "LuciaToastListener.dll"
if (-not (Test-Path $dllPath)) { throw "DLL not found: $dllPath (build.cmd 먼저 실행)" }

$src = @"
using System.Runtime.InteropServices;
public static class LTL {
    [DllImport(@"$dllPath")] public static extern void LTL_Start();
    [DllImport(@"$dllPath")] public static extern int  LTL_GetStatus();
    [DllImport(@"$dllPath")] public static extern int  LTL_Poll(byte[] buf, int bufSize);
    [DllImport(@"$dllPath")] public static extern void LTL_Stop();
}
"@
Add-Type -TypeDefinition $src

[LTL]::LTL_Start()

# 리스너 초기화 대기 (최대 15초)
$status = 0
for ($i = 0; $i -lt 30; $i++) {
    Start-Sleep -Milliseconds 500
    $status = [LTL]::LTL_GetStatus()
    if ($status -ne 0) { break }
}
Write-Host "Listener status: $status  (1=동작중, 2=권한거부, 3=오류)"
if ($status -eq 2) {
    Write-Host "권한 거부됨: Windows 설정 > 개인 정보 및 보안 > 알림 > '알림에 액세스할 수 있는 앱'에서 Windows PowerShell을 허용한 뒤 재실행."
    [LTL]::LTL_Stop(); exit 2
}
if ($status -ne 1) { [LTL]::LTL_Stop(); exit 3 }

# PowerShell의 등록된 AUMID로 테스트 토스트 발사
[Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] | Out-Null
[Windows.Data.Xml.Dom.XmlDocument, Windows.Data.Xml.Dom, ContentType = WindowsRuntime] | Out-Null
$xml = New-Object Windows.Data.Xml.Dom.XmlDocument
$xml.LoadXml('<toast><visual><binding template="ToastGeneric"><text>Lucia Spike</text><text>toast from powershell</text></binding></visual></toast>')
$aumid = '{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe'
[Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier($aumid).Show(
    (New-Object Windows.UI.Notifications.ToastNotification($xml)))
Write-Host "테스트 토스트 발사 완료. 감지 대기..."

# 최대 15초 폴링
$buf = New-Object byte[] 65536
$found = $false
for ($i = 0; $i -lt 30; $i++) {
    Start-Sleep -Milliseconds 500
    $n = [LTL]::LTL_Poll($buf, $buf.Length)
    if ($n -gt 0) {
        $payload = [Text.Encoding]::UTF8.GetString($buf, 0, $n)
        Write-Host "SPIKE OK — 수신: $($payload -replace [char]0x1F, ' | ' -replace [char]0x1E, ' || ')"
        $found = $true
        break
    }
}
[LTL]::LTL_Stop()
if (-not $found) { Write-Host "SPIKE FAILED — 15초 내 감지 실패"; exit 1 }

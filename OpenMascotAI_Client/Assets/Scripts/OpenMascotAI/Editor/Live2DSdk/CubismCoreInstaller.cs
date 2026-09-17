// ──────────────────────────────────────────────────────────────────────────────
// Editor/Live2DSdk/CubismCoreInstaller.cs
// Cubism Core 바이너리 설치기 — 공식 URL(또는 사용자가 받아둔 .unitypackage)에서 패키지를 읽어(UnityPackageReader)
// 플랫폼 폴더만 골라(CubismCorePlan) Assets/Live2D/Cubism/Plugins/ 아래에 쓰고 재판정한다.
// CubismCoreSetupWindow 버튼과 배치 -executeMethod OpenMascotAI.EditorTools.Live2DSdk.CubismCoreInstaller.InstallHeadless가 부른다.
// 같은 패키지를 다시 설치하면 같은 파일을 덮어쓰므로 멱등. 메인 스레드 전용(진행률 창·AssetDatabase).
// EN: Cubism Core installer — downloads (or opens) the SDK .unitypackage, extracts only the platform
//     binary folders into Plugins/, refreshes the AssetDatabase and re-probes. Returns InstallResult
//     instead of throwing. Entry points: setup window buttons and InstallHeadless for batch mode.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace OpenMascotAI.EditorTools.Live2DSdk
{
    /// <summary>설치 시도 결과 — 성공 여부, 사용자에게 보여줄 한·영 메시지, 설치 뒤 재판정한 상태.</summary>
    public struct InstallResult
    {
        /// <summary>설치가 끝나고 dll이 존재하면 true(해시 미검증이어도 true).</summary>
        public bool Ok;
        /// <summary>설치 창 HelpBox·헤드리스 로그에 그대로 쓰는 메시지.</summary>
        public string Message;
        /// <summary>설치 뒤 CubismCoreStatus.Probe 결과.</summary>
        public CubismCoreState State;
    }

    /// <summary>
    /// Core 설치 IO — 공식 URL 다운로드(또는 로컬 파일) → UnityPackageReader → CubismCorePlan → 파일 쓰기 → Refresh → 재판정.
    /// 실패는 예외 대신 InstallResult로 돌려준다(스펙 2026-09-16 live2d-sdk-in-repo §4.1·§4.3).
    /// </summary>
    public static class CubismCoreInstaller
    {
        const string Tag = "[Live2D Core]";

        /// <summary>CubismSdkSpec.DownloadUrl에서 임시 파일로 받아 InstallFromFile에 넘긴다. 임시 파일은 성공·실패와 무관하게 지운다.</summary>
        public static InstallResult InstallFromOfficialUrl()
        {
            var temp = Path.Combine(Path.GetTempPath(), "CubismSdk-" + Path.GetRandomFileName() + ".unitypackage");
            try
            {
                if (!Download(CubismSdkSpec.DownloadUrl, temp, out var err))
                    return Fail("다운로드 실패 / Download failed: " + err + "\n다운로드 페이지에서 BiRP " + CubismSdkSpec.Version +
                                "를 직접 받아 '받아둔 .unitypackage 선택'을 쓰세요. / Download it from the page and use 'Use a downloaded .unitypackage'.");
                return InstallFromFile(temp);
            }
            finally { try { if (File.Exists(temp)) File.Delete(temp); } catch { /* 임시 파일 정리 실패는 무시 */ } }
        }

        /// <summary>
        /// .unitypackage 하나를 읽어 버전 검사 → 플랫폼 폴더 파일만 프로젝트에 쓰기 → Refresh → 재판정.
        /// 쓰기 직전에 각 경로가 Plugins/ 아래로 정규화되는지 다시 확인한다(신뢰할 수 없는 패키지 대비).
        /// 실패 사유는 InstallResult.Message에 담고 예외는 던지지 않는다.
        /// </summary>
        public static InstallResult InstallFromFile(string packagePath)
        {
            List<UnityPackageEntry> entries;
            CubismCorePlanResult plan;
            try
            {
                EditorUtility.DisplayProgressBar("Live2D Cubism Core", "패키지 읽는 중 / Reading package…", 0.5f);
                try
                {
                    using var fs = File.OpenRead(packagePath);
                    entries = UnityPackageReader.Read(fs);
                }
                catch (Exception ex)
                {
                    return Fail("패키지를 읽지 못했습니다(손상되었거나 unitypackage가 아닙니다) / Could not read the package: " + ex.Message);
                }

                plan = CubismCorePlan.Build(entries, CubismSdkSpec.Version, CubismSdkSpec.PluginsRoot, CubismSdkSpec.PlatformFolders);
                if (!plan.Ok) return Fail(Describe(plan));
            }
            finally { EditorUtility.ClearProgressBar(); }

            var root = CubismCoreStatus.ProjectRoot();
            try
            {
                EditorUtility.DisplayProgressBar("Live2D Cubism Core", "설치 중 / Installing…", 0.9f);
                // 2차 방어선 — IsPlatformPath를 통과했더라도 실제로 쓰기 전에 Plugins 아래로 정규화되는지 다시 확인한다.
                var pluginsFull = Path.GetFullPath(Path.Combine(root, CubismSdkSpec.PluginsRoot));
                foreach (var f in plan.Files)   // pathname 정렬이라 부모 폴더가 자식보다 먼저 온다
                {
                    var full = Path.GetFullPath(Path.Combine(root, f.Path));
                    if (!full.StartsWith(pluginsFull, StringComparison.OrdinalIgnoreCase))
                    {
                        EditorUtility.ClearProgressBar();
                        return Fail("패키지에 비정상 경로가 있습니다 / Unsafe path in package: " + f.Path);
                    }
                    if (f.IsFolder) Directory.CreateDirectory(full);
                    else
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(full));
                        File.WriteAllBytes(full, f.Bytes);
                    }
                    if (f.Meta != null) File.WriteAllText(full + ".meta", f.Meta);
                }
            }
            catch (Exception ex)
            {
                EditorUtility.ClearProgressBar();
                return Fail("파일을 쓰지 못했습니다 / Could not write files: " + ex.Message);
            }
            EditorUtility.ClearProgressBar();
            AssetDatabase.Refresh();

            var state = CubismCoreStatus.Probe();
            switch (state)
            {
                case CubismCoreState.Installed:
                    return new InstallResult { Ok = true, State = state, Message = $"설치 완료 — 파일 {plan.Files.Count}개 / Installed {plan.Files.Count} entries ({CubismSdkSpec.Version})." +
                        "\nLive2D가 여전히 안 뜨면 에디터를 재시작하세요 / If Live2D still fails to load, restart the Editor." };
                case CubismCoreState.Unverified:
                    Debug.LogWarning($"{Tag} Core dll 해시가 알려진 {CubismSdkSpec.Version} 빌드와 다릅니다 — Live2D가 재배포했을 수 있습니다.");
                    return new InstallResult { Ok = true, State = state, Message = "설치됨(해시 미검증 — 재배포판일 수 있음) / Installed, but the dll hash differs from the known build." +
                        "\nLive2D가 여전히 안 뜨면 에디터를 재시작하세요 / If Live2D still fails to load, restart the Editor." };
                default:
                    return Fail("설치 뒤에도 Windows x64 dll이 없습니다 / Windows x64 dll still missing after install.");
            }
        }

        /// <summary>CubismCorePlan 실패 사유를 한·영 병기 안내문으로 바꾼다.</summary>
        static string Describe(CubismCorePlanResult plan)
        {
            switch (plan.Error)
            {
                case CubismCorePlanError.NoInfo:
                    return "cubism-info.yml이 없습니다 — Cubism SDK for Unity 패키지가 아닙니다 / Not a Cubism SDK for Unity package.";
                case CubismCorePlanError.WrongVersion:
                    return $"버전 불일치: 패키지는 {plan.FoundVersion}, 필요한 것은 {CubismSdkSpec.Version} (BiRP). URP판이나 다른 버전일 수 있습니다 — BiRP {CubismSdkSpec.Version}를 받으세요. / Version mismatch: got {plan.FoundVersion}, need {CubismSdkSpec.Version} (BiRP).";
                case CubismCorePlanError.Empty:
                    return "패키지에 Core 플랫폼 바이너리가 없습니다 / The package contains no Core platform binaries.";
                default:
                    return plan.Error.ToString();
            }
        }

        /// <summary>실패 결과 생성 — 에러 로그를 남기고 현재 상태를 다시 판정해 담는다.</summary>
        static InstallResult Fail(string message)
        {
            Debug.LogError($"{Tag} {message}");
            return new InstallResult { Ok = false, Message = message, State = CubismCoreStatus.Probe() };
        }

        /// <summary>
        /// 메인 스레드에서 폴링하며 받는다(에디터 도구의 관례 — UnityWebRequest는 네이티브 스레드에서 진행된다).
        /// 취소 가능한 진행률 창을 띄운다.
        /// </summary>
        static bool Download(string url, string destPath, out string error)
        {
            error = null;
            try
            {
                using var req = UnityWebRequest.Get(url);
                req.downloadHandler = new DownloadHandlerFile(destPath) { removeFileOnAbort = true };
                req.timeout = 120;
                var op = req.SendWebRequest();
                try
                {
                    while (!op.isDone)
                    {
                        float p = req.downloadProgress;
                        if (EditorUtility.DisplayCancelableProgressBar("Live2D Cubism Core",
                                $"다운로드 중 / Downloading {CubismSdkSpec.FileName}… {(int)(p * 100)}%", p))
                        {
                            req.Abort();
                            error = "취소됨 / Cancelled";
                            return false;
                        }
                        Thread.Sleep(50);
                    }
                }
                finally { EditorUtility.ClearProgressBar(); }

                if (req.result != UnityWebRequest.Result.Success) { error = req.error; return false; }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        /// <summary>배치 진입점: `-executeMethod OpenMascotAI.EditorTools.Live2DSdk.CubismCoreInstaller.InstallHeadless`. 실패면 종료 코드 1.</summary>
        public static void InstallHeadless()
        {
            var r = InstallFromOfficialUrl();
            Debug.Log($"{Tag} headless: ok={r.Ok} state={r.State} {r.Message}");
            if (Application.isBatchMode) EditorApplication.Exit(r.Ok ? 0 : 1);
        }
    }
}

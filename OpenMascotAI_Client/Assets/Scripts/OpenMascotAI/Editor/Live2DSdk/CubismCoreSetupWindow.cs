// ──────────────────────────────────────────────────────────────────────────────
// Editor/Live2DSdk/CubismCoreSetupWindow.cs
// Cubism Core 설치 안내 EditorWindow — 라이선스 링크·동의 체크박스·다운로드 설치/받아둔 파일 설치 버튼·현재 상태 표시.
// 메뉴 OpenMascotAI/Live2D Cubism Core 설치… (Install Cubism Core) 또는 CubismCoreAutoPrompt가 연다. 실제 설치는 CubismCoreInstaller.
// EN: Editor window for installing the Cubism Core binaries: shows licenses, requires consent, then
//     delegates to CubismCoreInstaller (official download or a local .unitypackage) and displays the result.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEditor;
using UnityEngine;

namespace OpenMascotAI.EditorTools.Live2DSdk
{
    /// <summary>
    /// Core 설치 창 — 동의 체크박스가 켜져야 설치 버튼이 산다(스펙 2026-09-16 live2d-sdk-in-repo §4.2).
    /// 문구는 한·영 병기(복제하는 사람이 한국어 사용자가 아닐 수 있다; Editor는 i18n 스캔 대상이 아니다).
    /// </summary>
    public sealed class CubismCoreSetupWindow : EditorWindow
    {
        bool _agreed;               // 라이선스 동의 체크 — 켜져야 설치 버튼 활성
        string _lastMessage = "";   // 마지막 설치 결과 메시지(HelpBox)
        CubismCoreState _state;     // 마지막 Probe 결과
        Vector2 _scroll;

        /// <summary>유틸리티 창으로 열고(최소 560×460) 상태를 새로 판정한다.</summary>
        [MenuItem("OpenMascotAI/Live2D Cubism Core 설치… (Install Cubism Core)")]
        public static void Open()
        {
            var w = GetWindow<CubismCoreSetupWindow>(utility: true, title: "Live2D Cubism Core");
            w.minSize = new Vector2(560, 460);
            w.Refresh();
            w.Show();
        }

        /// <summary>창이 켜질 때 상태 재판정.</summary>
        void OnEnable() => Refresh();
        /// <summary>창이 포커스를 받을 때 상태 재판정(밖에서 파일을 바꿨을 수 있다).</summary>
        void OnFocus() => Refresh();
        /// <summary>CubismCoreStatus.Probe로 _state 갱신.</summary>
        void Refresh() => _state = CubismCoreStatus.Probe();

        /// <summary>IMGUI 본문 — 안내·라이선스 링크·동의·설치 버튼·상태·결과 메시지를 스크롤 뷰 안에 그린다.</summary>
        void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            GUILayout.Space(8);
            EditorGUILayout.LabelField("Live2D Cubism Core 설치 / Install Live2D Cubism Core", EditorStyles.boldLabel);
            GUILayout.Space(6);
            EditorGUILayout.HelpBox(
                $"이 프로젝트는 Cubism SDK for Unity {CubismSdkSpec.Version} (BiRP)의 Core 바이너리가 필요합니다.\n" +
                "Framework는 저장소에 있지만 Core는 Live2D 배포 조건상 저장소에 넣을 수 없어 Live2D 서버에서 직접 받습니다.\n\n" +
                $"This project needs the Core binaries of Cubism SDK for Unity {CubismSdkSpec.Version} (BiRP).\n" +
                "The Framework is in the repository; the Core cannot be redistributed, so it is downloaded from Live2D directly.",
                MessageType.Info);

            GUILayout.Space(6);
            EditorGUILayout.LabelField("라이선스 / Licenses", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Proprietary Software License (Core)")) Application.OpenURL(CubismSdkSpec.ProprietaryLicenseUrl);
                if (GUILayout.Button("Open Software License (Framework)")) Application.OpenURL(CubismSdkSpec.OpenLicenseUrl);
            }
            EditorGUILayout.LabelField(
                "연 매출 1,000만 엔 이상 사업자는 Cubism SDK Release License가 따로 필요합니다. / Businesses above 10M JPY/yr need a Release License.",
                EditorStyles.wordWrappedMiniLabel);
            if (GUILayout.Button("Release License 안내 / About the Release License", GUILayout.Width(300))) Application.OpenURL(CubismSdkSpec.ReleaseLicenseUrl);

            GUILayout.Space(10);
            _agreed = EditorGUILayout.ToggleLeft("Live2D 사용권 계약에 동의합니다 / I agree to the Live2D license agreements", _agreed);

            GUILayout.Space(8);
            using (new EditorGUI.DisabledScope(!_agreed))
            {
                string primary = _state == CubismCoreState.Missing
                    ? "다운로드·설치 / Download & Install"
                    : "다시 설치 / Reinstall";
                if (GUILayout.Button(primary, GUILayout.Height(32)))
                {
                    Apply(CubismCoreInstaller.InstallFromOfficialUrl());
                    GUIUtility.ExitGUI();
                }

                if (GUILayout.Button("받아둔 .unitypackage 선택… / Use a downloaded .unitypackage"))
                {
                    var path = EditorUtility.OpenFilePanel("Cubism SDK for Unity (BiRP " + CubismSdkSpec.Version + ")", "", "unitypackage");
                    if (!string.IsNullOrEmpty(path))
                    {
                        Apply(CubismCoreInstaller.InstallFromFile(path));
                        GUIUtility.ExitGUI();
                    }
                }
            }
            if (GUILayout.Button("다운로드 페이지 열기 (BiRP " + CubismSdkSpec.Version + ") / Open download page"))
                Application.OpenURL(CubismSdkSpec.DownloadPageUrl);

            GUILayout.Space(10);
            EditorGUILayout.LabelField("상태 / Status: " + Describe(_state), EditorStyles.boldLabel);
            if (!string.IsNullOrEmpty(_lastMessage)) EditorGUILayout.HelpBox(_lastMessage, _lastOk ? MessageType.Info : MessageType.Error);
            EditorGUILayout.EndScrollView();
        }

        bool _lastOk;   // 마지막 설치 결과 성공 여부(HelpBox 종류)

        /// <summary>설치 결과를 창 상태에 반영하고 다시 그린다.</summary>
        void Apply(InstallResult r)
        {
            _lastOk = r.Ok;
            _lastMessage = r.Message;
            _state = r.State;
            Repaint();
        }

        /// <summary>상태 열거값 → 한·영 병기 표시 문구.</summary>
        static string Describe(CubismCoreState s)
        {
            switch (s)
            {
                case CubismCoreState.Installed: return "설치됨 / Installed";
                case CubismCoreState.Unverified: return "설치됨(해시 미검증) / Installed (hash not verified)";
                default: return "없음 — 설치 필요 / Missing — install required";
            }
        }
    }
}

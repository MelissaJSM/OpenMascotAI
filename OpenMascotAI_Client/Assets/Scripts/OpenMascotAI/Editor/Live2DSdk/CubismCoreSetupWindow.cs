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
        bool _agreed;
        string _lastMessage = "";
        CubismCoreState _state;
        Vector2 _scroll;

        [MenuItem("OpenMascotAI/Live2D Cubism Core 설치… (Install Cubism Core)")]
        public static void Open()
        {
            var w = GetWindow<CubismCoreSetupWindow>(utility: true, title: "Live2D Cubism Core");
            w.minSize = new Vector2(560, 460);
            w.Refresh();
            w.Show();
        }

        void OnEnable() => Refresh();
        void OnFocus() => Refresh();
        void Refresh() => _state = CubismCoreStatus.Probe();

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

        bool _lastOk;

        void Apply(InstallResult r)
        {
            _lastOk = r.Ok;
            _lastMessage = r.Message;
            _state = r.State;
            Repaint();
        }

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

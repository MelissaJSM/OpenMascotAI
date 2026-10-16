// ──────────────────────────────────────────────────────────────────────────────
// GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs — 진단용 명령행 인자(partial)
// -settingstab <항목,...> [-settingstabdelay <초>] [-settingstabstep <초>]: 기동 delay초(기본 8) 뒤 설정 창을 열고 항목을 step초(기본 3)
// 간격으로 차례로 보여 준다. 항목 = UISettingEnums.TabsEnum 값이나 이름(옛 이름 별칭 포함 — Settings/SettingsTabNames, 스펙 2026-10-16 character-app-ui §2-4),
// 뒤에 b를 붙이면 그 탭을 맨 아래로, m이면 가운데로 스크롤("6b"·"6m"·"Etcb"). 항목마다 로그 한 줄
// "[DebugArgs] -settingstab <항목> shown rect=x0,y0,x1,y1"(설정 창의 화면 픽셀 사각형, 왼쪽 위 원점)을 남긴다.
// 설명서 스크린샷을 커서·키보드 없이 찍는 용도(스펙 2026-10-07 settings-tab-reorder §4) — 인자가 없으면 아무것도 하지 않는다.
// -logwindow [-logwindowdelay <초>] [-logwindowsettle <초>]: 기동 delay초(기본 8) 뒤 로그 창을 열고 settle초(기본 4 — 서버 목록·세션 목록이 그려질 시간) 뒤 "[DebugArgs] -logwindow shown rect=x0,y0,x1,y1"을 남긴다(설명서 log.png 무인 촬영용).
// 같은 계열: -locdebug(LocDebugProbe)·-uianimdebug.
// EN: Opt-in command-line flags that open the settings window and walk through the listed tabs (optionally scrolled to
//     the bottom), or open the log window (-logwindow), logging the window's screen rect — for unattended manual screenshots.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Globalization;
using OpenMascotAI.GUI.SettingsUi;
using OpenMascotAI.Settings;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.Bootstrap
{
    /// <summary>UiRuntimeBootstrap의 진단 인자 부분(partial) — -settingstab·-logwindow.</summary>
    public static partial class UiRuntimeBootstrap
    {
        /// <summary>설정 창 탭 이름(TabsEnum, 값 순서 — GetValues와 자리가 같다) — -settingstab 항목을 이름·옛 이름으로도 읽는다(SettingsTabNames).</summary>
        static readonly string[] TabNames = Enum.GetNames(typeof(UISettingEnums.TabsEnum));
        /// <summary>TabNames와 같은 자리의 탭 값.</summary>
        static readonly UISettingEnums.TabsEnum[] TabValues = (UISettingEnums.TabsEnum[])Enum.GetValues(typeof(UISettingEnums.TabsEnum));

        /// <summary>명령행에 -settingstab이 있으면 지연 뒤 설정 창을 열어 항목을 차례로 보여 준다. 없으면 아무것도 하지 않는다.</summary>
        static void InstallDebugSettingsTab(GameManager gm, InstallContext ctx)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-settingstab");
            if (i < 0 || i + 1 >= args.Length) return;
            var entries = args[i + 1].Split(',');
            float delay = ArgFloat(args, "-settingstabdelay", 8f), step = ArgFloat(args, "-settingstabstep", 3f);
            if (gm == null || ctx.SettingCtrl == null || ctx.SettingRt == null)
            { Debug.LogWarning("[DebugArgs] -settingstab — 설정 컨트롤러/루트 없음"); return; }
            gm.StartCoroutine(WalkSettingsTabs(ctx.SettingCtrl, ctx.SettingRt, entries, delay, step));
        }

        /// <summary>명령행에 -logwindow가 있으면 지연 뒤 로그 창을 열고 창 사각형을 로그로 남긴다. 없으면 아무것도 하지 않는다.</summary>
        static void InstallDebugLogWindow(GameManager gm, InstallContext ctx)
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-logwindow") < 0) return;
            float delay = ArgFloat(args, "-logwindowdelay", 8f), settle = ArgFloat(args, "-logwindowsettle", 4f);
            if (gm == null || gm.LogController == null || ctx.LogRt == null)
            { Debug.LogWarning("[DebugArgs] -logwindow — 로그 컨트롤러/루트 없음"); return; }
            gm.StartCoroutine(ShowLogWindow(gm.LogController, ctx.LogRt, delay, settle));
        }

        /// <summary>delay초 뒤 로그 창을 열고(이미 열려 있으면 앞으로) settle초 뒤 화면 사각형을 로그로 남긴다.</summary>
        static IEnumerator ShowLogWindow(OpenMascotAI.GUI.Log.LogController log, RectTransform logRt, float delay, float settle)
        {
            yield return new WaitForSecondsRealtime(delay);
            if (log == null) yield break;
            log.OpenOrFocus();
            yield return new WaitForSecondsRealtime(settle);
            Debug.Log($"[DebugArgs] -logwindow shown rect={ScreenRectOf(logRt)}");
        }

        /// <summary>"-이름 값" 꼴의 실수 인자. 없거나 못 읽으면 기본값.</summary>
        static float ArgFloat(string[] args, string name, float fallback)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length && float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : fallback;
        }

        /// <summary>delay초 뒤 설정 창을 열고 항목(탭 번호·이름, b 접미 = 맨 아래로·m = 가운데로 스크롤)을 step초 간격으로 보여 주며 창 사각형을 로그로 남긴다.</summary>
        static IEnumerator WalkSettingsTabs(SettingController settingCtrl, RectTransform settingRt, string[] entries, float delay, float step)
        {
            yield return new WaitForSecondsRealtime(delay);
            foreach (var raw in entries)
            {
                var entry = raw.Trim();
                // 탭 번호·TabsEnum 이름·옛 이름 별칭 + 끝의 b·m — 탭 번호가 바뀌어도 촬영 스크립트가 깨지지 않게 이름으로도 받는다(SettingsTabNames)
                if (!SettingsTabNames.TryParseWalkEntry(entry, TabNames, out var index, out var scrollTo))
                { Debug.LogWarning("[DebugArgs] -settingstab 항목을 읽지 못함: " + raw); continue; }
                if (settingCtrl == null) yield break;
                settingCtrl.OpenAtTab((int)TabValues[index]);
                yield return null; yield return null;   // 레이아웃·페이지 전환이 반영될 두 프레임
                if (scrollTo != SettingsTabScroll.None)
                {
                    var scroll = ActivePageScroll(settingRt);
                    if (scroll != null) { Canvas.ForceUpdateCanvases(); scroll.verticalNormalizedPosition = scrollTo == SettingsTabScroll.Bottom ? 0f : 0.5f; }
                    yield return null; yield return null;
                }
                Debug.Log($"[DebugArgs] -settingstab {entry} shown rect={ScreenRectOf(settingRt)}");
                yield return new WaitForSecondsRealtime(step);
            }
        }

        /// <summary>지금 보이는 설정 페이지의 ScrollRect(ContentArea 아래 활성 자식). 없으면 null.</summary>
        static ScrollRect ActivePageScroll(RectTransform settingRt)
        {
            var area = settingRt.Find("ContentArea");
            if (area == null) return null;
            foreach (Transform page in area)
                if (page.gameObject.activeInHierarchy)
                {
                    var s = page.GetComponent<ScrollRect>();
                    if (s != null) return s;
                }
            return null;
        }

        /// <summary>RectTransform의 화면 픽셀 사각형 "x0,y0,x1,y1"(왼쪽 위 원점, 오버레이 캔버스 기준).</summary>
        static string ScreenRectOf(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            var canvas = rt.GetComponentInParent<Canvas>();
            var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var c in corners)
            {
                var p = RectTransformUtility.WorldToScreenPoint(cam, c);
                x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x);
                y0 = Mathf.Min(y0, Screen.height - p.y); y1 = Mathf.Max(y1, Screen.height - p.y);
            }
            return $"{Mathf.RoundToInt(x0)},{Mathf.RoundToInt(y0)},{Mathf.RoundToInt(x1)},{Mathf.RoundToInt(y1)}";
        }
    }
}

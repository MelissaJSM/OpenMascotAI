// ──────────────────────────────────────────────────────────────────────────────
// GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs — 진단용 명령행 인자(partial)
// -settingstab <항목,...> [-settingstabdelay <초>] [-settingstabstep <초>]: 기동 delay초(기본 8) 뒤 설정 창을 열고 항목을 step초(기본 3)
// 간격으로 차례로 보여 준다. 항목 = UISettingEnums.TabsEnum 값이나 이름(옛 이름 별칭 포함 — Settings/SettingsTabNames, 스펙 2026-10-16 character-app-ui §2-4),
// 뒤에 b를 붙이면 그 탭을 맨 아래로, m이면 가운데로 스크롤("5b"·"5m"·"Etcb"). 2026-10 탭 재구성(11탭)으로 숫자가 바뀌었으니 촬영 스크립트는 이름을 쓴다.
// 지금 보기에서 숨은 고급 전용 탭(개발자 도구 — '고급 설정 보기' 꺼짐)은 열지 않고 로그 한 줄로 건너뛴다(-uiview advanced로 찍는다). 항목마다 로그 한 줄
// "[DebugArgs] -settingstab <항목> shown rect=x0,y0,x1,y1"(설정 창의 화면 픽셀 사각형, 왼쪽 위 원점)을 남긴다.
// 설명서 스크린샷을 커서·키보드 없이 찍는 용도(스펙 2026-10-07 settings-tab-reorder §4) — 인자가 없으면 아무것도 하지 않는다.
// -logwindow [-logwindowdelay <초>] [-logwindowsettle <초>]: 기동 delay초(기본 8) 뒤 로그 창을 열고 settle초(기본 4 — 서버 목록·세션 목록이 그려질 시간) 뒤 "[DebugArgs] -logwindow shown rect=x0,y0,x1,y1"을 남긴다(설명서 log.png 무인 촬영용).
// -mappingwindow [-mappingwindowdelay <초>] [-mappingwindowsettle <초>]: 같은 꼴로 표정·모션 설정 창을 [표정·모션 설정] 버튼과 같은 길로 열고 사각형을 남긴다.
// -characteralert [-characteralertdelay <초>](캐릭터 앱 C4a): 캐릭터 실패 알림을 예시 글(캐릭터 가져오기 실패 — 본문 + '▸ 자세히' 이유)로 띄워 접힌 판·펼친 판의 사각형을 남긴다.
// -uitextdump <파일>(스펙 2026-10-16 character-app-ui §10-1 나): 위 항목을 보여 줄 때마다 그 창의 보이는 글을 모아 파일에 다시 쓴다(GUI/Localize/UiTextDump —
// "settings/<페이지>"·"settings/chrome"·"log"·"mapping", 설정 페이지는 단계 표지 없는 줄도). 보기는 -uiview simple|advanced, 언어는 -uilang ko|en(둘 다 그 실행에서만).
// 같은 계열: -locdebug(LocDebugProbe)·-uianimdebug.
// EN: Opt-in command-line flags that open the settings window and walk through the listed tabs (by number or name, optionally
//     scrolled), or open the log (-logwindow) or mapping (-mappingwindow) window, logging the window's screen rect for unattended
//     screenshots — and, with -uitextdump, writing the visible text of each shown window for the simple-view check.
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
    /// <summary>UiRuntimeBootstrap의 진단 인자 부분(partial) — -settingstab·-logwindow·-mappingwindow·-characteralert·-uitextdump.</summary>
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
            Localize.UiTextDump.Collect("log", logRt);   // -uitextdump가 있을 때만(대화 내용·대화 목록은 사용자 데이터 표지로 빠진다)
        }

        /// <summary>
        /// 명령행에 -mappingwindow가 있으면 지연 뒤 표정·모션 설정 창을 [표정·모션 설정] 버튼과 같은 길(CharacterCardController.OnOpenMapping — 첫 열기면
        /// 설정 창 옆)로 열고 창 사각형을 로그로 남긴다(-logwindow와 같은 꼴, 스펙 2026-10-16 character-app-ui §10-1 나). 없으면 아무것도 하지 않는다.
        /// </summary>
        static void InstallDebugMappingWindow(GameManager gm, InstallContext ctx)
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-mappingwindow") < 0) return;
            float delay = ArgFloat(args, "-mappingwindowdelay", 8f), settle = ArgFloat(args, "-mappingwindowsettle", 4f);
            var card = ctx.SettingRt != null ? ctx.SettingRt.Find("ContentArea/Menu/Viewport/Content/CharacterCard") : null;
            var buttonTr = card != null ? FindByName(card, "MappingButton") : null;
            var button = buttonTr != null ? buttonTr.GetComponent<Button>() : null;
            if (gm == null || button == null || ctx.MappingRt == null)
            { Debug.LogWarning("[DebugArgs] -mappingwindow — [표정·모션 설정] 버튼 또는 그 창 없음"); return; }
            gm.StartCoroutine(ShowMappingWindow(button, ctx.MappingRt, delay, settle));
        }

        /// <summary>delay초 뒤 [표정·모션 설정]을 누른 것처럼 창을 열고 settle초 뒤 화면 사각형을 로그로 남긴다(-uitextdump면 창 글도 모은다).</summary>
        static IEnumerator ShowMappingWindow(Button button, RectTransform mappingRt, float delay, float settle)
        {
            yield return new WaitForSecondsRealtime(delay);
            if (button == null) yield break;
            button.onClick.Invoke();
            yield return new WaitForSecondsRealtime(settle);
            Debug.Log($"[DebugArgs] -mappingwindow shown rect={ScreenRectOf(mappingRt)}");
            Localize.UiTextDump.Collect("mapping", mappingRt);   // -uitextdump가 있을 때만
        }

        /// <summary>
        /// 명령행에 -characteralert가 있으면 지연(-characteralertdelay, 기본 8초) 뒤 캐릭터 실패 알림을 예시 글로 띄우고 접힌 판과 '▸ 자세히'를 펼친 판의 화면 사각형을
        /// 로그로 남긴다(캐릭터 앱 C4a — 알림 판이 자세히만큼 느는지 무인 촬영, -uitextdump면 "alert/character"로 접힌 판의 글도 모은다). 없으면 아무것도 하지 않는다.
        /// </summary>
        static void InstallDebugCharacterAlert(GameManager gm)
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-characteralert") < 0) return;
            if (gm == null) { Debug.LogWarning("[DebugArgs] -characteralert — GameManager 없음"); return; }
            gm.StartCoroutine(ShowCharacterAlert(ArgFloat(args, "-characteralertdelay", 8f)));
        }

        /// <summary>delay초 뒤 알림을 띄우고 1초 뒤 사각형·글(접힌 판), '▸ 자세히'를 펼치고 1초 뒤 사각형(펼친 판)을 남긴다.</summary>
        static IEnumerator ShowCharacterAlert(float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            var failure = OpenMascotAI.Characters.Ui.CharacterUiModel.CardFailure.Import;
            var reason = OpenMascotAI.Localization.Loc.F("moc3 파일이 없어요: {0}", "sample.moc3");   // 캐릭터 라이브러리의 이유와 같은 꼴
            CharacterUi.CharacterAlert.Show(OpenMascotAI.Characters.Ui.CharacterUiModel.FailureTitle(failure),
                OpenMascotAI.Characters.Ui.CharacterUiModel.FailureBody(failure, reason), OpenMascotAI.Characters.Ui.CharacterUiModel.FailureDetail(failure, reason));
            yield return new WaitForSecondsRealtime(1f);
            var panel = CharacterUi.CharacterAlert.Panel();
            if (panel == null) { Debug.LogWarning("[DebugArgs] -characteralert — 알림 팝업 없음"); yield break; }
            Debug.Log($"[DebugArgs] -characteralert shown rect={ScreenRectOf(panel)}");
            Localize.UiTextDump.Collect("alert/character", panel);   // -uitextdump가 있을 때만(펼친 원문은 표지로 빠진다)
            yield return new WaitForSecondsRealtime(1.5f);   // 바깥 촬영이 로그를 읽고 접힌 판을 찍을 시간 — 바로 펼치면 두 장 모두 펼친 판이 된다(2026-10-17)
            var fold = CharacterUi.CharacterAlert.DetailFold();
            if (fold == null) yield break;
            fold.SetExpanded(true);
            yield return new WaitForSecondsRealtime(1f);
            Debug.Log($"[DebugArgs] -characteralert+details shown rect={ScreenRectOf(panel)}");
        }

        /// <summary>
        /// -uitextdump — 지금 보이는 설정 페이지의 글을 "settings/&lt;페이지&gt;"로, 창 틀(메뉴·아래 줄·제목·'고급 설정 보기' 스위치)의 글을 "settings/chrome"으로
        /// 모으고 단계 표지가 없는 줄을 함께 적는다(스펙 2026-10-16 character-app-ui §10-1 나). 고급을 끈 보기(저장값 또는 -uiview simple)에서는 고급 전용 탭
        /// (개발자 도구)을 모으지 않는다 — 기본 화면에 없는 탭이다(메뉴 버튼도 숨는다). 인자가 없으면 아무것도 하지 않는다.
        /// </summary>
        static void DumpSettingsPage(RectTransform settingRt)
        {
            if (!Localize.UiTextDump.Enabled || settingRt == null) return;
            var page = ActivePageName(settingRt);
            if (page == null) return;
            bool simple = !SettingsViewFilter.Advanced;
            if (simple && SettingLevels.TryGetPageLevel(page, out var level) && level != SettingLevel.Basic)
            { Debug.Log("[DebugArgs] -uitextdump — 고급 전용 탭은 기본 보기에서 모으지 않는다: " + page); return; }
            Localize.UiTextDump.Collect("settings/" + page, settingRt.Find("ContentArea/" + page));
            foreach (var chrome in new[] { "NavRail", "BottomBar", "ChromeTitleBar" })
                Localize.UiTextDump.Collect("settings/chrome", settingRt.Find(chrome));
            Localize.UiTextDump.AddUnclassified("settings/" + page, SettingsViewFilter.UnclassifiedRows(settingRt, page));
        }

        /// <summary>지금 보이는 설정 페이지 이름(ContentArea 아래 활성 자식). 없으면 null.</summary>
        static string ActivePageName(RectTransform settingRt)
        {
            var area = settingRt.Find("ContentArea");
            if (area == null) return null;
            foreach (Transform page in area)
                if (page.gameObject.activeInHierarchy) return page.name;
            return null;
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
                if (SettingsViewFilter.IsTabHidden((int)TabValues[index]))
                { Debug.Log("[DebugArgs] -settingstab " + entry + " — 고급 전용 탭('고급 설정 보기' 꺼짐) — 건너뜀"); continue; }
                if (settingCtrl == null) yield break;
                bool opening = !settingCtrl.SettingsOpen;
                settingCtrl.OpenAtTab((int)TabValues[index]);
                yield return null; yield return null;   // 레이아웃·페이지 전환이 반영될 두 프레임
                // 창을 막 열었으면 여는 애니메이션(알파·크기 — UiTheme.WindowShowDuration)이 끝난 뒤에 사각형을 남긴다 — 반쯤 투명한 첫 장에
                // 뒤의 다른 창이 비쳐 찍히고 사각형도 작게 나오지 않게(2026-10-16 계획 검증)
                if (opening) yield return new WaitForSecondsRealtime(Layout.UiTheme.WindowShowDuration + 0.25f);
                if (scrollTo != SettingsTabScroll.None)
                {
                    var scroll = ActivePageScroll(settingRt);
                    if (scroll != null) { Canvas.ForceUpdateCanvases(); scroll.verticalNormalizedPosition = scrollTo == SettingsTabScroll.Bottom ? 0f : 0.5f; }
                    yield return null; yield return null;
                }
                Debug.Log($"[DebugArgs] -settingstab {entry} shown rect={ScreenRectOf(settingRt)}");
                DumpSettingsPage(settingRt);   // -uitextdump가 있을 때만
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

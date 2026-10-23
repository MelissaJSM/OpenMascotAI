// ──────────────────────────────────────────────────────────────────────────────
// GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs — 진단용 명령행 인자(partial)
// -settingstab <항목,...> [-settingstabdelay <초>] [-settingstabstep <초>]: 기동 delay초(기본 8) 뒤 설정 창을 열고 항목을 step초(기본 3)
// 간격으로 차례로 보여 준다. 항목 = UISettingEnums.TabsEnum 값이나 이름(옛 이름 별칭 포함 — Settings/SettingsTabNames, 스펙 2026-10-16 character-app-ui §2-4),
// 뒤에 b를 붙이면 그 탭을 맨 아래로, m이면 가운데로 스크롤("5b"·"5m"·"Etcb"). 2026-10 탭 재구성(11탭)으로 숫자가 바뀌었으니 촬영 스크립트는 이름을 쓴다.
// 끝에 '@카드 이름'을 붙이면 그 카드가 보이게 스크롤한다("Etc@RealTalkCard" — 맨 아래·가운데로는 닿지 않는 카드, Settings/SettingsTabNames.SplitRevealCard, 캐릭터 앱 C13).
// 지금 보기에서 숨은 고급 전용 탭(개발자 도구 — '고급 설정 보기' 꺼짐)은 열지 않고 로그 한 줄로 건너뛴다(-uiview advanced로 찍는다). 항목마다 로그 한 줄
// "[DebugArgs] -settingstab <항목> shown rect=x0,y0,x1,y1"(설정 창의 화면 픽셀 사각형, 왼쪽 위 원점)을 남긴다.
// 설명서 스크린샷을 커서·키보드 없이 찍는 용도(스펙 2026-10-07 settings-tab-reorder §4) — 인자가 없으면 아무것도 하지 않는다.
// -logwindow [-logwindowdelay <초>] [-logwindowsettle <초>]: 기동 delay초(기본 8) 뒤 로그 창을 열고 settle초(기본 4 — 서버 목록·세션 목록이 그려질 시간) 뒤 "[DebugArgs] -logwindow shown rect=x0,y0,x1,y1"을 남긴다(설명서 log.png 무인 촬영용).
// -mappingwindow [-mappingwindowdelay <초>] [-mappingwindowsettle <초>] [-mappingwindowreveal <카드 이름>]: 같은 꼴로 표정·모션 설정 창을 [표정·모션 설정] 버튼과
// 같은 길로 열고(reveal이 있으면 그 카드가 보이게 스크롤 — 창 아래쪽 고급 카드 GroupCard·DiagCard, 캐릭터 앱 C13) 사각형을 남긴다.
// -characteralert [-characteralertdelay <초>](캐릭터 앱 C4a): 캐릭터 실패 알림을 예시 글(캐릭터 가져오기 실패 — 본문 + '▸ 자세히' 이유)로 띄워 접힌 판·펼친 판의 사각형을 남긴다.
// -confirmpreview <이름,...> [-confirmpreviewdelay <초>] [-confirmpreviewstep <초>](캐릭터 앱 C5·C6): 확인 카드를 이름 차례대로 하나씩 펼쳐 그 창의 사각형과(설정 창
// 카드면) 하단 줄 상태를 남기고 접는다 — 아무것도 누르지 않는다(이름은 Settings/UiDebugArgs.ConfirmPreviewNames). -settingstab도 항목마다 하단 줄 상태 한 줄을 더 남긴다.
// -contextmenu [-contextmenudelay <초>] [-contextmenuhold <초>](캐릭터 앱 C7·C8): 캐릭터 우클릭 메뉴(트레이와 같은 표 — Layout/TrayMenuModel)를 캔버스 가운데에 띄워
// "[DebugArgs] -contextmenu shown rect=…"를 남기고 hold초(기본 3) 뒤 닫는다 — 아무것도 누르지 않는다(-uitextdump면 "contextmenu"로 글도).
// -logsample <파일> [-logsampledelay <초>] [-logsamplesettle <초>]·-lockpreview [-lockpreviewdelay <초>] [-lockpreviewhold <초>]·-jarvisconfirmpreview
// [-jarvisconfirmpreviewdelay <초>] [-jarvisconfirmpreviewhold <초>](캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획 — 설명서 그림 log.png·lock-screen.png·jarvis-confirm.png): 대화 기록 창을
// 예시 대화 파일로 열고(서버에 묻지 않는다), 잠금 화면을 잠그지 않고 보이고, 자비스 확인 창 하나를 도구 없이 띄워 각각 "[DebugArgs] -<이름> shown rect=…"를 남긴다 —
// 아무것도 누르지 않고 저장하지 않는다(-uitextdump면 "log"·"lock"·"jarvisconfirm"으로 글도).
// -hangulbreak legacy|modern(캐릭터 앱 C7·C8): 그 실행에서만 한글 줄바꿈 규칙을 바꾼다(TMP Settings 에셋은 그대로 — 같은 빌드로 옛·새 규칙 캡처를 견준다). 인자가 없어도
// 기동 때 지금 규칙을 "[DebugArgs] 한글 줄바꿈 규칙: modern|legacy"로 한 줄 남긴다(빌드에 에셋 값이 실렸는지 확인).
// -uitextdump <파일>(스펙 2026-10-16 character-app-ui §10-1 나): 위 항목을 보여 줄 때마다 그 창의 보이는 글을 모아 파일에 다시 쓴다(GUI/Localize/UiTextDump —
// "settings/<페이지>"·"settings/chrome"·"log"·"mapping", 설정 페이지는 단계 표지 없는 줄도). 보기는 -uiview simple|advanced, 언어는 -uilang ko|en(둘 다 그 실행에서만).
// 같은 계열: -locdebug(LocDebugProbe)·-uianimdebug.
// EN: Opt-in command-line flags that open the settings window and walk through the listed tabs (by number or name, optionally
//     scrolled to the bottom, the middle or a named card), or open the log (-logwindow) or mapping (-mappingwindow, optionally
//     revealing a card) window, logging the window's screen rect for unattended
//     screenshots — and, with -uitextdump, writing the visible text of each shown window for the simple-view check.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using OpenMascotAI.GUI.SettingsUi;
using OpenMascotAI.Settings;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.Bootstrap
{
    /// <summary>UiRuntimeBootstrap의 진단 인자 부분(partial) — -settingstab·-logwindow·-mappingwindow·-characteralert·-confirmpreview·-contextmenu·-hangulbreak·-uitextdump·-logsample·-lockpreview·-jarvisconfirmpreview.</summary>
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
            gm.StartCoroutine(ShowMappingWindow(button, ctx.MappingRt, delay, settle, UiDebugArgs.MappingRevealCard(args)));
        }

        /// <summary>
        /// delay초 뒤 [표정·모션 설정]을 누른 것처럼 창을 열고 settle초 뒤(목록이 채워진 뒤) reveal 카드가 있으면 그 카드가 보이게 스크롤한 다음 화면 사각형을
        /// 로그로 남긴다(-uitextdump면 창 글도 모은다). 스크롤은 설정 창 '탭@카드'와 같은 InlineConfirmCard.Reveal — 최소한만 움직인다(캐릭터 앱 C13).
        /// </summary>
        static IEnumerator ShowMappingWindow(Button button, RectTransform mappingRt, float delay, float settle, string reveal)
        {
            yield return new WaitForSecondsRealtime(delay);
            if (button == null) yield break;
            button.onClick.Invoke();
            yield return new WaitForSecondsRealtime(settle);
            if (reveal != null)
            {
                var card = mappingRt != null ? FindByName(mappingRt, reveal) as RectTransform : null;
                if (card != null && card.gameObject.activeInHierarchy) Widgets.InlineConfirmCard.Reveal(card);
                else Debug.LogWarning("[DebugArgs] -mappingwindowreveal — 보이는 카드 없음: " + reveal);   // 고급 카드는 -uiview advanced에서만 보인다
                yield return null; yield return null;   // 스크롤이 그려질 두 프레임
            }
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
        /// -hangulbreak legacy|modern — 씬을 읽기 전에(TMP 글이 처음 줄을 나누기 전) 그 실행의 한글 줄바꿈 규칙을 정한다(저장하지 않는다 — TMP Settings 에셋은 그대로).
        /// 지금 규칙 한 줄은 인자가 있거나 확인 실행(-uitextdump)일 때만 남긴다 — 확인 실행은 이 줄로 실빌드에 에셋 값(캐릭터 앱 C7·C8 Task 1 — 현대 규칙)이 실렸는지
        /// 본다. 에디터에서는 바꾸지 않는다 — 에셋의 메모리 값이 플레이 모드가 끝난 뒤에도 남는다(캐릭터 앱 C9 — C7·C8 검토 후속 M-10: 전에는 평소 기동에도 매번 로그를 남겼다).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplyHangulBreakArg()
        {
            var modern = UiDebugArgs.ModernHangulBreak(Environment.GetCommandLineArgs());
#if UNITY_EDITOR
            if (modern.HasValue) Debug.Log("[DebugArgs] -hangulbreak는 실빌드 전용 — 에디터에서는 TMP Settings 그대로");
#else
            if (modern.HasValue) TMPro.TMP_Settings.useModernHangulLineBreakingRules = modern.Value;
            if (modern.HasValue || OpenMascotAI.GUI.Localize.UiTextDump.Enabled)
                Debug.Log("[DebugArgs] 한글 줄바꿈 규칙: " + (TMPro.TMP_Settings.useModernHangulLineBreakingRules ? "modern" : "legacy")
                          + (modern.HasValue ? " (-hangulbreak)" : " (TMP Settings)"));
#endif
        }

        /// <summary>
        /// 명령행에 -contextmenu가 있으면 지연(-contextmenudelay, 기본 8초) 뒤 캐릭터 우클릭 메뉴(트레이와 같은 표)를 캔버스 가운데에 띄워 화면 사각형을 남기고(-uitextdump면
        /// "contextmenu"로 글도) hold초(-contextmenuhold, 기본 3초) 뒤 닫는다 — 아무것도 누르지 않는다(캐릭터 앱 C7·C8, 스펙 §10-5 — 우클릭 메뉴는 Unity 화면이라 찍을 수 있다).
        /// </summary>
        static void InstallDebugContextMenu(GameManager gm, InstallContext ctx)
        {
            var args = Environment.GetCommandLineArgs();
            if (!UiDebugArgs.ContextMenu(args)) return;
            if (gm == null || ctx.CanvasRect == null || ctx.TrayActions == null)
            { Debug.LogWarning("[DebugArgs] -contextmenu — 캔버스 또는 트레이 동작 없음"); return; }
            gm.StartCoroutine(ShowContextMenu(ctx, ArgFloat(args, "-contextmenudelay", 8f), ArgFloat(args, "-contextmenuhold", 3f)));
        }

        /// <summary>delay초 뒤 메뉴를 띄우고 1초 뒤 사각형·글을 남긴 다음 hold초 뒤 닫는다.</summary>
        static IEnumerator ShowContextMenu(InstallContext ctx, float delay, float hold)
        {
            yield return new WaitForSecondsRealtime(delay);
            var center = ctx.CanvasRect.rect.size * 0.5f;   // 메뉴 자리 = 캔버스 왼쪽 아래 기준 좌표(우클릭 메뉴와 같은 기준) — 가운데
            OpenMascotAI.GUI.Widgets.ContextMenu.Show(ctx.CanvasRect, center,
                OpenMascotAI.Layout.ContextMenuModel.FromTray(OpenMascotAI.Layout.TrayMenuModel.Build(ctx.TrayActions)), FindFontIn(ctx.CanvasRect));
            yield return new WaitForSecondsRealtime(1f);
            var card = OpenMascotAI.GUI.Widgets.ContextMenu.OpenCard;
            if (card == null) { Debug.LogWarning("[DebugArgs] -contextmenu — 메뉴가 뜨지 않았다"); yield break; }
            Debug.Log($"[DebugArgs] -contextmenu shown rect={ScreenRectOf(card)}");
            Localize.UiTextDump.Collect("contextmenu", card);   // -uitextdump가 있을 때만
            yield return new WaitForSecondsRealtime(hold);
            OpenMascotAI.GUI.Widgets.ContextMenu.Close();
        }

        /// <summary>
        /// 명령행에 -logsample &lt;파일&gt;이 있으면 지연(-logsampledelay, 기본 8초) 뒤 대화 기록 창을 예시 대화 파일로 열고(LogController.ShowSample — 서버에 묻지 않는다)
        /// settle초(-logsamplesettle, 기본 3초 — 말풍선이 그려질 시간) 뒤 "[DebugArgs] -logsample shown rect=…"를 남긴다(-uitextdump면 "log"로 글도 — 대화 내용·목록은
        /// 사용자 데이터 표지로 빠진다). 창은 열어 둔다(바깥 촬영이 사각형을 찍는다). 설명서 그림 log.png 무인 촬영용(캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획). 없으면 아무것도 하지 않는다.
        /// </summary>
        static void InstallDebugLogSample(GameManager gm, InstallContext ctx)
        {
            var args = Environment.GetCommandLineArgs();
            var path = UiDebugArgs.LogSamplePath(args);
            if (path == null) return;
            if (gm == null || gm.LogController == null || ctx.LogRt == null)
            { Debug.LogWarning("[DebugArgs] -logsample — 대화 기록 창 없음"); return; }
            gm.StartCoroutine(ShowLogSample(gm.LogController, ctx.LogRt, path, ArgFloat(args, "-logsampledelay", 8f), ArgFloat(args, "-logsamplesettle", 3f)));
        }

        /// <summary>delay초 뒤 예시 대화로 창을 열고 settle초 뒤 사각형·글을 남긴다.</summary>
        static IEnumerator ShowLogSample(OpenMascotAI.GUI.Log.LogController log, RectTransform logRt, string path, float delay, float settle)
        {
            yield return new WaitForSecondsRealtime(delay);
            if (log == null || !log.ShowSample(path)) { Debug.LogWarning("[DebugArgs] -logsample — 예시 대화를 그리지 못함(위 줄)"); yield break; }
            yield return new WaitForSecondsRealtime(settle);
            Debug.Log($"[DebugArgs] -logsample shown rect={ScreenRectOf(logRt)}");
            Localize.UiTextDump.Collect("log", logRt);   // -uitextdump가 있을 때만
        }

        /// <summary>
        /// 명령행에 -lockpreview가 있으면 지연(-lockpreviewdelay, 기본 8초) 뒤 잠금 화면을 잠그지 않고 보이고(LockController.ShowPreview — 잠금 상태·저장값·녹음 그대로),
        /// 나타나기가 끝난 뒤 잠금 카드의 사각형 "[DebugArgs] -lockpreview shown rect=…"를 남긴 다음(-uitextdump면 "lock"으로 글도) hold초(-lockpreviewhold, 기본 3초) 뒤 숨긴다 —
        /// 아무것도 누르지 않는다. 설명서 그림 lock-screen.png 무인 촬영용(캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획). 없으면 아무것도 하지 않는다.
        /// </summary>
        static void InstallDebugLockPreview(GameManager gm, InstallContext ctx)
        {
            var args = Environment.GetCommandLineArgs();
            if (!UiDebugArgs.LockPreview(args)) return;
            var lockCtrl = ctx.LockCtrl != null ? ctx.LockCtrl : (gm != null ? gm.LockController : null);
            if (gm == null || lockCtrl == null) { Debug.LogWarning("[DebugArgs] -lockpreview — 잠금 컨트롤러 없음"); return; }
            gm.StartCoroutine(ShowLockPreview(lockCtrl, ArgFloat(args, "-lockpreviewdelay", 8f), ArgFloat(args, "-lockpreviewhold", 3f)));
        }

        /// <summary>delay초 뒤 잠금 화면을 보이고 나타나기가 끝난 뒤 사각형·글을 남긴 다음 hold초 뒤 숨긴다.</summary>
        static IEnumerator ShowLockPreview(OpenMascotAI.GUI.Lock.LockController lockCtrl, float delay, float hold)
        {
            yield return new WaitForSecondsRealtime(delay);
            var card = lockCtrl != null ? lockCtrl.ShowPreview() : null;
            if (card == null) { Debug.LogWarning("[DebugArgs] -lockpreview — 잠금 카드 없음(이미 잠겨 있거나 카드가 없다)"); yield break; }
            yield return new WaitForSecondsRealtime(Layout.UiTheme.WindowShowDuration + 0.75f);   // 반쯤 투명한 판이 찍히지 않게
            Debug.Log($"[DebugArgs] -lockpreview shown rect={ScreenRectOf(card)}");
            Localize.UiTextDump.Collect("lock", card);   // -uitextdump가 있을 때만
            yield return new WaitForSecondsRealtime(hold);
            lockCtrl.HidePreview();
        }

        /// <summary>
        /// 명령행에 -jarvisconfirmpreview가 있으면 지연(-jarvisconfirmpreviewdelay, 기본 8초) 뒤 자비스 확인 창을 전원 동작 sleep 요청(Jarvis/JarvisConfirmPreview — 실제 확인과
        /// 같은 글)으로 띄우고(JarvisHost.ShowConfirmPreview — 도구를 부르지 않는다) 1초 뒤 카드 사각형 "[DebugArgs] -jarvisconfirmpreview shown rect=…"를 남긴 다음
        /// (-uitextdump면 "jarvisconfirm"으로 글도) hold초(-jarvisconfirmpreviewhold, 기본 3초) 뒤 닫는다 — 아무것도 누르지 않는다. 설명서 그림 jarvis-confirm.png 무인 촬영용
        /// (캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획). 없으면 아무것도 하지 않는다.
        /// </summary>
        static void InstallDebugJarvisConfirmPreview(GameManager gm)
        {
            var args = Environment.GetCommandLineArgs();
            if (!UiDebugArgs.JarvisConfirmPreview(args)) return;
            if (gm == null || gm.JarvisHost == null) { Debug.LogWarning("[DebugArgs] -jarvisconfirmpreview — 자비스 호스트 없음"); return; }
            gm.StartCoroutine(ShowJarvisConfirmPreview(gm.JarvisHost, ArgFloat(args, "-jarvisconfirmpreviewdelay", 8f), ArgFloat(args, "-jarvisconfirmpreviewhold", 3f)));
        }

        /// <summary>delay초 뒤 확인 창을 띄우고 1초 뒤 사각형·글을 남긴 다음 hold초 뒤 닫는다(답은 버린다).</summary>
        static IEnumerator ShowJarvisConfirmPreview(OpenMascotAI.JarvisHost.JarvisHost host, float delay, float hold)
        {
            yield return new WaitForSecondsRealtime(delay);
            var settings = host != null ? host.Settings : null;
            var req = OpenMascotAI.Jarvis.JarvisConfirmPreview.PowerSleep(settings != null ? settings.confirmWaitSec : 30, settings != null && settings.confirmRemember);
            var card = host != null ? host.ShowConfirmPreview(req) : null;
            if (card == null) { Debug.LogWarning("[DebugArgs] -jarvisconfirmpreview — 확인 창 없음(패널이 없거나 다른 확인이 떠 있다)"); yield break; }
            yield return new WaitForSecondsRealtime(1f);
            Debug.Log($"[DebugArgs] -jarvisconfirmpreview shown rect={ScreenRectOf(card)}");
            Localize.UiTextDump.Collect("jarvisconfirm", card);   // -uitextdump가 있을 때만
            yield return new WaitForSecondsRealtime(hold);
            host.HideConfirmPreview(req);   // 그사이 다른 확인으로 바뀌었으면 그대로 둔다
        }

        /// <summary>-confirmpreview jarvis가 넣는 예시 수(무인 확인용 사본에는 기억한 허용이 없다).</summary>
        const int PreviewAllowCount = 3;

        /// <summary>
        /// 명령행에 -confirmpreview가 있으면 지연(-confirmpreviewdelay, 기본 8초) 뒤 확인 카드를 이름 차례대로 하나씩(-confirmpreviewstep초, 기본 3초 간격) 펼쳐 그 창의 화면
        /// 사각형을 "[DebugArgs] -confirmpreview &lt;이름&gt; shown rect=…"로, 설정 창 카드면 하단 줄 상태를 "[DebugArgs] -confirmpreview &lt;이름&gt; 하단 줄 — …"로 남기고,
        /// -uitextdump면 카드의 글을 "confirm/&lt;이름&gt;"으로 모은 뒤 접는다(캐릭터 앱 C5·C6 — 새로 붙인 확인 창과 그 동안 숨는 하단 줄의 무인 캡처). 아무것도 누르지 않는다 —
        /// 카드의 [확인] 동작은 일어나지 않는다(표정·모션 창 카드는 미리보기라 [확인]도 접기만 한다). 없으면 아무것도 하지 않는다.
        /// </summary>
        static void InstallDebugConfirmPreview(GameManager gm, InstallContext ctx)
        {
            var args = Environment.GetCommandLineArgs();
            var names = UiDebugArgs.ConfirmPreview(args);
            if (names.Count == 0) return;
            if (gm == null || ctx.SettingCtrl == null || ctx.SettingRt == null)
            { Debug.LogWarning("[DebugArgs] -confirmpreview — 설정 컨트롤러/루트 없음"); return; }
            gm.StartCoroutine(WalkConfirmPreviews(gm, ctx, names, ArgFloat(args, "-confirmpreviewdelay", 8f), ArgFloat(args, "-confirmpreviewstep", 3f)));
        }

        /// <summary>delay초 뒤 이름 차례대로 미리보기를 하나씩 돈다(창마다 다른 길 — 하나가 끝난 뒤 다음을 시작한다).</summary>
        static IEnumerator WalkConfirmPreviews(GameManager gm, InstallContext ctx, IReadOnlyList<string> names, float delay, float step)
        {
            yield return new WaitForSecondsRealtime(delay);
            foreach (var name in names)
            {
                switch (name)
                {
                    case "language": yield return gm.StartCoroutine(PreviewLanguageConfirm(ctx, step)); break;
                    case "mapdelete":
                    case "mapgroup": yield return gm.StartCoroutine(PreviewMappingConfirm(ctx, name, step)); break;
                    case "logfail": yield return gm.StartCoroutine(PreviewLogFailure(gm, ctx, step)); break;
                    case "resetclose": yield return gm.StartCoroutine(PreviewResetClose(ctx, step)); break;   // C5·C6 검토 후속 I2
                    case "close": yield return gm.StartCoroutine(PreviewCloseConfirm(ctx, step)); break;      // 캐릭터 앱 C9
                    case "logdelete": yield return gm.StartCoroutine(PreviewLogDelete(gm, ctx, step)); break;  // 캐릭터 앱 C9
                    default: yield return gm.StartCoroutine(PreviewSettingsCard(gm, ctx, name, step)); break;
                }
            }
        }

        /// <summary>
        /// 설정 창의 인라인 확인 카드 하나(reset·lock·reboot·voice·jarvis) — 그 탭을 열고 카드를 펼쳐(카드를 펼치는 실제 길 — 수가 드는 자비스 카드는 예시 수) 사각형·하단 줄
        /// 상태·글을 남기고 접는다([취소]와 같다). 지금 보기에서 숨은 탭이면 건너뛴다.
        /// </summary>
        static IEnumerator PreviewSettingsCard(GameManager gm, InstallContext ctx, string name, float step)
        {
            var settingCtrl = ctx.SettingCtrl;
            var tab = ConfirmPreviewTab(name);
            if (SettingsViewFilter.IsTabHidden((int)tab))
            { Debug.Log("[DebugArgs] -confirmpreview " + name + " — 고급 전용 탭('고급 설정 보기' 꺼짐) — 건너뜀"); yield break; }
            bool opening = !settingCtrl.SettingsOpen;
            settingCtrl.OpenAtTab((int)tab);
            yield return null; yield return null;   // 페이지 전환이 반영될 두 프레임
            if (opening) yield return new WaitForSecondsRealtime(Layout.UiTheme.WindowShowDuration + 0.25f);
            GameObject card;
            if (name == "voice") card = ctx.Host != null && ctx.Host.TryGetComponent(out VoiceTabController voice) ? voice.ShowDeleteConfirm() : null;
            else if (name == "jarvis") card = gm.JarvisTab != null ? gm.JarvisTab.ShowAllowClearConfirm(PreviewAllowCount) : null;
            else card = ShowPathConfirm(ctx.SettingRt, ConfirmPreviewCardPath(name));
            if (card == null) { Debug.LogWarning("[DebugArgs] -confirmpreview " + name + " — 확인 카드 없음"); yield break; }
            yield return null; yield return null;   // 펼친 카드의 레이아웃·스크롤이 반영될 두 프레임
            settingCtrl.RefreshSaveStatus();         // 하단 줄은 조작 직후·1초마다 다시 잰다 — 무인이라 지금 맞춘다
            Debug.Log($"[DebugArgs] -confirmpreview {name} shown rect={ScreenRectOf(ctx.SettingRt)}");
            Debug.Log("[DebugArgs] -confirmpreview " + name + " 하단 줄 — " + FooterState(settingCtrl));
            Localize.UiTextDump.Collect("confirm/" + name, card.transform);
            yield return new WaitForSecondsRealtime(step);
            card.SetActive(false);   // [취소]와 같다 — 아무것도 하지 않고 접는다
            settingCtrl.RefreshSaveStatus();
        }

        /// <summary>미리보기 이름 → 그 확인 카드가 있는 탭.</summary>
        static UISettingEnums.TabsEnum ConfirmPreviewTab(string name)
        {
            switch (name)
            {
                case "reset": return UISettingEnums.TabsEnum.Etc;
                case "lock": return UISettingEnums.TabsEnum.Lock;
                case "reboot": return UISettingEnums.TabsEnum.Server;
                case "voice": return UISettingEnums.TabsEnum.Voice;
                default: return UISettingEnums.TabsEnum.Jarvis;
            }
        }

        /// <summary>경로로 찾는 확인 카드(설정 창 루트 기준) — 설정 초기화(베이크)·잠그기(베이크)·서버 다시 시작(런타임 복제). 그 밖이면 null.</summary>
        static string ConfirmPreviewCardPath(string name)
        {
            switch (name)
            {
                case "reset": return SettingsLayoutSpec.ConfirmCardSourcePath;
                case "lock": return "ContentArea/Lock/Viewport/Content/ConfirmCard";
                case "reboot": return "ContentArea/Monitoring/Viewport/Content/RebootConfirmCard";
                default: return null;
            }
        }

        /// <summary>경로의 확인 카드를 펼친다(보이게 스크롤 — 버튼을 누른 것과 같은 InlineConfirmCard.Show). 없으면 null.</summary>
        static GameObject ShowPathConfirm(RectTransform settingRt, string path)
        {
            var card = path != null ? settingRt.Find(path) : null;
            if (card == null) return null;
            Widgets.InlineConfirmCard.Show(card.gameObject);
            return card.gameObject;
        }

        /// <summary>하단 줄 상태 한 마디(로그용) — 확인·취소가 숨었는가, 보이면 [확인]을 누를 수 있는가(캐릭터 앱 C5 — 무인 확인이 탭·확인 카드마다 본다).</summary>
        static string FooterState(SettingController ctrl)
        {
            var ok = ctrl != null ? ctrl.RightButton : null;
            var cancel = ctrl != null ? ctrl.CancelButton : null;
            bool shown = (ok != null && ok.gameObject.activeInHierarchy) || (cancel != null && cancel.gameObject.activeInHierarchy);
            if (!shown) return "버튼 숨김";   // loc-ignore — 로그용
            return ok != null && ok.interactable ? "버튼 보임 · [확인] 누를 수 있음" : "버튼 보임 · [확인] 잠김";   // loc-ignore — 로그용
        }

        /// <summary>언어 바꾸기 카드 — 설정 창(일반 탭)을 열고 카드를 펼쳐 사각형·글을 남기고 접는다(언어는 바꾸지 않는다 — 카드의 글은 고정 글이다).</summary>
        static IEnumerator PreviewLanguageConfirm(InstallContext ctx, float step)
        {
            var settingCtrl = ctx.SettingCtrl;
            bool opening = !settingCtrl.SettingsOpen;
            settingCtrl.OpenAtTab((int)UISettingEnums.TabsEnum.Etc);
            yield return null; yield return null;
            if (opening) yield return new WaitForSecondsRealtime(Layout.UiTheme.WindowShowDuration + 0.25f);
            if (!ctx.SettingRt.TryGetComponent(out SettingsSaveStatusView view) || !view.ShowLanguageRestart())
            { Debug.LogWarning("[DebugArgs] -confirmpreview language — 언어 바꾸기 카드 없음"); yield break; }
            yield return null; yield return null;
            Debug.Log($"[DebugArgs] -confirmpreview language shown rect={ScreenRectOf(ctx.SettingRt)}");
            Localize.UiTextDump.Collect("confirm/language", ctx.SettingRt.Find(SettingsSaveStatusView.LanguageAlertName));
            yield return new WaitForSecondsRealtime(step);
            view.HideAlert();
        }

        /// <summary>
        /// 설정 창 '저장하지 않고 닫을까요?' 카드(캐릭터 앱 C9 — 머리 '설정 창 닫기'·불투명 판) — 설정 창(일반 탭)을 열고 바꾼 것이 없어도 카드를 띄워 사각형·글을 남기고 접는다
        /// (SettingsSaveStatusView.ShowClosePreview·HideAlert — 카드의 버튼은 누르지 않는다).
        /// </summary>
        static IEnumerator PreviewCloseConfirm(InstallContext ctx, float step)
        {
            var settingCtrl = ctx.SettingCtrl;
            bool opening = !settingCtrl.SettingsOpen;
            settingCtrl.OpenAtTab((int)UISettingEnums.TabsEnum.Etc);
            yield return null; yield return null;
            if (opening) yield return new WaitForSecondsRealtime(Layout.UiTheme.WindowShowDuration + 0.25f);
            if (!ctx.SettingRt.TryGetComponent(out SettingsSaveStatusView view) || !view.ShowClosePreview())
            { Debug.LogWarning("[DebugArgs] -confirmpreview close — 닫기 확인 카드 없음"); yield break; }
            yield return null; yield return null;
            Debug.Log($"[DebugArgs] -confirmpreview close shown rect={ScreenRectOf(ctx.SettingRt)}");
            Localize.UiTextDump.Collect("confirm/close", ctx.SettingRt.Find(SettingsSaveStatusView.AlertName));
            yield return new WaitForSecondsRealtime(step);
            view.HideAlert();
        }

        /// <summary>
        /// 대화 기록 창 [전체 삭제] 확인 카드(캐릭터 앱 C9 — 머리 '전체 삭제'·불투명 판) — 창을 열고(이미 열렸으면 앞으로) 툴바 [전체 삭제]와 같은 길(LogController.AlertDisplay —
        /// 카드만 띄운다)로 띄워 사각형·글을 남기고 [취소]와 같은 길(DeleteAllLogs(false) — 아무것도 지우지 않고 접는다)로 접는다. 카드의 [삭제]는 누르지 않는다.
        /// </summary>
        static IEnumerator PreviewLogDelete(GameManager gm, InstallContext ctx, float step)
        {
            var log = gm.LogController;
            if (log == null || ctx.LogRt == null) { Debug.LogWarning("[DebugArgs] -confirmpreview logdelete — 대화 기록 창 없음"); yield break; }
            log.OpenOrFocus();
            yield return new WaitForSecondsRealtime(2f);   // 창이 열리고 빈 화면 안내가 그려질 시간
            log.AlertDisplay();
            yield return null; yield return null;
            Debug.Log($"[DebugArgs] -confirmpreview logdelete shown rect={ScreenRectOf(ctx.LogRt)}");
            Localize.UiTextDump.Collect("confirm/logdelete", ctx.LogRt.Find("AllDeleteAlert"));
            yield return new WaitForSecondsRealtime(step);
            log.DeleteAllLogs(false);   // [취소] — 할 일 없음(LogDeletePrompt.Answer(false))
        }

        /// <summary>
        /// '설정 초기화' 확인 카드를 펼친 채 창을 닫는 두 길(C5·C6 검토 후속 I2) — 아무것도 누르지 않는다(카드의 [초기화]는 누르지 않는다).
        /// ① 일반 탭 맨 아래('설정 초기화' 카드 — 트레이 '설정 초기화…'와 같은 길)에서 확인 카드를 펼치고 창의 Esc 길(WindowChrome.RequestClose(true) — Widgets/EscapeKeyRouter와 같은 길)을 부른 뒤 카드·창·하단 줄 상태를 남긴다 — 첫 Esc는
        /// 카드만 접고 창은 남는다. ② 카드를 다시 펼치고 ✕ 길(RequestClose(false) — 펼친 채 닫는다)로 닫은 뒤 같은 자리로 다시 열어 같은 상태를 남긴다 — 다시 열면 카드는
        /// 접혀 있고 하단 줄이 보인다. 단계마다 창 사각형("resetclose-esc"·"resetclose-reopen")도 남긴다(그림).
        /// </summary>
        static IEnumerator PreviewResetClose(InstallContext ctx, float step)
        {
            var settingCtrl = ctx.SettingCtrl;
            var chrome = ctx.SettingRt.GetComponent<OpenMascotAI.GUI.Window.WindowChrome>();
            var card = ctx.SettingRt.Find(SettingsLayoutSpec.ConfirmCardSourcePath);
            if (chrome == null || card == null)
            { Debug.LogWarning("[DebugArgs] -confirmpreview resetclose — 창 크롬·'설정 초기화' 확인 카드 없음"); yield break; }
            bool opening = !settingCtrl.SettingsOpen;
            settingCtrl.OpenAtTabRevealing((int)UISettingEnums.TabsEnum.Etc, SettingsLayoutSpec.ResetCardId);   // 트레이 '설정 초기화…'와 같은 길 — 맨 아래 카드가 보이게
            yield return null; yield return null;
            if (opening) yield return new WaitForSecondsRealtime(Layout.UiTheme.WindowShowDuration + 0.25f);
            Widgets.InlineConfirmCard.Show(card.gameObject);
            yield return null; yield return null;
            settingCtrl.RefreshSaveStatus();
            Debug.Log("[DebugArgs] -confirmpreview resetclose 펼침 — " + CloseCheckState(settingCtrl, card.gameObject));
            chrome.RequestClose(true);   // Esc — 펼친 카드만 접고 창은 남는다
            yield return new WaitForSecondsRealtime(0.5f);
            settingCtrl.RefreshSaveStatus();
            Debug.Log("[DebugArgs] -confirmpreview resetclose Esc 뒤 — " + CloseCheckState(settingCtrl, card.gameObject));
            Debug.Log($"[DebugArgs] -confirmpreview resetclose-esc shown rect={ScreenRectOf(ctx.SettingRt)}");
            yield return new WaitForSecondsRealtime(step);
            Widgets.InlineConfirmCard.Show(card.gameObject);
            yield return null; yield return null;
            chrome.RequestClose(false);   // ✕ — 펼친 채 닫는다(닫을 때는 접지 않는다 — 다시 열 때 접는다)
            yield return new WaitForSecondsRealtime(Layout.UiTheme.WindowHideDuration + 0.5f);
            Debug.Log("[DebugArgs] -confirmpreview resetclose ✕ 뒤 — " + CloseCheckState(settingCtrl, card.gameObject));
            settingCtrl.OpenAtTabRevealing((int)UISettingEnums.TabsEnum.Etc, SettingsLayoutSpec.ResetCardId);   // 다시 열기 — 같은 자리(맨 아래 카드)를 보인다
            yield return null; yield return null;
            yield return new WaitForSecondsRealtime(Layout.UiTheme.WindowShowDuration + 0.25f);
            settingCtrl.RefreshSaveStatus();
            Debug.Log("[DebugArgs] -confirmpreview resetclose 다시 연 뒤 — " + CloseCheckState(settingCtrl, card.gameObject));
            Debug.Log($"[DebugArgs] -confirmpreview resetclose-reopen shown rect={ScreenRectOf(ctx.SettingRt)}");
            yield return new WaitForSecondsRealtime(step);
        }

        /// <summary>닫기 확인 로그 한 마디(로그용) — 카드 펼침·접힘 · 창 열림·닫힘 · 하단 줄(FooterState — 창이 닫혀 있으면 버튼 숨김).</summary>
        static string CloseCheckState(SettingController ctrl, GameObject card)
            => "카드 " + (card.activeSelf ? "펼침" : "접힘") + " · " + (ctrl.SettingsOpen ? "창 열림" : "창 닫힘") + " · 하단 줄 " + FooterState(ctrl);   // loc-ignore — 로그용

        /// <summary>
        /// 표정·모션 창 확인 카드(만든 것 지우기·부위 삭제) — 창이 닫혀 있으면 [표정·모션 설정]과 같은 길로 열고, 미리보기로 펼쳐(CharacterMappingController.PreviewConfirm —
        /// [확인]도 접기만) 사각형·글을 남기고 접는다.
        /// </summary>
        static IEnumerator PreviewMappingConfirm(InstallContext ctx, string name, float step)
        {
            var mapRt = ctx.MappingRt;
            CharacterUi.CharacterMappingController mapCtrl = null;
            if (mapRt == null || !mapRt.TryGetComponent(out mapCtrl))
            { Debug.LogWarning("[DebugArgs] -confirmpreview " + name + " — 표정·모션 창 없음"); yield break; }
            if (!mapRt.gameObject.activeInHierarchy)
            {
                var characterCard = ctx.SettingRt.Find("ContentArea/Menu/Viewport/Content/CharacterCard");
                var buttonTr = characterCard != null ? FindByName(characterCard, "MappingButton") : null;
                var button = buttonTr != null ? buttonTr.GetComponent<Button>() : null;
                if (button == null) { Debug.LogWarning("[DebugArgs] -confirmpreview " + name + " — [표정·모션 설정] 버튼 없음"); yield break; }
                button.onClick.Invoke();
                yield return new WaitForSecondsRealtime(2f);   // 창이 열리고 목록이 채워질 시간
            }
            var shown = mapCtrl.PreviewConfirm(name == "mapgroup");
            if (shown == null) { Debug.LogWarning("[DebugArgs] -confirmpreview " + name + " — 확인 카드 없음"); yield break; }
            yield return null; yield return null;
            Debug.Log($"[DebugArgs] -confirmpreview {name} shown rect={ScreenRectOf(mapRt)}");
            Localize.UiTextDump.Collect("confirm/" + name, shown);
            yield return new WaitForSecondsRealtime(step);
            mapCtrl.HideConfirm();
        }

        /// <summary>대화 기록 창 전체 삭제 실패 줄 — 창을 열고(이미 열렸으면 앞으로) 그 줄만 보여 사각형·글을 남긴다(지우기를 요청하지 않는다).</summary>
        static IEnumerator PreviewLogFailure(GameManager gm, InstallContext ctx, float step)
        {
            var log = gm.LogController;
            if (log == null || ctx.LogRt == null) { Debug.LogWarning("[DebugArgs] -confirmpreview logfail — 대화 기록 창 없음"); yield break; }
            log.OpenOrFocus();
            yield return new WaitForSecondsRealtime(2f);   // 창이 열리고 빈 화면 안내가 그려질 시간
            var notice = log.ShowDeleteAllFailedNotice();
            if (notice == null) { Debug.LogWarning("[DebugArgs] -confirmpreview logfail — 실패 줄 없음(대화 목록 없음)"); yield break; }
            yield return null; yield return null;
            Debug.Log($"[DebugArgs] -confirmpreview logfail shown rect={ScreenRectOf(ctx.LogRt)}");
            Localize.UiTextDump.Collect("confirm/logfail", ctx.LogRt);
            if (notice != null) Localize.UiTextDump.Collect("confirm/logfail", notice.transform);   // 실패 줄은 대화 목록(사용자 데이터 표지 — 글 쏟기가 건너뛴다) 안의 앱 글이라 따로
            yield return new WaitForSecondsRealtime(step);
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

        /// <summary>
        /// delay초 뒤 설정 창을 열고 항목(탭 번호·이름, b 접미 = 맨 아래로·m = 가운데로 스크롤, 끝의 '@카드' = 그 카드가 보이게)을 step초 간격으로 보여 주며
        /// 창 사각형을 로그로 남긴다. 로그의 항목 글은 적힌 그대로다 — 촬영 도구가 그 글로 그림 이름을 고른다.
        /// </summary>
        static IEnumerator WalkSettingsTabs(SettingController settingCtrl, RectTransform settingRt, string[] entries, float delay, float step)
        {
            yield return new WaitForSecondsRealtime(delay);
            foreach (var raw in entries)
            {
                var entry = raw.Trim();
                var tabEntry = SettingsTabNames.SplitRevealCard(entry, out var revealCard);   // "Etc@RealTalkCard" → "Etc" + 카드(캐릭터 앱 C13)
                // 탭 번호·TabsEnum 이름·옛 이름 별칭 + 끝의 b·m — 탭 번호가 바뀌어도 촬영 스크립트가 깨지지 않게 이름으로도 받는다(SettingsTabNames)
                if (!SettingsTabNames.TryParseWalkEntry(tabEntry, TabNames, out var index, out var scrollTo))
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
                if (revealCard != null)
                {
                    // 그 탭 Viewport/Content의 카드 — OpenAtTabRevealing과 같은 InlineConfirmCard.Reveal(최소한만 움직여 카드 전체가 보이게)
                    var pageScroll = ActivePageScroll(settingRt);
                    var card = pageScroll != null && pageScroll.content != null ? pageScroll.content.Find(revealCard) as RectTransform : null;
                    if (card != null && card.gameObject.activeInHierarchy) Widgets.InlineConfirmCard.Reveal(card);
                    else Debug.LogWarning("[DebugArgs] -settingstab " + entry + " — 보이는 카드 없음: " + revealCard);
                    yield return null; yield return null;
                }
                Debug.Log($"[DebugArgs] -settingstab {entry} shown rect={ScreenRectOf(settingRt)}");
                Debug.Log("[DebugArgs] -settingstab " + entry + " 하단 줄 — " + FooterState(settingCtrl));   // 잠금 탭은 숨김, 서버 연결 탭은 [확인]을 누를 수 있다(캐릭터 앱 C5)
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

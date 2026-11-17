// ──────────────────────────────────────────────────────────────────────────────
// Layout/TrayMenuModel.cs
// 트레이 메뉴 항목 테이블(순서·라벨·잠금 시 활성 규칙)과 항목/액션 델리게이트 묶음 — Win32 비의존.
// UiRuntimeBootstrap.Tray가 TrayMenuActions를 채워 Build를 부르고, Windows/Tray/TrayIconService(Win32 메뉴)와 ContextMenuModel(우클릭 메뉴)이 같은 항목을 그린다.
// 이름은 스펙 2026-10-16 character-app-ui §6(캐릭터 앱 C7): 로그 → 대화 기록, 조용한 모드 → 목소리 끄기, 30분·1시간 조용히 → 먼저 말 걸기 30분·1시간 쉬기,
// 마스코트 표시 → 캐릭터 보이기, 잠금 + 비밀번호 관리 → 잠금·비밀번호(한 항목 — 합친 잠금 탭), 설정 초기화 → 설정 초기화…(창이 열린다), 재시작 → 앱 다시 시작.
// 7묶음 순서·잠금 중 회색 규칙은 그대로다(23항목 → 22항목).
// EN: Win32-independent tray menu table (order, labels, lock-time enable rules) plus the delegate bundle.
//     Built by UiRuntimeBootstrap.Tray; rendered by TrayIconService and, via ContextMenuModel, the character's
//     right-click menu. Build throws on missing wiring so dead items surface at install time.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout
{
    /// <summary>항목 종류 — 실행 항목·체크 토글·구분선.</summary>
    public enum TrayItemKind { Action, Toggle, Separator }

    /// <summary>켜고 끈 뒤 한 줄 안내를 띄우는 모드 토글(TrayMenuModel.ModeNotice) — 리얼톡·생각 모드·자비스 모드.</summary>
    public enum TrayMode { RealTalk, Think, Jarvis }

    /// <summary>메뉴 항목 1줄. Separator면 Kind 외 필드는 비어 있다.</summary>
    public sealed class TrayMenuItem
    {
        /// <summary>항목 종류.</summary>
        public TrayItemKind Kind;
        public int CommandId;         // Win32 메뉴 커맨드 ID (>0, 고유)
        /// <summary>표시 문구(번역 적용된 값).</summary>
        public string Label;
        public Func<bool> IsChecked;  // Toggle 전용
        public Action Execute;        // Action/Toggle
        /// <summary>지금 실행 가능한가 — null이면 항상 가능. 잠금(LockPanel) 중 회색 처리용.
        /// 렌더러(트레이 MF_GRAYED·컨텍스트 메뉴 Run=null)가 그릴 때마다 평가한다.</summary>
        public Func<bool> IsEnabled;
        /// <summary>그릴 때마다 묻는 표시 문구(선택) — "먼저 말 걸기 30분 쉬기 (12분 남음)"처럼 상태에 따라 바뀌는 항목(F13). null이면 Label 그대로.
        /// 트레이 메뉴는 설치 때 한 번 만든 표를 계속 쓰므로 바뀌는 문구는 여기로만 전한다. Unity API를 부르지 않는다(트레이 WndProc 문맥).</summary>
        public Func<string> LabelSource;

        /// <summary>지금 그릴 문구 — LabelSource가 있으면 그 값(null이면 Label), 없으면 Label.</summary>
        public string DisplayLabel => LabelSource != null ? (LabelSource() ?? Label) : Label;
    }

    /// <summary>트레이 메뉴 실행/상태 델리게이트 묶음 — 설치기가 기존 기능 경로로 채운다.</summary>
    public sealed class TrayMenuActions
    {
        /// <summary>설정 창·대화 기록 창 열기.</summary>
        public Action OpenSettings, OpenLogs;
        /// <summary>'캐릭터 보이기' 토글(C10 — 옛 이름 '마스코트 표시') — 창을 숨기거나 다시 보이게 한다. 숨긴 뒤에는 트레이가 유일한 복구 경로라 잠금 중에도 막지 않는다.
        /// 자비스 'mascot hide/show'와 같은 상태(창이 보이는가)를 쓴다 — 체크 상태는 MascotVisible이 준다.</summary>
        public Action ToggleMascot;
        /// <summary>캐릭터 창이 지금 보이는가 — '캐릭터 보이기' 체크 상태 소스(그릴 때마다 평가).</summary>
        public Func<bool> MascotVisible;
        /// <summary>화면 밖으로 사라진 캐릭터를 지금 화면 중앙으로 — 크기는 유지하고 위치는 저장한다
        /// (표시 모니터 전환 등으로 캐릭터를 잃었을 때의 복구 경로, 스펙 2026-09-14 monitor-switch-recenter §4-4).</summary>
        public Action CenterMascot;
        /// <summary>캐릭터 위치와 크기를 처음으로(배율 1, 화면 중앙) — 대화 기록 창 말풍선 우클릭 '위치·크기 초기화'와 같은 동작(C12).
        /// 위치·배율을 설정 파일에 기록하므로 잠금 중에는 막는다.</summary>
        public Action ResetPlacement;
        /// <summary>새 대화 시작(보고서 F3) — 확인 없이 새 세션을 연다(이전 대화는 대화 기록 창 왼쪽 목록에 남는다 — 캐릭터 앱 C6). 잠금 중에는 막는다(위치·크기 초기화와 같은 규칙).</summary>
        public Action StartNewConversation;
        /// <summary>'목소리 끄기'(보고서 F10 — 옛 이름 '조용한 모드') — 목소리만 끄고 글·표정은 그대로. 설정 파일에 기록하므로 잠금 중에는 막는다. 체크 상태는 QuietOn.</summary>
        public Action ToggleQuiet;
        /// <summary>'목소리 끄기' 체크 상태 소스(그릴 때마다 평가).</summary>
        public Func<bool> QuietOn;
        /// <summary>화면 캡처(보고서 F8/C9) — 전역 핫키 '화면 캡처'와 같은 경로(Capture/GlobalHotkey 눌림 → SnippingOverlay 판정·캡처)로 화면 전체를 찍는다.
        /// Pause 키가 없는 키보드의 진입점. 잠긴 채 화면을 찍는 우회 통로가 되면 안 되므로 잠금 중에는 막는다.</summary>
        public Action CaptureScreen;
        /// <summary>일시 방해 금지(보고서 F13) — minutes(30·60)분 동안 리얼톡 캡처·알림 발화를 쉰다. 같은 길이로 켜 둔 상태면 푼다.
        /// 설정 파일에 기록하므로 잠금 중에는 막는다. 체크·남은 시간은 SnoozeRemaining.</summary>
        public Action<int> ToggleSnooze;
        /// <summary>그 길이(30·60)로 켜 둔 일시 방해 금지의 남은 분(올림) — 0이면 꺼짐. 체크 표시와 "(n분 남음)" 문구의 소스(그릴 때마다 평가).</summary>
        public Func<int, int> SnoozeRemaining;
        /// <summary>마이크·리얼톡·생각 모드·상태등 도킹 토글 — 현재 상태는 MicOn/RealTalkOn/ThinkOn/DockLeft가 준다.</summary>
        public Action ToggleMic, ToggleRealTalk, ToggleThink, ToggleDockLeft;
        /// <summary>자비스 모드(대화 + Windows 작업 제어) 마스터 토글 — 설정 탭과 같은 값(jarvis.enabled)을 즉시 저장한다.</summary>
        public Action ToggleJarvis;
        /// <summary>잠금·비밀번호(합친 잠금 탭)·도움말·정보·설정 초기화…·업데이트·앱 다시 시작·종료.</summary>
        public Action OpenLock, OpenGuide, OpenAbout, ResetSettings, OpenUpdate, Restart, Quit;
        /// <summary>토글 항목의 체크 상태 소스 — 메뉴를 그릴 때마다 평가한다.</summary>
        public Func<bool> MicOn, RealTalkOn, ThinkOn, DockLeft;
        /// <summary>자비스 모드 체크 상태 소스.</summary>
        public Func<bool> JarvisOn;
        /// <summary>잠금 화면(LockPanel)이 떠 있는가. null이면 잠금 개념 없음(전부 활성).
        /// 잠금 중에는 앱 다시 시작·종료·캐릭터 보이기만 남기고 전부 비활성 — 트레이/우클릭 메뉴가 잠금 우회
        /// 통로가 되면 안 된다(캐릭터 보이기는 숨은 창의 유일한 복구 경로라 남긴다; 액션 쪽 unlocked() 가드는 심층 방어로 그대로 둔다).</summary>
        public Func<bool> Locked;
    }

    /// <summary>메뉴 항목 테이블 — Win32 비의존(EditMode 테스트 대상). 순서는 스펙 3-3.</summary>
    public static class TrayMenuModel
    {
        /// <summary>항목 목록을 만든다(CommandId는 1부터 순번). 잠금 중에는 앱 다시 시작·종료·캐릭터 보이기만 활성.
        /// 배선이 빠진 항목이 있으면 InvalidOperationException — 설치 시점에 즉사시켜 죽은 항목을 잡는다.</summary>
        public static List<TrayMenuItem> Build(TrayMenuActions a)
        {
            int id = 0;
            // 잠금 중 비활성 판정 — Locked 미배선이면 null(항상 활성). 델리게이트를 항목에
            // 그대로 물려 렌더 시점마다 평가되게 한다(설치 시점 값으로 굳으면 잠금을 못 따라간다).
            Func<bool> lockedGate = a.Locked == null ? null : () => !a.Locked();
            TrayMenuItem Act(string label, Action run) =>
                new() { Kind = TrayItemKind.Action, CommandId = ++id, Label = label, Execute = run, IsEnabled = lockedGate };
            TrayMenuItem Tog(string label, Action run, Func<bool> chk) =>
                new() { Kind = TrayItemKind.Toggle, CommandId = ++id, Label = label, Execute = run, IsChecked = chk, IsEnabled = lockedGate };
            // 잠금 중에도 살아 있어야 하는 항목(앱 다시 시작·종료) — 잠금 상태는 settings.json에
            // 남으므로 재기동해도 잠긴 채 돌아온다(우회가 아니다).
            TrayMenuItem Always(string label, Action run) =>
                new() { Kind = TrayItemKind.Action, CommandId = ++id, Label = label, Execute = run };
            // 잠금 중에도 살아 있어야 하는 토글(캐릭터 보이기) — 창이 숨으면 우클릭 메뉴에 닿을 수 없어 트레이가 유일한 복구 경로다.
            TrayMenuItem AlwaysTog(string label, Action run, Func<bool> chk) =>
                new() { Kind = TrayItemKind.Toggle, CommandId = ++id, Label = label, Execute = run, IsChecked = chk };
            TrayMenuItem Sep() => new() { Kind = TrayItemKind.Separator };
            // 일시 방해 금지(F13) — 체크 토글이고, 켜져 있으면 문구에 남은 분을 붙인다(그릴 때마다 묻는다). 배선이 빠지면 Execute·IsChecked가 null이라 아래 검증이 잡는다.
            TrayMenuItem Snooze(int minutes) => new()
            {
                Kind = TrayItemKind.Toggle, CommandId = ++id, Label = SnoozeLabel(minutes, 0),
                Execute = a.ToggleSnooze == null ? null : () => a.ToggleSnooze(minutes),
                IsChecked = a.SnoozeRemaining == null ? null : () => a.SnoozeRemaining(minutes) > 0,
                LabelSource = a.SnoozeRemaining == null ? null : () => SnoozeLabel(minutes, a.SnoozeRemaining(minutes)),
                IsEnabled = lockedGate,
            };

            // 묶음 순서(2026-10-08 재구성 — 항목은 그대로, 묶음만 성격별로): 창 열기 → 대화 → 듣기·말하기+먼저 말 걸기 → AI 모드 →
            // 캐릭터·화면 → 관리(되돌릴 수 없는 설정 초기화는 맨 아래) → 재시작·종료. 항목은 만드는 순서대로 CommandId를 받으므로 화면 순서대로 만든다.
            var items = new List<TrayMenuItem>
            {
                // ── 창 열기 ──
                Act(Loc.T("설정"), a.OpenSettings),
                // 대화 기록 창(옛 이름 '로그' — 창 제목과 같은 이름, 스펙 §6·용어 사전)
                Act(Loc.T("대화 기록"), a.OpenLogs),
                // 도움말 탭을 연다 — 탭과 같은 이름(스펙 2026-10-16 character-app-ui §3-8 '탭·트레이 이름만 도움말', 옛 '가이드' — 캐릭터 앱 C4d)
                Act(Loc.T("도움말"), a.OpenGuide),
                Sep(),
                // ── 대화 ──
                // 새 대화 시작(F3) — 확인 없이 새 세션을 연다(이전 대화는 대화 기록 창 왼쪽 목록에 남는다 — 캐릭터 앱 C6). 잠금 중에는 막는다.
                Act(Loc.T("새 대화 시작"), a.StartNewConversation),
                // 화면 캡처(F8/C9) — 다음 메시지에 붙일 그림을 찍는다. 전역 핫키와 같은 경로·같은 판정이다.
                // 잠긴 채 화면을 찍어 채팅 첨부로 넘기는 우회 통로가 되면 안 되므로 잠금 중에는 막는다.
                Act(Loc.T("화면 캡처"), a.CaptureScreen),
                Sep(),
                // ── 듣기·말하기 + 먼저 말 걸기(구분선 없이 붙인다 — 메뉴 높이를 아끼려는 결정) ──
                Tog(Loc.T("마이크"), a.ToggleMic, a.MicOn),
                // 목소리 끄기(F10 — 옛 이름 '조용한 모드') — 목소리만 끈다(듣기·말하기 짝이라 마이크 바로 아래). '30분 조용히'(먼저 말 걸기만 쉼)와 같은 말로 다른 일을 해
                // 헷갈렸다 — 하는 일 그대로의 이름(스펙 §6)
                Tog(Loc.T("목소리 끄기"), a.ToggleQuiet, a.QuietOn),
                Tog(Loc.T("리얼톡"), a.ToggleRealTalk, a.RealTalkOn),
            };
            // 일시 방해 금지(F13) — 리얼톡 캡처와 알림 발화를 잠시 쉰다(먼저 말 걸기 쪽이라 리얼톡 바로 아래, SnoozeOptions 순서). 목소리 끄기(목소리만 끔)와는 다른 기능이다 —
            // 이름도 상태등 줄("먼저 말 걸기: 쉬는 중 (n분 남음)")과 같은 '먼저 말 걸기 … 쉬기'(스펙 §6)
            foreach (int minutes in SnoozeOptions) items.Add(Snooze(minutes));
            items.AddRange(new[]
            {
                Sep(),
                // ── AI 모드 ──
                Tog(Loc.T("생각 모드"), a.ToggleThink, a.ThinkOn),
                Tog(Loc.T("자비스 모드"), a.ToggleJarvis, a.JarvisOn),
                Sep(),
                // ── 캐릭터·화면 ──
                // 체크 표시 토글(C10 — 옛 이름 '마스코트 표시') — 숨김 ↔ 표시. 잠금 중에도 살려 둔다: 창이 숨겨진 채 잠기면 트레이가 유일한
                // 복구 경로다. 창을 다시 보이게 해도 보이는 건 잠금 패널이므로 우회가 아니다.
                AlwaysTog(Loc.T("캐릭터 보이기"), a.ToggleMascot, a.MascotVisible),
                // 위치를 설정 파일에 기록하므로 잠금 중에는 막는다(캐릭터 보이기와 달리 복구 필수 경로가 아니다).
                Act(Loc.T("가운데로 불러오기"), a.CenterMascot),
                // 크기까지 처음으로(C12) — 대화 기록 창 말풍선 우클릭에만 있어 찾기 어려웠다. 캐릭터 우클릭 메뉴는 이 표를 그대로 쓰므로
                // (2026-08-19 설계 "트레이와 동일 구성 유지") 트레이에 두면 캐릭터 메뉴에도 생긴다. 대화 기록 창 우클릭에도 남긴다.
                Act(Loc.T("위치·크기 초기화"), a.ResetPlacement),
                // 상태등 도킹 방향 — 설정 창에 칸이 없는 트레이 전용 토글이라 메뉴에 남긴다.
                Tog(Loc.T("상태등 왼쪽에 표시"), a.ToggleDockLeft, a.DockLeft),
                Sep(),
                // ── 관리 ──
                // 잠금·비밀번호 — 합친 잠금 탭(잠그기·앱을 켤 때 잠그기·비밀번호 바꾸기)을 연다. 옛 '잠금'·'비밀번호 관리' 둘이 같은 탭을 열었다(스펙 §6 —
                // 탭만 여는 항목은 탭 이름 그대로). 보안 항목이라 묶음 첫 자리.
                Act(Loc.T("잠금·비밀번호"), a.OpenLock),
                Act(Loc.T("업데이트"), a.OpenUpdate),
                // 정보 탭을 연다 — 탭과 같은 이름(옛 영어 고정 'About me' — 번역도 거치지 않았다, 스펙 §1·§6, 캐릭터 앱 C4d)
                Act(Loc.T("정보"), a.OpenAbout),
                // 일반 탭 맨 아래 '설정 초기화' 빨간 카드가 보이게 연다 — 되돌릴 수 없는 일의 입구라 말줄임표로 '창이 열린다'를 보인다(스펙 §6).
                // 자주 누르는 항목(업데이트·도움말) 옆을 피해 묶음 맨 아래에 둔다.
                Act(Loc.T("설정 초기화…"), a.ResetSettings),
                Sep(),
                // 앱 다시 시작·종료 — 확인을 붙이지 않는다(설정은 저장돼 있고 다시 켜면 그대로다 — 스펙 §6·§9-3)
                Always(Loc.T("앱 다시 시작"), a.Restart),
                Always(Loc.T("종료"), a.Quit),
            });

            // 불변식 검증 — 트레이가 유일 진입점이 되므로(P6에서 씬 아이콘 퇴역)
            // 배선이 빠진 죽은 항목은 설치 시점에 즉사시켜야 발견된다.
            foreach (var it in items)
            {
                if (it.Kind == TrayItemKind.Separator) continue;
                if (it.Execute == null)
                    throw new InvalidOperationException(
                        $"[TrayMenu] '{it.Label}' 항목의 Execute가 null — 실행 경로 배선 누락");
                if (it.Kind == TrayItemKind.Toggle && it.IsChecked == null)
                    throw new InvalidOperationException(
                        $"[TrayMenu] '{it.Label}' 토글의 IsChecked가 null — 상태 소스 배선 누락");
                if (it.Kind == TrayItemKind.Action && it.IsChecked != null)
                    throw new InvalidOperationException(
                        $"[TrayMenu] '{it.Label}' 액션에 IsChecked가 설정됨 — Toggle 종류여야 함");
            }
            return items;
        }

        /// <summary>일시 방해 금지 길이(분) — Build가 이 순서대로 트레이 항목을 만든다(30분·1시간). 문구(SnoozeLabel·SnoozeNotice)는 길이마다 통째 문장이라 길이를 더하면 문구도 더한다.</summary>
        public static readonly int[] SnoozeOptions = { 30, 60 };

        /// <summary>
        /// 일시 방해 금지 항목 문구(번역) — 30분·1시간 두 길이만. remainingMinutes &gt; 0이면 "(n분 남음)"을 붙인 문장 통째로(조각을 잇지 않는다).
        /// 이름은 무엇을 쉬는지 그대로 — '먼저 말 걸기 … 쉬기'(상태등 줄 "먼저 말 걸기: 쉬는 중"과 같은 말, 스펙 §6 — 옛 '30분·1시간 조용히').
        /// </summary>
        public static string SnoozeLabel(int minutes, int remainingMinutes)
        {
            if (minutes >= 60)
                return remainingMinutes > 0 ? Loc.F("먼저 말 걸기 1시간 쉬기 ({0}분 남음)", remainingMinutes) : Loc.T("먼저 말 걸기 1시간 쉬기");
            return remainingMinutes > 0 ? Loc.F("먼저 말 걸기 30분 쉬기 ({0}분 남음)", remainingMinutes) : Loc.T("먼저 말 걸기 30분 쉬기");
        }

        /// <summary>일시 방해 금지를 켜거나 끈 뒤의 짧은 안내(번역) — 무엇을 쉬는지(리얼톡·알림 먼저 말 걸기) 적는다. 목소리 끄기(목소리)와 헷갈리지 않게.</summary>
        public static string SnoozeNotice(int minutes, bool on)
        {
            if (!on) return Loc.T("다시 리얼톡·알림으로 먼저 말을 걸어요");
            return minutes >= 60 ? Loc.T("1시간 동안 리얼톡·알림으로 먼저 말을 걸지 않아요") : Loc.T("30분 동안 리얼톡·알림으로 먼저 말을 걸지 않아요");
        }

        /// <summary>
        /// 모드 토글(리얼톡·생각 모드·자비스 모드)을 켜거나 끈 뒤의 짧은 안내(번역) — 그 모드가 무엇을 하는지 한 줄(점검 2026-11-17 CU-01: 켜도 그 모드가 무엇인지
        /// 화면 어디에도 나오지 않았고, 안내가 나오는 것은 '먼저 말 걸기 쉬기'뿐이었다 — SnoozeNotice와 같은 길로 띄운다). 문장 통째(조각을 잇지 않는다).
        /// </summary>
        public static string ModeNotice(TrayMode mode, bool on)
        {
            switch (mode)
            {
                case TrayMode.RealTalk:
                    return on ? Loc.T("리얼톡을 켰어요 — 화면을 보고 먼저 말을 걸어요") : Loc.T("리얼톡을 껐어요 — 화면을 보지 않아요");
                case TrayMode.Think:
                    return on ? Loc.T("생각 모드를 켰어요 — 답하기 전에 더 오래 생각해요(첫 마디가 늦어져요)") : Loc.T("생각 모드를 껐어요 — 바로 답해요");
                default:
                    return on ? Loc.T("자비스 모드를 켰어요 — 말로 컴퓨터 일을 시킬 수 있어요") : Loc.T("자비스 모드를 껐어요 — 컴퓨터 일은 하지 않고 대화만 해요");
            }
        }

        /// <summary>
        /// 서버가 있어야 도는 모드(리얼톡·생각 모드)를 지금 누를 수 있는가 — 끄는 것은 늘, 켜는 것은 서버에 연결돼 있을 때만(점검 2026-11-17 K-25: 끊긴 동안 켜면
        /// 재접속 시도가 실패할 때마다 도로 꺼져 체크가 들어갔다가 말없이 풀렸다). 못 누르면 부르는 쪽이 NeedsServerNotice를 띄운다.
        /// </summary>
        public static bool CanToggleServerMode(bool nowOn, bool serverConnected) => nowOn || serverConnected;

        /// <summary>서버가 끊긴 동안 리얼톡·생각 모드를 켜려 할 때의 안내(번역).</summary>
        public static string NeedsServerNotice => Loc.T("서버에 연결된 뒤에 켤 수 있어요");

        /// <summary>
        /// 서버에 붙지 못한 동안(끊김·접속 코드 틀림·잠시 막힘) '설정'으로 창을 새로 열면 서버 연결 탭부터 보이는가(점검 2026-11-17 CU-05 — 쓰는 도중 끊기면 원인과
        /// [관리 패널 열기]가 있는 그 탭까지 설정 → 탭 → 버튼 세 번 들어가야 했다. 메뉴 항목은 그대로 두고 도착 탭만 바꾼다). 연결됨·연결 중·준비 중은 평소대로 첫 탭.
        /// 이미 열려 있는 창은 탭을 바꾸지 않는다(부르는 쪽 — 편집 중인 탭을 빼앗지 않게).
        /// </summary>
        public static bool SettingsOpensAtServerTab(ServerLink link)
            => link == ServerLink.Disconnected || link == ServerLink.AccessDenied || link == ServerLink.AccessThrottled;

        /// <summary>
        /// Win32 메뉴(트레이)에 넣을 글 — '&amp;'를 '&amp;&amp;'로 바꾼다. Win32 메뉴는 '&amp;'를 다음 글자의 단축키 밑줄로 먹어 영어 "Lock &amp; password"가
        /// "Lock  password"로 보였다(캐릭터 앱 C9 — C7·C8 검토 후속 I-3). 우클릭 메뉴(TMP)는 글 그대로 그린다. null이면 빈 글.
        /// </summary>
        public static string NativeLabel(string label) => string.IsNullOrEmpty(label) ? string.Empty : label.Replace("&", "&&");
    }
}

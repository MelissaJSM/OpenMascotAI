// ──────────────────────────────────────────────────────────────────────────────
// Settings/LockText.cs
// 잠금 탭·잠금 화면 문구(순수, 스펙 2026-10-16 character-app-ui §3-7·§5-2, 캐릭터 앱 C4c) — 해요체. 비밀번호 바꾸기 결과(빈 칸·맞지 않음·두 칸이 다름·바꿨음),
// 잠금 화면 첫 글(잠겨 있음·잠긴 채로 다시 시작), '비밀번호를 잊었나요?' 되돌리기 안내, 잠금 확인 카드의 기본 비밀번호 안내. 기본 비밀번호가 화면에 보이는
// 문제와 '비밀번호를 잊었나요?'로 잠금이 풀리는 문제는 2단계(공통 §9 잠금 보안)라 문구만 다듬는다 — 동작은 그대로다.
// 오류 셋(빈 칸·맞지 않음·두 칸이 다름)은 무슨 일인지 + 할 일(공통 설계 §5-4 — C4cd 검토 후속 M6, 캐릭터 앱 C9).
// 쓰는 곳: GUI/Lock/LockController(·Recovery)·GUI/Bootstrap/UiRuntimeBootstrap.Tabs(기본 비밀번호 안내).
// EN: Lock tab / lock screen copy in the polite '-yo' style — password-change results, lock-screen prompts, the recovery notice and
//     the default-password hint. Lock security itself is phase 2; only the wording changes here.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Settings
{
    /// <summary>잠금 탭·잠금 화면 문구 — 번역된 글을 돌려준다(EditMode LockTextTests).</summary>
    public static class LockText
    {
        /// <summary>잠금 화면 — 잠금을 켰을 때(옛 "시스템이 잠겨있습니다.").</summary>
        public static string Locked => Loc.T("잠겨 있어요.\n비밀번호를 넣어 주세요.");
        /// <summary>잠금 화면 — 잠긴 채로 앱이 다시 켜졌을 때(옛 "잠긴 상태로 강제 재시작 되었습니다").</summary>
        public static string LockedAfterRestart => Loc.T("잠긴 채로 다시 시작했어요.\n비밀번호를 넣어 주세요.");
        /// <summary>비밀번호 바꾸기 — 빈 칸이 있을 때(옛 "입력칸은 비어있으면 안됩니다." — 할 일까지, C4cd 검토 후속 M6).</summary>
        public static string EmptyField => Loc.T("빈 칸이 있어요. 세 칸을 모두 채워 주세요.");
        /// <summary>비밀번호가 맞지 않을 때 — 잠금 화면과 비밀번호 바꾸기가 같이 쓴다(옛 "비밀번호가 틀렸습니다." — 할 일까지, M6).</summary>
        public static string WrongPassword => Loc.T("비밀번호가 맞지 않아요. 다시 넣어 주세요.");
        /// <summary>비밀번호 바꾸기 — 새 비밀번호 두 칸이 다를 때(옛 "확인용 비밀번호가 일치하지 않습니다." — 할 일까지, M6).</summary>
        public static string Mismatch => Loc.T("새 비밀번호 두 칸이 서로 달라요. 같은 비밀번호를 넣어 주세요.");
        /// <summary>비밀번호 바꾸기 — 바꿨을 때(옛 "비밀번호를 변경했습니다.").</summary>
        public static string Changed => Loc.T("비밀번호를 바꿨어요.");
        /// <summary>잠금 화면 '비밀번호를 잊었나요?' 되돌리기 안내(옛 "…잠금이 풀립니다.\n…남습니다.").</summary>
        public static string RecoveryNotice => Loc.T("설정을 처음 상태로 되돌리면 잠금이 풀려요.\n대화 기록과 기억은 서버에 그대로 남아요.");

        /// <summary>잠금 확인 카드의 기본 비밀번호 안내(옛 "…{0}입니다.") — password는 LockPasswordHasher.DefaultPassword("3545" — 끝소리가 모음이라 '예요').</summary>
        public static string DefaultPasswordHint(string password) => Loc.F("비밀번호를 바꾼 적이 없다면 {0}예요.", password);
    }
}

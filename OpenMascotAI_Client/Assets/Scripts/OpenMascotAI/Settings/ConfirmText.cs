// ──────────────────────────────────────────────────────────────────────────────
// Settings/ConfirmText.cs
// 새로 붙이는 확인 창의 문구(순수 — 스펙 2026-10-16 character-app-ui §9-2, 공통 설계 §5-4: 제목은 하려는 일, 본문은 무엇이 바뀌거나 지워지는지와 되돌릴 수
// 있는지, 버튼은 동사). 캐릭터 앱 C5 — 일반 탭 언어 바꾸기([확인]이 앱을 다시 시작한다 — 묻는 판정은 Layout/SettingsFooterModel.NeedsLanguageRestartConfirm).
// 캐릭터 앱 C6 — 확인 없이 지워지던 넷: 소리·마이크 탭 내 목소리 등록 지우기, 자비스 탭 '다시 묻지 않기'로 허용한 것 모두 지우기, 표정·모션 창 만든 표정·모션
// 지우기와 부위 삭제. 위험한 동작의 확인 버튼은 빨강(부르는 쪽이 칠한다 — 자비스 허용 지우기는 다시 물어볼 뿐이라 빨강이 아니다, 스펙 표 그대로).
// 부르는 곳: GUI/SettingsUi/SettingsSaveStatusView(설정 창 '저장하지 않고 닫을까요?' 카드 껍데기를 복제한 언어 바꾸기 카드)·VoiceTabController·JarvisTabController
// (설정 창 인라인 확인 카드 — GUI/Widgets/InlineConfirmCard)·GUI/CharacterUi/CharacterMappingController(그 창의 확인 카드).
// EditMode ConfirmTextTests·PureUiTextDumpTests(글 모으기)가 본다.
// EN: Copy for the new confirmations (spec §9-2) — the title says what is about to happen, the body what changes or goes and whether it
//     can be undone, the buttons are verbs. C5: changing the UI language (OK restarts the app). C6: deleting the voice enrollment, clearing
//     Jarvis' remembered approvals, deleting the auto-created expressions/motions and deleting a part group.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Settings
{
    /// <summary>확인 창 문구(번역됨 — 부를 때마다 지금 언어로).</summary>
    public static class ConfirmText
    {
        /// <summary>확인 창의 [취소] — 아무것도 하지 않고 접는다.</summary>
        public static string Cancel => Loc.T("취소");

        // ── 일반 탭 · 언어 바꾸기([확인]을 눌렀을 때, 고친 언어가 지금과 다를 때만) ──
        /// <summary>카드 머리 — 하려는 일.</summary>
        public static string LanguageTitle => Loc.T("언어 바꾸기");
        /// <summary>본문 — 바꾸면 앱이 다시 시작된다.</summary>
        public static string Language => Loc.T("언어를 바꾸면 앱이 다시 시작돼요. 지금 저장하고 다시 시작할까요?");
        /// <summary>확인 버튼 — 저장하고 다시 시작한다([취소]는 설정 창에 그대로 남는다).</summary>
        public static string LanguageOk => Loc.T("저장하고 다시 시작");

        // ── 소리·마이크 탭 · 내 목소리 등록 지우기 ──
        /// <summary>본문 — 지우면 다시 모든 목소리에 반응하고, 되살리려면 문장 5개를 다시 읽어야 한다.</summary>
        public static string SpeakerDelete => Loc.T("내 목소리 등록을 지울까요? 지우면 다시 모든 목소리에 반응해요. 다시 쓰려면 문장 5개를 다시 읽어야 해요.");
        /// <summary>확인 버튼(빨강).</summary>
        public static string SpeakerDeleteOk => Loc.T("등록 지우기");

        // ── 자비스 탭 · '다시 묻지 않기'로 허용한 것 모두 지우기 ──
        /// <summary>본문 — count = 지금 기억한 허용 수. 지우면 다음부터 그 일들도 다시 묻는다.</summary>
        public static string AllowClear(int count) => Loc.F("기억해 둔 허용 {0}개를 지울까요? 다음부터 그 일들도 한 번 더 물어봐요.", count);
        /// <summary>확인 버튼(행 버튼과 같은 이름 — 빨강이 아니다).</summary>
        public static string AllowClearOk => Loc.T("모두 지우기");
        /// <summary>
        /// 펼쳐 둔 '모두 지우기' 확인(AllowClear(shownCount))이 지금 목록(nowCount)과 맞지 않는가 — 비었거나 수가 달라졌으면 true. 그때 카드를 접는다(옛 수로 묻지 않게 —
        /// C5·C6 검토 후속 I2, GUI/SettingsUi/JarvisTabController가 목록을 다시 칠할 때 본다).
        /// </summary>
        public static bool AllowClearStale(int shownCount, int nowCount) => nowCount <= 0 || nowCount != shownCount;

        // ── 표정·모션 창 · 만든 표정·모션 지우기 ──
        /// <summary>본문 — count = 캐릭터 폴더의 자동 생성 파일(oma_) 수. 연결이 풀리고, 원래 파일은 그대로며 다시 만들 수 있다.</summary>
        public static string GeneratedDelete(int count)
            => Loc.F("자동으로 만든 표정·모션 파일 {0}개를 지울까요? 연결도 풀려요. 캐릭터 원래 파일은 그대로고, [표정·모션 만들기]로 다시 만들 수 있어요(직접 고른 켜고 끄기는 처음으로 돌아가요).", count);
        /// <summary>확인 버튼(빨강 — 영어는 문맥으로 "Delete", 자비스 기록의 [지우기] "Clear"와 다르다).</summary>
        public static string GeneratedDeleteOk => Loc.T("지우기", ctx: "만든 표정·모션");

        // ── 표정·모션 창 · 부위 삭제 ──
        /// <summary>본문 — name = 지울 부위(파츠 그룹) 이름(사용자 데이터). 그 부위에 연결한 터치 반응도 함께 사라진다.</summary>
        public static string GroupDelete(string name) => Loc.F("'{0}' 부위를 지울까요? 이 부위에 연결한 터치 반응도 함께 사라져요.", name);
        /// <summary>확인 버튼(빨강 — 행 버튼과 같은 이름).</summary>
        public static string GroupDeleteOk => Loc.T("삭제");
    }
}

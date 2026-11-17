// ──────────────────────────────────────────────────────────────────────────────
// Characters/Ui/MappingWindowModel.cs
// 표정·모션 설정 창(옛 '캐릭터 매핑')의 글과 규칙(순수 — 캐릭터 앱 C8, 스펙 2026-10-16 character-app-ui §7·§4-7·§9-1 ⑧·§5-1): 고급 카드 둘(부위별 터치 반응·진단 —
// 결정 8, 같은 '고급 설정 보기'를 따른다), 제목 옆 '바로 저장'과 맨 위 한 줄, 버튼과 버튼 위 안내, 결과 한 줄(만들기·지우기·다시 배정 — 기본 보기에서도 보이는 상태
// 줄), 빈 목록 경고, 실패 알림(제목 = 하려던 일, 본문 = 무슨 일인지 + 할 일, 원문·경로는 '▸ 자세히' — 부르는 쪽이 CharacterAlert.Show(제목, 본문, 자세히)).
// 진단(로드·재빌드 기록)은 개발자가 읽는 글이라 번역하지 않고 설정 창 '개발자 도구' 탭 '캐릭터' 카드로 보낸다 — 이 창의 진단 카드(고급)는 그곳을 가리킨다.
// 부르는 곳: GUI/CharacterUi/CharacterMappingController(.AutoGenerate·.Motions). EditMode MappingWindowModelTests.
// EN: Copy and rules for the expressions & motions window — the two advanced cards, the "Saves instantly" note, button labels and hints,
//     the result line shown in the simple view, the empty-list warning and the failure alerts (raw detail goes into the Details fold).
//     Load/rebuild diagnostics are developer output and move to the Developer tools tab; the advanced diagnostics card points there.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Characters.Ui
{
    /// <summary>표정·모션 설정 창의 글과 고급 카드 규칙.</summary>
    public static class MappingWindowModel
    {
        /// <summary>고급 카드(스펙 §4-7 — 결정 8): 부위별 터치 반응(GroupCard)·진단(DiagCard). 창의 다른 카드는 기본이다.</summary>
        public static readonly IReadOnlyList<string> AdvancedCards = new[] { "GroupCard", "DiagCard" };

        /// <summary>카드가 보이는가 — 고급 카드는 '고급 설정 보기'가 켜졌을 때만, 나머지는 늘.</summary>
        public static bool IsCardShown(string cardName, bool advanced) => advanced || !AdvancedCards.Contains(cardName);

        // ── 바로 저장(스펙 §9-1 ⑧ — 창의 모든 변경은 그 자리에서 캐릭터 파일에 저장된다) ──
        /// <summary>맨 위 한 줄 — 바로 저장되고, 처음부터 다시 하는 길은 [폴더 파일로 다시 배정].</summary>
        public const string SaveNote = "바꾸면 바로 저장돼요. 연결을 처음부터 다시 하려면 [폴더 파일로 다시 배정]을 쓰세요.";   // loc-key
        /// <summary>
        /// 제목 줄 '바로 저장' 배지의 풍선 — 설정 창 배지의 "[취소]로 되돌릴 수 없어요"는 이 창에서 헷갈린다(이 창의 [취소]는 확인 카드의 것 — 캐릭터 앱 C9,
        /// C7·C8 검토 후속 M-12). 무엇이 저장되고 어떻게 되돌리는지만.
        /// </summary>
        public const string SaveBadgeTip = "바꾸는 즉시 캐릭터 설정 파일에 저장돼요. 되돌리려면 다시 바꿔 주세요.";   // loc-key

        // ── 버튼(제목은 실패 알림의 제목으로도 쓴다 — 하려던 일) ──
        /// <summary>[표정·모션 만들기].</summary>
        public const string GenerateTitle = "표정·모션 만들기";   // loc-key
        /// <summary>[폴더 파일로 다시 배정](옛 [폴더 파일로 자동 배정] — 씬 버튼 글 Settings/SettingsLayoutSpec.MappingAutoMapLabel과 같은 글).</summary>
        public const string AutoMapTitle = "폴더 파일로 다시 배정";   // loc-key
        /// <summary>[만든 표정·모션 지우기](옛 [만든 표정·모션 삭제]) — 만든 파일이 있을 때 [표정·모션 만들기] 자리의 이름.</summary>
        public const string DeleteGeneratedTitle = "만든 표정·모션 지우기";   // loc-key
        /// <summary>3D 캐릭터에서 꺼진 [표정·모션 만들기]의 이름 — 꺼진 까닭을 버튼에(2D만 된다).</summary>
        public const string Only2DFormat = "{0} (2D 전용)";   // loc-key

        /// <summary>[표정·모션 만들기] 자리 버튼의 이름 — 3D는 "(2D 전용)", 2D는 만든 파일이 있으면 [만든 표정·모션 지우기].</summary>
        public static string GenerateButtonLabel(bool vrm, bool generated)
            => vrm ? Loc.F(Only2DFormat, Loc.T(GenerateTitle)) : Loc.T(generated ? DeleteGeneratedTitle : GenerateTitle);

        // ── 버튼 위 안내(ActionsHint — 씬의 자리 글은 비웠다, 창이 열릴 때마다 이 글) ──
        /// <summary>만들기 안내.</summary>
        public const string GenerateHint = "표정·모션 만들기: 이 캐릭터에 맞는 표정·모션을 새로 만들어 목록에 '자동 생성'으로 넣어요(캐릭터 원래 파일은 그대로).";   // loc-key
        /// <summary>지우기 안내(스펙 §7).</summary>
        public const string DeleteGeneratedHint = "만든 표정·모션 지우기: 자동으로 만든 파일만 지우고 연결을 풀어요(캐릭터 원래 파일은 그대로).";   // loc-key
        /// <summary>다시 배정 안내.</summary>
        public const string AutoMapHint = "폴더 파일로 다시 배정: 폴더의 표정·모션 파일을 이름에 맞춰 처음부터 다시 연결해요(직접 고른 연결은 풀려요).";   // loc-key
        /// <summary>3D 안내(스펙 §7 — 옛 진단 카드 맨 앞 줄, 폴더 이름은 진단 카드(고급)에).</summary>
        public const string VrmHint = "3D 캐릭터는 폴더의 움직임 파일과 기본 제공 움직임을 함께 보여 줘요. 표정·모션 만들기는 2D 캐릭터만 돼요.";   // loc-key

        /// <summary>버튼 위 안내 두 줄 — 첫 줄은 3D 안내 또는 만들기·지우기 안내, 둘째 줄은 다시 배정 안내.</summary>
        public static string ActionsHint(bool vrm, bool generated)
            => (vrm ? Loc.T(VrmHint) : Loc.T(generated ? DeleteGeneratedHint : GenerateHint)) + "\n" + Loc.T(AutoMapHint);

        // ── 상태 줄(맨 위 한 줄 아래 — 기본 보기에서도 보인다, 다음에 창을 다시 채우면 지운다) ──
        /// <summary>목록 카드가 켜진 모션 0개일 때 카드 안의 한 줄(스펙 §7 — 옛 '⚠ 체크된 모션이 없어…').</summary>
        public const string EmptyListHint = "켜진 모션이 없어서 이 목록의 움직임은 나오지 않아요.";   // loc-key
        /// <summary>[캐릭터에서 고르기]를 누른 뒤 — 다음 클릭 한 번을 부위로 받는다.</summary>
        public const string PickHint = "캐릭터에서 이 부위로 쓸 곳을 눌러 주세요(창을 닫으면 그만둬요).";   // loc-key
        /// <summary>다시 배정 결과(옛 '폴더 파일로 다시 배정했습니다.').</summary>
        public const string AutoMapDone = "폴더 파일로 다시 배정했어요.";   // loc-key
        /// <summary>만들기 결과 틀(스펙 §7).</summary>
        public const string GenerateDoneFormat = "만들었어요 — 표정 {0}개 · 대기 모션 {1}개 · 터치 반응 {2}개 · 민감 부위 반응 {3}개 · 머리 쓰다듬기 {4}개";   // loc-key
        /// <summary>지우기 결과 틀.</summary>
        public const string DeleteGeneratedDoneFormat = "만든 표정·모션 파일 {0}개를 지웠어요.";   // loc-key
        /// <summary>결과 뒤에 붙는 저장 실패 한 줄(옛 '⚠ 매니페스트 저장 실패 — 다음 실행에는 연결…이 남지 않습니다' — 알림 창도 함께 뜬다).</summary>
        public const string NotSavedNote = "다만 캐릭터 설정 파일을 저장하지 못해 앱을 다시 켜면 이번 변경이 사라져요.";   // loc-key
        /// <summary>창을 채우다 실패했을 때(옛 '⚠ 매핑 정보를 채우지 못했습니다: {0} — {1}' — 원문은 앱 기록에).</summary>
        public const string FillFailed = "목록을 채우지 못했어요. [목록 새로고침]을 눌러 보세요.";   // loc-key

        /// <summary>만들기 결과 한 줄.</summary>
        public static string GenerateDone(int expressions, int idle, int touch, int sensitive, int head)
            => Loc.F(GenerateDoneFormat, expressions, idle, touch, sensitive, head);
        /// <summary>지우기 결과 한 줄.</summary>
        public static string DeleteGeneratedDone(int files) => Loc.F(DeleteGeneratedDoneFormat, files);
        /// <summary>결과 한 줄에 저장 실패를 붙인다(saved면 그대로).</summary>
        public static string WithSaveResult(string line, bool saved) => saved ? line : line + "\n" + Loc.T(NotSavedNote);

        // ── 부위(고급 카드) ──
        /// <summary>[부위 추가]가 붙이는 새 부위의 이름 틀(옛 '그룹 {0}').</summary>
        public const string NewPartFormat = "부위 {0}";   // loc-key
        /// <summary>[부위 추가]가 붙이는 n번째 부위의 이름.</summary>
        public static string NewPartName(int n) => Loc.F(NewPartFormat, n);

        /// <summary>자동 부위(2D 머리·몸·가슴·아래 / 3D 가슴·아래 — CharacterManifest.IsAutoGroup)의 [삭제]를 받지 않을 때 상태 줄에 보이는 글의 틀({0} = 부위 이름) —
        /// 지워서 저장해도 캐릭터를 다시 불러오면 되살아나 "지워졌다가 돌아오는" 것으로 보였다(점검 2026-11-17 K-21).</summary>
        public const string AutoPartKeptFormat = "'{0}'은(는) 캐릭터를 불러올 때마다 자동으로 만들어지는 부위라 지울 수 없어요.";   // loc-key
        /// <summary>자동 부위는 지울 수 없다는 상태 줄 글.</summary>
        public static string AutoPartKept(string name) => Loc.F(AutoPartKeptFormat, name ?? "");

        // ── 진단 카드(고급 — 기술 기록은 개발자 도구로) ──
        /// <summary>진단 카드 글 — 기술 기록이 있는 곳(번역하지 않는 개발자 글이라 이 창에 쏟지 않는다).</summary>
        public const string DiagnosticsPointer = "캐릭터를 불러올 때 남긴 기술 기록은 설정 창 '개발자 도구' 탭의 '캐릭터' 카드에 있어요.";   // loc-key
        /// <summary>3D 캐릭터의 기본 제공 움직임이 든 폴더(진단 카드 — 스펙 §7 '폴더 이름은 자세히').</summary>
        public const string BuiltinFolderFormat = "기본 제공 움직임 폴더: {0}";   // loc-key

        /// <summary>진단 카드 글 — 가리키는 줄, 3D면 기본 제공 움직임 폴더(앱 폴더 기준 상대 경로).</summary>
        public static string DiagnosticsCardText(bool vrm)
            => Loc.T(DiagnosticsPointer) + (vrm ? "\n" + Loc.F(BuiltinFolderFormat, CharacterPaths.PackDirName + "/" + CharacterPaths.DefaultVrmaDirName) : "");

        // ── 실패 알림(CharacterAlert — 제목 = 하려던 일, 본문 = 무슨 일인지 + 할 일, 원문·경로는 '▸ 자세히') ──
        /// <summary>캐릭터 파일(model3·vrm)을 읽지 못해 다시 배정·만들기를 하지 않았다.</summary>
        public const string ReadFailed = "캐릭터 파일을 읽지 못해 아무것도 바꾸지 않았어요. 캐릭터 폴더의 파일이 그대로 있는지 확인해 주세요.";   // loc-key
        /// <summary>캐릭터를 아직 다 불러오지 못했다(만들기).</summary>
        public const string NotLoaded = "캐릭터를 아직 다 불러오지 못했어요. 잠시 뒤 다시 해 주세요.";   // loc-key
        /// <summary>캐릭터 설정의 model3 경로가 잘못됐거나 캐릭터 폴더 밖이다(만들기).</summary>
        public const string BadModelPath = "캐릭터 파일 위치를 알 수 없어 만들지 않았어요. [폴더 파일로 다시 배정]을 한 뒤 다시 해 주세요.";   // loc-key
        /// <summary>만들 수 있는 것이 없었다(움직일 부분을 찾지 못함) — 할 일은 캐릭터의 원래 파일을 연결하는 길(캐릭터 앱 C9 — C7·C8 검토 후속 M-12: 전에는 할 일이 없었다).</summary>
        public const string NothingToBuild = "이 캐릭터에서는 표정·모션을 만들 수 없었어요. 움직일 수 있는 부분을 찾지 못했어요. 캐릭터 폴더의 표정·모션 파일은 [폴더 파일로 다시 배정]으로 연결할 수 있어요.";   // loc-key
        /// <summary>만든 파일을 하나도 쓰지 못했다.</summary>
        public const string WriteFailed = "만든 파일을 캐릭터 폴더에 저장하지 못했어요. 폴더 쓰기 권한과 디스크 공간을 확인해 주세요.";   // loc-key
        /// <summary>모션 미리보기 실패 알림의 제목.</summary>
        public const string PreviewTitle = "미리보기";   // loc-key
        /// <summary>모션 미리보기 실패(옛 '로드되지 않은 모션입니다: {0}'·'모션 파일을 읽을 수 없습니다: {0}' — 파일은 자세히). 할 일은 그 파일을 보는 것(C9 — 검토 후속 M-12).</summary>
        public const string PreviewFailed = "이 움직임을 불러오지 못해 미리 보여 줄 수 없어요. '▸ 자세히'의 파일이 그대로 있는지 확인해 주세요.";   // loc-key
    }
}

// ──────────────────────────────────────────────────────────────────────────────
// Characters/Ui/CharacterUiModel.cs
// 설정창 캐릭터 카드·매핑 창의 순수 로직: 드롭다운 옵션 구성(캐릭터·표정·VRM 표정 키), 3D 뷰 슬라이더 ↔ 실제 값 환산, 폴더 파일 필터,
// 진단 텍스트 조립, 모션 체크리스트 후보/내장 키/프리셋 일괄 선택, 캐릭터 카드 문구(삭제·되돌리기 확인·실패 알림 — 캐릭터 앱 C4a)와 [삭제] 자리가 되돌리기인지
// (캐릭터가 없거나 기본 캐릭터 — C4a 검토 후속). 표정 고르기 목록·3D 표준 키의 표시 이름은 MappingNames(캐릭터 앱 C8 — 파일 경로·키 대신 이름, 원래 값은 풍선),
// 캐릭터 설정 파일 저장 실패 알림은 본문 + '▸ 자세히'(ManifestSaveFailedBody·Detail — 스펙 §7). Unity 위젯을 모르므로 EditMode 테스트가 덮는다.
// CharacterCardController·CharacterMappingController(.Motions/.Expressions)가 호출한다.
// EN: Pure view-model helpers for the character settings card and mapping window — dropdown option building, slider/value mapping,
//     folder file filtering, diagnostics text, and motion-checklist candidates/presets. No Unity widgets; covered by EditMode tests.
//     Called by CharacterCardController and CharacterMappingController.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Characters.Ui
{
    /// <summary>설정창 캐릭터 블록·매핑 창의 순수 로직(스펙 §6.2). Unity 위젯과 무관 — EditMode 테스트 대상.</summary>
    public static class CharacterUiModel
    {
        /// <summary>캐릭터 드롭다운이 비었을 때의 유일한 항목 문구.</summary>
        public static string NoCharacterLabel => Loc.T("(캐릭터 없음)");
        /// <summary>표정 드롭다운 첫 항목("없음", id "") 문구.</summary>
        public static string NoneLabel => Loc.T("없음");
        /// <summary>캐릭터 로드 중 상태 문구(StatusText).</summary>
        public static string LoadingLabel => Loc.T("불러오는 중…");
        /// <summary>진단 줄이 하나도 없을 때의 본문 문구.</summary>
        public static string NoDiagnosticsLabel => Loc.T("(진단 없음)");
        /// <summary>최근 재빌드 진단 구획 머리말 — 로드 진단과 섞이지 않게 구분한다.</summary>
        public static string RebuildHeader => Loc.T("— 최근 재빌드 —");
        /// <summary>재빌드는 텍스처·파라미터 배선을 다시 조사하지 않는다는 안내(진단 맨 끝 — 개발자 도구 '캐릭터' 카드, 해요체 — 캐릭터 앱 C8).</summary>
        public static string DiagnosticsFooter => Loc.T("(텍스처·파라미터 연결 정보는 캐릭터를 다시 불러와야 바뀌어요)");
        /// <summary>
        /// 그림 품질 드롭다운의 표시 순서(TextureQualityOrder와 같은 인덱스) — 실제 표시 문구는 씬 드롭다운 옵션(Settings/SettingsLayoutSpec.DropdownOptions["TextureQuality"]가
        /// 굽는다, 캐릭터 앱 C4a)이 가진다. EditMode CharacterUiModelTests가 두 표가 같은지 본다.
        /// </summary>
        public static readonly string[] TextureQualityLabels = { "원본", "메모리 절약(BC3)", "줄이기(4096)", "더 줄이기(2048)" };   // loc-ignore — 런타임 미사용(표시는 씬 드롭다운 옵션)

        // ── 3D 뷰 슬라이더(0..1) ↔ 실제 범위 — 스펙 §4.7: 조명 0.2~2.0, 상하 ±15°, 좌우 ±45° ──
        public const float LightMin = 0.2f, LightMax = 2f;
        // 회전 한계는 CharacterState가 단일 출처다(설정 로드 정화·드라이버 클램프와 같은 값).
        public const float PitchRange = Settings.CharacterState.CameraPitchLimit;
        public const float YawRange = Settings.CharacterState.CameraYawLimit;
        /// <summary>슬라이더 값(0..1, 밖은 클램프) → [min, max] 선형 환산.</summary>
        public static float Slider01ToRange(float t, float min, float max) => min + Mathf.Clamp01(t) * (max - min);
        /// <summary>[min, max] 값 → 슬라이더 0..1(클램프). max ≤ min이면 0.</summary>
        public static float RangeToSlider01(float v, float min, float max) => max > min ? Mathf.Clamp01((v - min) / (max - min)) : 0f;
        /// <summary>조명 슬라이더 → 조명 세기(LightMin..LightMax).</summary>
        public static float LightFromSlider(float t) => Slider01ToRange(t, LightMin, LightMax);
        /// <summary>조명 세기 → 조명 슬라이더.</summary>
        public static float LightToSlider(float v) => RangeToSlider01(v, LightMin, LightMax);
        /// <summary>상하 슬라이더 → 카메라 피치(도, ±PitchRange).</summary>
        public static float PitchFromSlider(float t) => Slider01ToRange(t, -PitchRange, PitchRange);
        /// <summary>카메라 피치(도) → 상하 슬라이더.</summary>
        public static float PitchToSlider(float v) => RangeToSlider01(v, -PitchRange, PitchRange);
        /// <summary>좌우 슬라이더 → 카메라 요(도, ±YawRange).</summary>
        public static float YawFromSlider(float t) => Slider01ToRange(t, -YawRange, YawRange);
        /// <summary>카메라 요(도) → 좌우 슬라이더.</summary>
        public static float YawToSlider(float v) => RangeToSlider01(v, -YawRange, YawRange);
        /// <summary>텍스처 품질 드롭다운 인덱스 ↔ enum 대응표(TextureQualityLabels와 같은 순서).</summary>
        static readonly TextureQuality[] TextureQualityOrder = { TextureQuality.Original, TextureQuality.CompressedBC3, TextureQuality.Down4096, TextureQuality.Down2048 };

        /// <summary>드롭다운 한 벌 — 표시 문구·항목 식별자·선택 인덱스(없으면 0).</summary>
        public sealed class Options
        {
            /// <summary>표시 문구(드롭다운 옵션 순서).</summary>
            public readonly List<string> Labels = new List<string>();
            public readonly List<string> Ids = new List<string>();   // 항목별 식별자(캐릭터 id / 파일 상대경로, "없음"은 "")
            /// <summary>현재 값에 해당하는 항목 인덱스 — 못 찾으면 0(첫 항목).</summary>
            public int SelectedIndex;
        }

        /// <summary>캐릭터 드롭다운: [2D]/[3D] 배지 + 표시명(같은 이름이 둘 이상이면 "(id)"를 덧붙여 구분), currentId(대소문자 무시)가 선택. 목록이 비면 "(캐릭터 없음)" 하나.</summary>
        public static Options BuildCharacterOptions(IReadOnlyList<CharacterEntry> entries, string currentId)
        {
            var o = new Options();
            if (entries == null || entries.Count == 0) { o.Labels.Add(NoCharacterLabel); return o; }
            var nameCount = entries.GroupBy(e => e.DisplayName, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                var badge = e.Manifest != null && e.Manifest.Kind == CharacterKind.Vrm ? "[3D] " : "[2D] ";
                o.Labels.Add(badge + (nameCount[e.DisplayName] > 1 ? $"{e.DisplayName} ({e.Id})" : e.DisplayName));
                o.Ids.Add(e.Id);
                if (string.Equals(e.Id, currentId, StringComparison.OrdinalIgnoreCase)) o.SelectedIndex = i;
            }
            return o;
        }

        // ── VRM 표정 키 옵션(3D 표정·모션 창): 프리셋(감정 6개, 표시 순서 고정·한국어 이름 — MappingNames.VrmPresetNames, 키는 풍선) → 커스텀(이름 순). blink/aa 등 절차 키는 제외.
        static readonly string[] VrmPresetOrder = { "happy", "angry", "sad", "relaxed", "surprised", "neutral" };
        /// <summary>립싱크·깜빡임·시선 등 런타임이 절차적으로 구동하는 VRM 표정 키 — 감정 슬롯에 매핑할 대상이 아니라 드롭다운에서 뺀다.</summary>
        static readonly HashSet<string> VrmProceduralKeys = new HashSet<string>(StringComparer.Ordinal) { "aa", "ih", "ou", "ee", "oh", "blink", "blinkLeft", "blinkRight", "lookUp", "lookDown", "lookLeft", "lookRight" };

        /// <summary>VRM 표정 드롭다운: 없음 → (로딩 슬롯·슬롯 미지정·현재 값이 합성 키이면) 합성 로딩 → 프리셋(한국어 이름) → 커스텀(키 그대로 — 사용자 데이터, 절차 키 제외).</summary>
        public static Options BuildVrmExpressionOptions(IEnumerable<string> expressionKeys, string currentKey, string slot = null)
        {
            var o = new Options();
            o.Labels.Add(NoneLabel); o.Ids.Add("");
            var keys = new HashSet<string>(expressionKeys ?? Array.Empty<string>(), StringComparer.Ordinal);
            void Add(string key, string label) { if (string.Equals(key, currentKey, StringComparison.Ordinal)) o.SelectedIndex = o.Ids.Count; o.Labels.Add(label); o.Ids.Add(key); }
            if (slot == null || slot == EmotionSlots.Loading || string.Equals(currentKey, OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.LoadingKey, StringComparison.Ordinal))
                Add(OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.LoadingKey, OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.LoadingLabel);
            foreach (var key in VrmPresetOrder) if (keys.Contains(key)) Add(key, MappingNames.VrmKeyLabel(key));
            var presetSet = new HashSet<string>(VrmPresetOrder, StringComparer.Ordinal);
            foreach (var k in keys.Where(k => !presetSet.Contains(k) && !VrmProceduralKeys.Contains(k)).OrderBy(k => k, StringComparer.Ordinal)) Add(k, k);
            return o;
        }

        /// <summary>본 그룹 토큰 입력(쉼표 구분) → VrmBoneGroups.All 기준 정규화(대소문자 무시)·중복 제거·미지 토큰 제외.</summary>
        public static string[] ParseBoneTokens(string text)
        {
            var result = new List<string>();
            foreach (var raw in ParsePrefixes(text))
            {
                var hit = OpenMascotAI.Characters.Vrm.VrmBoneGroups.All.FirstOrDefault(g => string.Equals(g, raw, StringComparison.OrdinalIgnoreCase));
                if (hit != null && !result.Contains(hit)) result.Add(hit);
            }
            return result.ToArray();
        }

        /// <summary>텍스처 품질 enum → 드롭다운 인덱스(미지 값은 0 = 원본).</summary>
        public static int TextureQualityToIndex(TextureQuality q) { int i = Array.IndexOf(TextureQualityOrder, q); return i < 0 ? 0 : i; }
        /// <summary>드롭다운 인덱스 → 텍스처 품질 enum(범위 밖은 Original).</summary>
        public static TextureQuality TextureQualityFromIndex(int i) => i >= 0 && i < TextureQualityOrder.Length ? TextureQualityOrder[i] : TextureQuality.Original;

        /// <summary>캐릭터 폴더 파일 중 .exp3.json — 정규화·중복 제거·정렬(Filter).</summary>
        public static List<string> ExpressionFiles(IEnumerable<string> folderFiles) => Filter(folderFiles, ".exp3.json");
        /// <summary>캐릭터 폴더 파일 중 .motion3.json — 정규화·중복 제거·정렬(Filter).</summary>
        public static List<string> MotionFiles(IEnumerable<string> folderFiles) => Filter(folderFiles, ".motion3.json");
        /// <summary>캐릭터 폴더 파일 중 .vrma — 정규화·중복 제거·정렬(Filter).</summary>
        public static List<string> VrmaFiles(IEnumerable<string> folderFiles) => Filter(folderFiles, ".vrma");
        /// <summary>확장자(대소문자 무시)로 거른 뒤 상대 경로 정규화·중복 제거(대소문자 무시)·Ordinal 정렬. null 입력은 빈 목록.</summary>
        static List<string> Filter(IEnumerable<string> files, string ext)
            => (files ?? Array.Empty<string>()).Select(CharacterPaths.NormalizeRelative)
                .Where(f => f.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f, StringComparer.Ordinal).ToList();

        /// <summary>
        /// 2D 표정 드롭다운: "없음" → 폴더의 .exp3.json(정렬순). currentFile(대소문자 무시)이 선택. 이름은 MappingNames.ExpressionLabels(자동 생성은 "기쁨 (자동 생성)",
        /// 캐릭터 파일은 폴더·확장자를 뺀 이름 — 캐릭터 앱 C8), 파일 경로는 Ids(풍선 도움말).
        /// </summary>
        public static Options BuildExpressionOptions(IEnumerable<string> folderFiles, string currentFile)
        {
            var o = new Options();
            o.Labels.Add(NoneLabel); o.Ids.Add("");
            var files = ExpressionFiles(folderFiles);
            var labels = MappingNames.ExpressionLabels(files);
            for (int i = 0; i < files.Count; i++)
            {
                if (string.Equals(files[i], currentFile, StringComparison.OrdinalIgnoreCase)) o.SelectedIndex = o.Ids.Count;
                o.Labels.Add(labels[i]); o.Ids.Add(files[i]);
            }
            return o;
        }

        /// <summary>드롭다운 선택 인덱스 → 파일 상대 경로("없음"·범위 밖·null은 "").</summary>
        public static string ExpressionFileFromIndex(Options o, int index) => o != null && index >= 0 && index < o.Ids.Count ? o.Ids[index] : "";

        /// <summary>체크리스트 토글 → 배열 갱신(순서 보존, 중복 없음).</summary>
        public static string[] ToggleInList(string[] list, string file, bool on)
        {
            var l = new List<string>(list ?? Array.Empty<string>());
            int idx = l.FindIndex(x => string.Equals(x, file, StringComparison.OrdinalIgnoreCase));
            if (on && idx < 0) l.Add(file);
            else if (!on && idx >= 0) l.RemoveAt(idx);
            return l.ToArray();
        }

        /// <summary>목록에 파일이 있는가(대소문자 무시, null 목록은 false) — 체크리스트 체크 상태 판정.</summary>
        public static bool Contains(string[] list, string file)
            => list != null && list.Any(x => string.Equals(x, file, StringComparison.OrdinalIgnoreCase));

        /// <summary>쉼표 구분 입력 → 앞뒤 공백을 뗀 비어 있지 않은 토큰 배열(드로어블 접두사·본 그룹 입력칸 공용).</summary>
        public static string[] ParsePrefixes(string text)
            => string.IsNullOrWhiteSpace(text) ? Array.Empty<string>()
               : text.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
        /// <summary>ParsePrefixes의 역 — 입력칸 표시용 ", " 결합(null은 "").</summary>
        public static string JoinPrefixes(string[] prefixes) => prefixes == null ? "" : string.Join(", ", prefixes);

        /// <summary>카드 상태 줄: 로드 중이면 "불러오는 중…", 아니면 오류 문구(없으면 빈 문자열).</summary>
        public static string StatusText(bool loading, string error) => loading ? LoadingLabel : (error ?? "");

        // ── 캐릭터 카드 문구(스펙 2026-10-16 character-app-ui §3-1·§5-2, 캐릭터 앱 C4a) — 해요체, 무슨 일인지 + 할 일, 원문(이유·경로)은 '▸ 자세히' ──
        /// <summary>[캐릭터 가져오기] 파일 고르기 창 제목.</summary>
        public static string ImportDialogTitle => Loc.T("캐릭터 파일 고르기");

        /// <summary>
        /// [캐릭터 가져오기] 파일 고르기 창의 확장자 필터("설명|패턴" 세 쌍) — 번역하는 것은 첫 설명 "캐릭터 파일"뿐이다. 확장자 목록은 필터 문법(운영체제 창이 읽는다)이라
        /// 번역표에 두지 않는다(캐릭터 앱 C4a — 옛 통째 키는 개발 파일 이름 규칙에 걸렸다).
        /// </summary>
        public static string ImportDialogFilter => Loc.T("캐릭터 파일") + FilterPatterns;

        /// <summary>필터의 번역하지 않는 부분 — 첫 설명 뒤 확장자, 그 뒤 Live2D·VRM 두 쌍(제품 이름이라 그대로).</summary>
        const string FilterPatterns = " (*.model3.json;*.vrm)|*.model3.json;*.vrm|Live2D (*.model3.json)|*.model3.json|VRM (*.vrm)|*.vrm";

        /// <summary>
        /// [삭제] 자리 버튼이 '처음 상태로 되돌리기'인가 — 지금 캐릭터가 기본 캐릭터이거나 캐릭터를 하나도 불러오지 못했을 때(부팅 알림 BootLoadFailedBody가 이 버튼을
        /// 누르라고 한다 — C4a 검토 후속: 전에는 캐릭터가 없으면 빨간 [삭제]가 보이고 눌러도 아무 일이 없어 빠져나갈 길이 없었다). 불러온 다른 캐릭터면 지우기.
        /// </summary>
        public static bool IsRestoreCase(bool hasCurrent, bool currentIsDefault) => !hasCurrent || currentIsDefault;

        /// <summary>[삭제] 자리 버튼 글 — 되돌리기 경우(IsRestoreCase)면 지우지 않고 처음 받은 상태로 되돌린다.</summary>
        public static string DeleteButtonLabel(bool isDefault) => isDefault ? Loc.T("처음 상태로 되돌리기") : Loc.T("삭제");

        /// <summary>
        /// [삭제]·[처음 상태로 되돌리기]를 누르면 카드 안에 펼쳐지는 확인 줄의 글 — 무엇이 사라지는지 + 되돌릴 수 있는지(공통 §5-4). 되돌리기는 기본 캐릭터 폴더를 통째로
        /// 다시 만들어(CharacterLibrary.RestoreDefault) 감정 이미지까지 사라진다(C4a 검토 후속 — 스펙 §5-2의 "바꾼 표정·모션 설정이 사라져요."에 감정 이미지를 더했다).
        /// </summary>
        public static string ConfirmText(bool isDefault, string displayName)
            => isDefault
                ? Loc.T("기본 캐릭터를 처음 받은 상태로 되돌릴까요? 바꾼 표정·모션 설정과 감정 이미지가 사라져요.")
                : Loc.F("'{0}' 캐릭터를 지울까요? 캐릭터 폴더가 통째로 지워지고 되돌릴 수 없어요.", displayName ?? "");

        /// <summary>
        /// 불러오지 못한 캐릭터를 지울지 묻는 확인 줄의 글(점검 2026-11-17 K-4) — 가져온 뒤(또는 목록에서 골랐을 때) 불러오기에 실패한 캐릭터는 지금 캐릭터가 되지 못해
        /// [삭제]로 지울 길이 없었다. 불러오기 실패 알림 뒤 같은 확인 줄로 묻는다. 무엇이 사라지는지 + 되돌릴 수 있는지는 ConfirmText와 같은 말.
        /// </summary>
        public static string LoadFailedDeleteConfirmText(string displayName)
            => Loc.F("'{0}' 캐릭터를 불러오지 못했어요. 이 캐릭터를 지울까요? 캐릭터 폴더가 통째로 지워지고 되돌릴 수 없어요.", displayName ?? "");

        /// <summary>
        /// 불러오지 못한 캐릭터(failedId)를 지울지 물어도 되는가(K-4, 순수) — 기본 캐릭터가 아니고(지울 수 없다 — 되돌리기는 [처음 상태로 되돌리기]),
        /// 지금 화면에 떠 있는 캐릭터도 아닐 때만(그 캐릭터는 [삭제]가 맡는다). id는 폴더 이름이라 대소문자를 무시하고 견준다.
        /// </summary>
        public static bool CanOfferDeleteAfterLoadFailure(string failedId, string currentId)
        {
            if (string.IsNullOrEmpty(failedId)) return false;
            if (string.Equals(failedId, CharacterPaths.DefaultId, StringComparison.OrdinalIgnoreCase)) return false;
            return !string.Equals(failedId, currentId ?? "", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>확인 줄의 실행 버튼 글 — 동사, 짧게(확인 줄 버튼은 베이크 때 정한 좁은 폭이다).</summary>
        public static string ConfirmOkLabel(bool isDefault) => isDefault ? Loc.T("되돌리기") : Loc.T("삭제");

        /// <summary>
        /// 부팅 때 캐릭터를 하나도 불러오지 못했을 때의 알림 본문(GUI/Bootstrap — 제목 "캐릭터") — 고치는 버튼 이름을 화면 그대로 쓴다. 캐릭터가 없으면 카드의 [삭제] 자리가
        /// 바로 그 버튼이고 누르면 기본 캐릭터를 되돌린 뒤 불러온다(IsRestoreCase — C4a 검토 후속).
        /// </summary>
        public static string BootLoadFailedBody => Loc.T("캐릭터를 불러오지 못했어요. 설정 창 '캐릭터' 탭에서 [처음 상태로 되돌리기]를 눌러 주세요.");

        /// <summary>캐릭터 카드가 실패를 알리는 곳(GUI/CharacterUi/CharacterAlert — 제목 = 하려던 일, 본문 = 무슨 일인지 + 할 일, 이유 원문 = '▸ 자세히').</summary>
        public enum CardFailure
        {
            /// <summary>[캐릭터 가져오기].</summary>
            Import,
            /// <summary>캐릭터 고르기(바꾸기).</summary>
            Switch,
            /// <summary>그림 품질을 바꾼 뒤 다시 불러오기.</summary>
            Reload,
            /// <summary>[처음 상태로 되돌리기](기본 캐릭터).</summary>
            Restore,
            /// <summary>[삭제] 전에 기본 캐릭터로 바꾸기.</summary>
            DeleteSwitch,
            /// <summary>[삭제] — 캐릭터 폴더 지우기.</summary>
            Delete,
        }

        /// <summary>실패 알림 제목 — 하려던 일(버튼·칸 이름과 같은 말).</summary>
        public static string FailureTitle(CardFailure f)
        {
            switch (f)
            {
                case CardFailure.Import: return Loc.T("캐릭터 가져오기");
                case CardFailure.Switch: return Loc.T("캐릭터 바꾸기");
                case CardFailure.Reload: return Loc.T("캐릭터 그림 품질");
                case CardFailure.Restore: return Loc.T("처음 상태로 되돌리기");
                default: return Loc.T("캐릭터 지우기");
            }
        }

        /// <summary>
        /// 실패 알림 본문 — 무슨 일인지 + 할 일(한두 문장). 가져오기는 이유에 따라 고른다(ImportBody — C4a 검토 후속: 전에는 파일을 읽고 나서 거절한 경우에도
        /// "캐릭터 파일을 읽지 못했어요."였다). 그림 품질·되돌리기·지우기 전 바꾸기 실패에도 할 일을 붙였다.
        /// </summary>
        public static string FailureBody(CardFailure f, string reason)
        {
            switch (f)
            {
                case CardFailure.Import: return ImportBody(reason);
                case CardFailure.Switch: return Loc.T("그 캐릭터를 불러오지 못했어요. 다른 캐릭터를 골라 보세요.");
                case CardFailure.Reload: return Loc.T("바꾼 그림 품질로 다시 불러오지 못했어요. 그림 품질을 '원본'으로 되돌려 보세요.");
                case CardFailure.Restore: return Loc.T("기본 캐릭터를 처음 상태로 되돌리지 못했어요. 캐릭터 폴더를 쓰는 프로그램을 닫고 다시 해 주세요.");
                case CardFailure.DeleteSwitch: return Loc.T("기본 캐릭터로 바꾸지 못해 캐릭터를 지우지 않았어요. 앱을 다시 시작한 뒤 다시 해 주세요.");
                default: return Loc.T("캐릭터 폴더를 지우지 못했어요. 다른 프로그램이 그 폴더를 쓰고 있지 않은지 확인해 주세요.");
            }
        }

        /// <summary>
        /// 가져오기 실패 본문 — 이유가 곧 할 일인 넷(파일 종류 — 그 이유 그대로, 이미 가져온 캐릭터, 캐릭터 폴더를 품은 폴더, 다른 캐릭터를 불러오는 중)은 그에 맞는 말로,
        /// 캐릭터 폴더로 옮기지 못했으면 디스크 공간·쓰기 권한을, 나머지(파일 내용 — moc3·그림 파일·VRM이 없거나 읽지 못함)는 "캐릭터 파일을 읽지 못했어요."(C4a 검토 후속).
        /// </summary>
        static string ImportBody(string reason)
        {
            if (reason == CharacterLibrary.WrongFileTypeMessage) return reason;
            // 폴더를 통째로 복사하면 안 되는 자리(바탕 화면·다운로드 등)·지나치게 큰 폴더 — 이유가 곧 할 일이다(점검 2026-11-17 K-5)
            if (reason == CharacterLibrary.BroadFolderMessage || reason == CharacterLibrary.FolderTooLargeMessage) return reason;
            if (reason == CharacterLibrary.AlreadyInLibraryMessage) return Loc.T("이미 가져온 캐릭터예요. 캐릭터 고르기 목록에서 골라 주세요.");
            if (reason == CharacterLibrary.LibraryParentMessage)
                return Loc.T("캐릭터 폴더를 품은 폴더에서는 가져올 수 없어요. 캐릭터 파일이 든 폴더를 다른 곳에 두고 다시 가져와 주세요.");
            if (reason == CharacterHost.BusyMessage) return Loc.T("다른 캐릭터를 불러오는 중이에요. 끝난 뒤 다시 해 주세요.");
            if (CharacterLibrary.IsCopyFailedMessage(reason))
                return Loc.T("캐릭터 파일을 캐릭터 폴더로 옮기지 못했어요. 디스크 공간과 폴더 쓰기 권한을 확인해 주세요.");
            return Loc.T("캐릭터 파일을 읽지 못했어요.");
        }

        /// <summary>가져오기 이유를 본문이 그대로·바꿔 말했는가(ImportBody의 앞 넷) — 그때는 '▸ 자세히'에 다시 쓰지 않는다.</summary>
        static bool ImportReasonIsTheBody(string reason)
            => reason == CharacterLibrary.WrongFileTypeMessage || reason == CharacterLibrary.AlreadyInLibraryMessage
               || reason == CharacterLibrary.LibraryParentMessage || reason == CharacterHost.BusyMessage
               || reason == CharacterLibrary.BroadFolderMessage || reason == CharacterLibrary.FolderTooLargeMessage;

        /// <summary>실패 알림의 '▸ 자세히' 글 — 이유 원문(파일·경로 포함). 본문이 말한 가져오기 이유(ImportReasonIsTheBody)와 이유가 없으면 "".</summary>
        public static string FailureDetail(CardFailure f, string reason)
        {
            if (string.IsNullOrEmpty(reason)) return "";
            return f == CardFailure.Import && ImportReasonIsTheBody(reason) ? "" : reason;
        }

        /// <summary>진단 텍스트(재빌드 구획 없는 판): 경고 → 로드 진단. 비면 "(진단 없음)".</summary>
        public static string BuildDiagnosticsText(CharacterEntry entry, IEnumerable<string> diagnostics)
        {
            var sb = new StringBuilder();
            AppendWarningsAndLoad(sb, entry, diagnostics);
            var s = sb.ToString().TrimEnd('\n');
            return s.Length == 0 ? NoDiagnosticsLabel : s;
        }

        /// <summary>
        /// 경고 → 로드 진단 → (있으면) 재빌드 구획 → 안내 푸터. 재빌드 진단이 비면 머리말도 나오지 않는다.
        /// 로드 진단은 재빌드로 바뀌지 않으므로(모델 재로드에서만 갱신) 푸터로 그 사실을 알린다.
        /// </summary>
        public static string BuildDiagnosticsText(CharacterEntry entry, IEnumerable<string> loadDiags, IEnumerable<string> rebuildDiags)
        {
            var sb = new StringBuilder();
            AppendWarningsAndLoad(sb, entry, loadDiags);
            bool header = false;
            if (rebuildDiags != null)
                foreach (var d in rebuildDiags)
                {
                    if (!header) { sb.Append(RebuildHeader).Append('\n'); header = true; }
                    sb.Append(d).Append('\n');
                }
            var body = sb.ToString().TrimEnd('\n');
            if (body.Length == 0) body = NoDiagnosticsLabel;
            return body + "\n" + DiagnosticsFooter;
        }

        /// <summary>항목 경고("⚠ " 접두)와 로드 진단을 한 줄씩 덧붙인다 — 두 BuildDiagnosticsText의 공통 앞부분.</summary>
        static void AppendWarningsAndLoad(StringBuilder sb, CharacterEntry entry, IEnumerable<string> diagnostics)
        {
            if (entry != null) foreach (var w in entry.Warnings) sb.Append("⚠ ").Append(w).Append('\n');
            if (diagnostics != null) foreach (var d in diagnostics) sb.Append(d).Append('\n');
        }

        /// <summary>
        /// 캐릭터 설정 파일 저장 실패 알림 본문(스펙 2026-10-16 character-app-ui §7 — 캐릭터 앱 C8): 무슨 일인지·그 결과·할 일. 파일 이름·경로·캐릭터 이름은 '▸ 자세히'
        /// (ManifestSaveFailedDetail). 바꾼 것을 메모리에 둔 채 저장만 못 한 경우 — 다음에 저장이 되면 함께 적힌다(표정·모션 창·캐릭터 카드 텍스처 품질).
        /// 되돌린 경우는 ManifestSaveRevertedBody, 감정 이미지를 바꾼 경우는 ManifestSaveImageBody(캐릭터 앱 C9 — C7·C8 검토 후속 M-6: 전에는 한 문장이 세 경우를 다 덮어
        /// 되돌린 [기본으로]에도 "사라져요"라 했고 할 일이 없었다). 부르는 곳: CharacterAlert.Show(제목, 본문, 자세히).
        /// </summary>
        public static string ManifestSaveFailedBody => Loc.T("캐릭터 설정 파일을 저장하지 못했어요. 지금 바꾼 것은 앱을 다시 켜면 사라져요 — 잠시 뒤 다시 바꾸면 그때 함께 저장돼요.");

        /// <summary>저장에 실패해 바꾼 것을 되돌린 경우의 본문(감정 이미지 [기본으로]) — 사라질 변경이 없다.</summary>
        public static string ManifestSaveRevertedBody => Loc.T("캐릭터 설정 파일을 저장하지 못해 바꾸지 않았어요. 잠시 뒤 다시 해 주세요.");

        /// <summary>감정 이미지를 바꿨지만(이미지 파일은 이미 캐릭터 폴더에) 설정 파일에 적지 못한 경우의 본문 — 다음 저장 때 함께 적힌다.</summary>
        public static string ManifestSaveImageBody => Loc.T("이미지는 바꿨지만 캐릭터 설정 파일에 적지 못했어요. 다음에 설정이 저장될 때 함께 적혀요 — 그 전에 앱을 다시 켜면 전 이미지로 돌아가요.");

        /// <summary>
        /// 저장 실패 알림의 '▸ 자세히' — 캐릭터 이름(비면 뺀다)과 파일 경로(dir가 비면 파일 이름만), 그리고 잠금 힌트. 파일 이름이 모든 캐릭터에 같아(lucia.character.json —
        /// 옛 이름) 이름만 보이면 "루시아 오류"로 오인한다(2026-08-29 제보) — 캐릭터 이름을 함께 둔다.
        /// </summary>
        public static string ManifestSaveFailedDetail(string displayName, string dir)
        {
            var path = string.IsNullOrEmpty(dir) ? CharacterManifest.FileName : System.IO.Path.Combine(dir, CharacterManifest.FileName);
            var who = string.IsNullOrEmpty(displayName) ? path : displayName + " — " + path;
            return who + "\n" + Loc.T("다른 프로그램(백신·압축 프로그램 등)이 파일을 잠갔을 수 있어요.");
        }

        // ── 모션 체크리스트(스펙 2026-09-09) ──
        /// <summary>체크리스트 행의 출처 — 캐릭터 폴더 원작자 파일 / 자동 생성물(oma_*) / 앱 내장(3D 기본 VRMA).</summary>
        public enum MotionSource { Author, Program, Builtin }
        /// <summary>일괄 선택 버튼 3종 — 원작자 우선(있으면 원작자만) / 프로그램(생성물·내장만) / 전부.</summary>
        public enum Preset { AuthorFirst, Program, All }

        /// <summary>파일(또는 내장 키)의 출처 판정 — 내장 플래그가 먼저, 다음은 oma_ 접두사.</summary>
        public static MotionSource SourceOf(string file, bool isBuiltin)
            => isBuiltin ? MotionSource.Builtin : AutoGen.Live2DAutoSet.IsOwnFile(file) ? MotionSource.Program : MotionSource.Author;

        // (옛 출처 배지 SourceBadge — 줄 앞의 대괄호 글 — 는 캐릭터 앱 C8에서 줄 끝의 흐린 출처 표시 MappingNames.SourceWord로 바뀌었다)

        /// <summary>목록 종류별 폴더 후보(스펙 §5-2·자동 파츠 그룹 §5-5): 2D는 .motion3.json 중 단계 토큰 파일을 대기/터치/반응에서 빼고(민감 그룹 행에만),
        /// 반응은 이름에 "react"가 든 파일만, 전신 터치는 머리 전용(oma_touch_head_*)을 뺀다.
        /// 3D는 .vrma 전부(반응도 전부 — 원작자가 고른다). 정렬은 Filter()의 Ordinal.</summary>
        public static List<string> ListCandidates(MotionListKind kind, IEnumerable<string> folderFiles, bool isVrm, string groupName)
        {
            var all = isVrm ? VrmaFiles(folderFiles) : MotionFiles(folderFiles);
            if (isVrm) return all;
            bool Staged(string f) => Vrm.Motion.DefaultVrmaScan.StageOfName(f) >= 0;
            switch (kind)
            {
                case MotionListKind.React: return all.Where(f => !Staged(f) && f.IndexOf("react", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                // 전신 터치 목록에는 머리 전용 클립을 올리지 않는다(스펙 §2 결정 — 영역 밖 클릭에 쓰다듬이 나오면 어색).
                case MotionListKind.Touch: return all.Where(f => !Staged(f) && !AutoGen.Live2DAutoSet.IsHeadOnly(f)).ToList();
                case MotionListKind.Group:
                    // 그룹 행 후보 = 비단계 파일 전체(원작자 포함) + 그 그룹 몫인 단계 파일(민감 그룹의 oma_..._chest_/_lower_).
                    // 원작자 단계 파일(pose_s1_x)은 BelongsTo가 false라 어느 그룹에도 자동으로 끼지 않는다.
                    return all.Where(f => !Staged(f) || AutoGen.Live2DAutoSet.BelongsTo(f, MotionListKind.Group, groupName)).ToList();
                default: return all.Where(f => !Staged(f)).ToList();
            }
        }

        /// <summary>목록 종류별 3D 내장 키(스펙 §5-2): 대기 idle/*, 터치 touch/* 중 chest·lower 제외, 반응 react/*, 민감 그룹은 자기 부위만.</summary>
        public static List<string> BuiltinKeysFor(MotionListKind kind, IEnumerable<string> builtinKeys, string groupName)
        {
            var keys = (builtinKeys ?? Array.Empty<string>()).Where(k => !string.IsNullOrEmpty(k)).OrderBy(k => k, StringComparer.Ordinal);
            switch (kind)
            {
                case MotionListKind.Idle: return keys.Where(k => k.StartsWith("idle/", StringComparison.Ordinal)).ToList();
                case MotionListKind.React: return keys.Where(k => k.StartsWith("react/", StringComparison.Ordinal)).ToList();
                case MotionListKind.Touch:
                    return keys.Where(k => k.StartsWith("touch/", StringComparison.Ordinal) && !Vrm.VrmBoneGroups.IsSensitiveFolder(MotionChecklistMigration.TouchPartOfKey(k))).ToList();
                default:
                    var folder = Vrm.VrmBoneGroups.TouchFolderOf(groupName);
                    if (!Vrm.VrmBoneGroups.IsSensitiveFolder(folder)) return new List<string>();
                    return keys.Where(k => k.StartsWith("touch/" + folder + "/", StringComparison.Ordinal)).ToList();
            }
        }

        /// <summary>일괄 선택(스펙 §5-3·자동 파츠 그룹 §5-5). 원작자 파일 연결은 AuthorFirst/All에서 건드리지 않는다(자동 배정이 정한 것). Program은 원작자를 뺀다.
        /// 2D 프로그램 후보는 배정표(<see cref="AutoGen.Live2DAutoSet.BelongsTo"/>)로 고른다 — Apply(만들기)·보충과 같은 단일 출처.</summary>
        public static void ApplyPreset(CharacterManifest m, IEnumerable<string> folderFiles, IReadOnlyCollection<string> builtinKeys, Preset preset)
        {
            if (m == null) return;
            bool vrm = m.Kind == CharacterKind.Vrm;
            var files = folderFiles?.ToList() ?? new List<string>();
            var ownFiles = vrm ? new List<string>() : MotionFiles(files).Where(AutoGen.Live2DAutoSet.IsOwnFile).ToList();
            string[] Own(MotionListKind kind, string groupName)
                => vrm ? Array.Empty<string>() : ownFiles.Where(f => AutoGen.Live2DAutoSet.BelongsTo(f, kind, groupName)).ToArray();
            string[] Merge(string[] list, MotionListKind kind, string groupName)
            {
                // 프로그램 대안(생성물·내장)이 없는 그룹은 프리셋이 건드리지 않는다(스펙 §5-3) — 건드리면
                // [기본 모션만]이 그대로 목록을 비워 그 그룹이 아무것도 재생하지 못한다. 원작자 클립이 그 그룹의 존재 이유다.
                // 대상은 종류마다 다르다: 2D는 자동 파츠 그룹 4개(머리·몸·가슴·아래, 자동 파츠 그룹 스펙 §5-5 — 2D 전용),
                // 3D는 민감 2개(가슴·아래)뿐 — 3D 머리·몸·팔·다리는 예나 지금이나 원작자 목록 그대로 둔다.
                if (kind == MotionListKind.Group)
                {
                    bool presetApplies = vrm
                        ? Vrm.VrmBoneGroups.IsSensitiveFolder(Vrm.VrmBoneGroups.TouchFolderOf(groupName))
                        : Array.IndexOf(AutoGen.Live2DAutoSet.AutoGroupTokens, groupName) >= 0;
                    if (!presetApplies) return list;
                }
                // 3D 매니페스트 파일은 전부 원작자다(oma_ 이름을 써도 생성기가 만든 게 아니다) — 이름으로 빼면 3D All/AuthorFirst가 목록을 지운다.
                var author = (list ?? Array.Empty<string>()).Where(f => !string.IsNullOrEmpty(f) && (vrm || !AutoGen.Live2DAutoSet.IsOwnFile(f))).ToArray();
                var own = Own(kind, groupName);
                switch (preset)
                {
                    case Preset.AuthorFirst: return author.Length > 0 ? author : (list ?? Array.Empty<string>());
                    case Preset.Program: return own;
                    default: return author.Concat(own.Where(o => !Contains(author, o))).ToArray();
                }
            }
            m.idleMotions = Merge(m.idleMotions, MotionListKind.Idle, null);
            m.touchMotions = Merge(m.touchMotions, MotionListKind.Touch, null);
            m.reactMotions = Merge(m.reactMotions, MotionListKind.React, null);
            foreach (var g in m.partGroups ?? Array.Empty<PartGroup>()) if (g != null) g.motions = Merge(g.motions, MotionListKind.Group, g.name);
            if (!vrm) { m.builtinDisabled = Array.Empty<string>(); return; }
            if (preset == Preset.AuthorFirst)
            {
                // §3-2의 3D author 규칙을 처음부터 다시 계산 — 변환기와 같은 코드를 쓴다
                // 프로브는 읽기 전용 입력이어야 한다 — Apply는 목록과 g.motions를 그 자리에서 갈아 끼우므로 그룹까지 깊은 복사한다
                // (얕게 넘기면 프리셋이 실 매니페스트의 목록을 조용히 바꾼다 = §5-3 "3D는 목록 그대로" 위반).
                var probe = new CharacterManifest
                {
                    type = "Vrm", motionSource = "author", schemaVersion = 2,
                    idleMotions = m.idleMotions?.ToArray(), touchMotions = m.touchMotions?.ToArray(), reactMotions = m.reactMotions?.ToArray(),
                    partGroups = m.partGroups?.Select(g => g == null ? null : new PartGroup
                    {
                        name = g.name, bones = g.bones, drawableIdPrefixes = g.drawableIdPrefixes, motions = (string[])g.motions?.Clone(),
                    }).ToArray(),
                };
                MotionChecklistMigration.Apply(probe, builtinKeys);
                m.builtinDisabled = probe.builtinDisabled;
            }
            else m.builtinDisabled = Array.Empty<string>();
        }
    }
}

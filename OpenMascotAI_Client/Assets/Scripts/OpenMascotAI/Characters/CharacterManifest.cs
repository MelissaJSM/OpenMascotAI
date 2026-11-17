// ──────────────────────────────────────────────────────────────────────────────
// Characters/CharacterManifest.cs
// 캐릭터 폴더의 매핑 원본 lucia.character.json 스키마(JsonUtility 직렬화)와 그 로드·검증·정규화·원자적 저장.
// 표정/감정 이미지 슬롯·모션 목록·파츠 그룹·시선/입/호흡 파라미터 지정을 담고, 자동 그룹 보장(EnsureAutoGroups)과 스키마 버전 판정도 여기.
// CharacterLibrary.Load가 TryLoad→Validate로 읽고, 로더·매핑 창·자동 매퍼가 필드를 읽고 Save로 쓴다. 보조 enum/값 타입(EmotionSlots·PartGroup 등)도 이 파일.
// EN: Schema of lucia.character.json (the per-character mapping file, JsonUtility-serialized) plus load with
//     retry/status, validation (drops missing references), normalization, auto-group guarantee and atomic save.
//     Read by CharacterLibrary.Load and consumed/written by the loader, mapping window and auto-mapper.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace OpenMascotAI.Characters
{
    /// <summary>앱 감정 슬롯 — EmotialController.EmotionMap의 값 집합과 1:1.</summary>
    public static class EmotionSlots
    {
        /// <summary>기쁨 표정 슬롯.</summary>
        public const string Happy = "Happy";
        /// <summary>슬픔 표정 슬롯.</summary>
        public const string Sad = "Sad";
        /// <summary>화남 표정 슬롯.</summary>
        public const string Angry = "Angry";
        /// <summary>생각 중(LLM 응답 대기) 표정 슬롯.</summary>
        public const string Loading = "Loading";
        /// <summary>정규 4슬롯 — 매니페스트 expressions 기본 순서이자 자동 매핑의 선점 순서.</summary>
        public static readonly string[] All = { Happy, Sad, Angry, Loading };
    }

    /// <summary>모델 텍스처 품질 정책(설정 텍스처 옵션) — 원본 / BC3(DXT5) 압축 / 최대 4096·2048 축소. CharacterTextureLoader가 적용.</summary>
    public enum TextureQuality { Original, CompressedBC3, Down4096, Down2048 }

    /// <summary>캐릭터 종류(스펙 2026-08-17 §3.2). 매니페스트 `type` 문자열 ↔ enum.</summary>
    public enum CharacterKind { Live2D, Vrm }

    /// <summary>캐릭터별 모션 출처 정책(스펙 2026-08-28 모션 출처 §1). 매니페스트 motionSource로 직렬화.
    /// Author = 원작자 우선(현행: 원작자 목록 있으면 그것, 없으면 내장 폴백), Builtin = 내장만, Mixed = 합산.</summary>
    public enum MotionSourcePolicy { Author, Builtin, Mixed }

    /// <summary>표정 슬롯 1항목 — slot(EmotionSlots 이름) → file(캐릭터 폴더 기준 .exp3.json 경로; VRM은 표정 키). 빈 file = 표정 없음.</summary>
    [Serializable] public class ExpressionSlot { public string slot = ""; public string file = ""; }

    /// <summary>감정 이미지 슬롯(스펙 2026-08-16 §3.2) — ExpressionSlot과 같은 꼴, 혼용 방지를 위해 별도 타입.</summary>
    [Serializable] public class EmotionImageSlot { public string slot = ""; public string file = ""; }

    /// <summary>터치 파츠 그룹 — 어느 드로어블/본을 만지면 어떤 모션을 재생할지. 2D는 드로어블 id 접두사, 3D는 본 그룹 토큰으로 영역을 정한다.</summary>
    [Serializable]
    public class PartGroup
    {
        /// <summary>그룹 이름 — HitArea 이름 또는 자동 그룹 토큰(Head/Body/Chest/LowerBody). 토큰 매칭에 쓰이므로 대소문자 그대로 비교.</summary>
        public string name = "";
        /// <summary>2D 영역 지정 — 이 접두사(Ordinal StartsWith)로 시작하는 드로어블이 그룹에 속한다. 비어 있으면 자동 영역(2D 자동 그룹) 또는 판정 없음.</summary>
        public string[] drawableIdPrefixes = new string[0];
        /// <summary>터치 그룹 토큰(VrmBoneGroups). 3D = 본 그룹, 2D = 자동 영역 토큰(Head/Body/Chest/LowerBody, EnsureAutoGroups가 채움). 매핑 UI는 3D에서만 편집.</summary>
        public string[] bones = new string[0];
        /// <summary>이 그룹을 만졌을 때 재생할 모션 파일(캐릭터 폴더 기준 상대 경로). 비어 있으면 전신 터치 목록/절차 반응 폴백.</summary>
        public string[] motions = new string[0];
    }

    /// <summary>시선 파라미터 지정 1건 — id(모델 파라미터)·axis("X"/"Y"/"Z", 그 외는 X)·factor(시선 오프셋 배율). hasLookParameters=true일 때만 쓴다.</summary>
    [Serializable]
    public class LookParameterSpec { public string id = ""; public string axis = "X"; public float factor = 1f; }

    /// <summary>Validate 결과 — Fatal(주 파일 부재 → 캐릭터로 못 씀)과 사용자에게 보일 경고 목록.</summary>
    public sealed class ManifestValidation
    {
        /// <summary>model3/vrm 주 파일이 없어 로드 불가. CharacterLibrary.Load가 재매핑을 시도한다.</summary>
        public bool Fatal;
        /// <summary>제거된 누락 참조 등 경고(CharacterEntry.Warnings로 전달).</summary>
        public readonly List<string> Warnings = new List<string>();
    }

    /// <summary>TryLoad 결과 분류 — 호출부가 재생성/보류/무시를 가른다(SettingsStore.LoadStatus와 동일 취지).</summary>
    public enum ManifestLoadStatus
    {
        Loaded,      // 정상 로드
        Missing,     // 파일 없음
        Corrupt,     // 파싱 실패(손상)
        Unreadable,  // 일시적 IO 실패(공유 위반 등) — 재시도 후에도 실패
    }

    /// <summary>
    /// lucia.character.json — 캐릭터 폴더의 매핑 원본(스펙 §3.1). 경로는 캐릭터 폴더 기준 상대·'/' 구분자.
    /// JsonUtility 제약: public 필드·배열만, "필드 없음"은 has* 플래그로 표현.
    /// schema 2: type/vrm/bones(2026-08-17) — type 비어 있으면 Live2D(schema 1 파일 그대로 호환).
    /// schema 3: builtinDisabled + 모션 체크리스트(2026-09-09) — motionSource는 변환 입력으로만 읽는다.
    /// </summary>
    [Serializable]
    public class CharacterManifest
    {
        /// <summary>캐릭터 폴더 안 매니페스트 파일명(역사적 이름 유지 — 바꾸면 기존 캐릭터가 전부 재생성된다).</summary>
        public const string FileName = "lucia.character.json";
        /// <summary>현재 스키마 버전. 파일의 schemaVersion이 이보다 낮으면 로더가 변환(NeedsChecklistMigration)한다.</summary>
        public const int CurrentSchemaVersion = 3;

        // 일시적 IO 실패(백신·인덱서·탐색기류의 순간 잠금) 재시도 정책 — 읽기·쓰기 공통(2026-08-29 쓰기도 합류).
        const int IoRetries = 3;
        const int IoRetryDelayMs = 20;

        /// <summary>파일의 스키마 버전. JSON에 키가 없으면(손으로 쓴 파일) FromJson이 1로 본다.</summary>
        public int schemaVersion = CurrentSchemaVersion;
        /// <summary>UI에 보이는 이름. 비어 있으면 폴더 id(CharacterEntry.DisplayName).</summary>
        public string displayName = "";
        /// <summary>Live2D 주 파일 — 캐릭터 폴더 기준 .model3.json 상대 경로. VRM은 비움.</summary>
        public string model3 = "";
        /// <summary>"Live2D" | "Vrm". 비어 있으면 Live2D(schema 1 파일 호환). 코드는 Kind로 읽는다.</summary>
        public string type = "";
        /// <summary>모션 출처 정책: "author"(기본)/"builtin"/"mixed". 비어 있거나 알 수 없으면 Author — 코드는 MotionSource로 읽는다.
        /// schema 3부터 재생에 쓰지 않는다 — MotionChecklistMigration의 입력(옛 정책 → 체크 상태 변환).</summary>
        public string motionSource = "";
        /// <summary>VRM 전용 — 캐릭터 폴더 기준 .vrm 파일명. Live2D는 비움. VRM에서는 expressions[].file이 파일이 아니라 VRM 표정 키(happy/sad/…/커스텀 이름)다.</summary>
        public string vrm = "";
        /// <summary>텍스처 품질 정책 문자열(TextureQuality enum 이름, 대소문자 무관). 코드는 TextureQuality 프로퍼티로 읽는다.
        /// 필드가 없는 매니페스트는 Original로 읽힌다(기존 캐릭터·동봉 팩 해석 유지) — 새로 가져오는 캐릭터만 ApplyImportDefaults가 Down4096을 명시한다(결정 G3).</summary>
        public string textureQuality = "Original";
        /// <summary>새로 가져오는 Live2D 캐릭터의 텍스처 품질(결정 G3, P23) — 8192² 원본은 VRAM·메모리가 각 256MB 더 들고,
        /// 4K 기본 배율 표시 높이(약 1,323px)에서는 원본 최상위 해상도가 거의 쓰이지 않는다. 원본은 캐릭터 탭에서 고를 수 있다.</summary>
        public const TextureQuality ImportTextureQuality = TextureQuality.Down4096;
        /// <summary>표정 슬롯 4개(EmotionSlots.All 순서). Normalize가 비어 있으면 기본 4슬롯으로 채운다.</summary>
        public ExpressionSlot[] expressions = DefaultSlots();
        /// <summary>대기(유휴) 모션 — 캐릭터 폴더 기준 상대 경로. 체크된 것만 담긴다(모션 체크리스트).</summary>
        public string[] idleMotions = new string[0];
        /// <summary>전신 터치 모션 — 파츠 그룹에 안 걸린 터치의 폴백 목록.</summary>
        public string[] touchMotions = new string[0];
        /// <summary>감정 전환 반응 모션(2026-08-29 추가) — 캐릭터 폴더 기준 상대 경로. 파일명에 "react_"+mood가 들어간
        /// 항목을 EmotialController가 감정 전환 순간 골라 재생한다(Live2DAutoSet.PickReactFile).</summary>
        public string[] reactMotions = new string[0];
        /// <summary>3D 내장 세트(CharacterPacks/DefaultVrma) 중 <b>끈</b> 클립의 키(폴더 기준 상대 경로, '/' 구분) — 스펙 2026-09-09 모션 체크리스트 §3.
        /// 비어 있으면 전부 켜짐. 새 내장 클립은 자동으로 켜진다. 2D는 항상 빈 배열.</summary>
        public string[] builtinDisabled = new string[0];
        /// <summary>터치 파츠 그룹 — 자동 그룹(2D 4개 / 3D 민감 2개)은 EnsureAutoGroups가 항상 보장한다.</summary>
        public PartGroup[] partGroups = new PartGroup[0];
        /// <summary>감정 이미지(말풍선·채팅 프로필) 5슬롯 — 캐릭터 폴더 기준 상대 경로, 빈 값 = 내장 폴백.</summary>
        public EmotionImageSlot[] emotionImages = DefaultEmotionImageSlots();

        // 선택 필드(존재하면 — 빈 배열 포함 — 자동 배선을 대체, 스펙 §3.1/§4.3)
        /// <summary>true면 lookParameters가 시선 배선을 통째로 대체한다(빈 배열 = 시선 없음). false면 Live2DOwnedParameters.AutoLook 기본.</summary>
        public bool hasLookParameters;
        /// <summary>시선 파라미터 지정 목록(hasLookParameters=true일 때만 유효).</summary>
        public LookParameterSpec[] lookParameters = new LookParameterSpec[0];
        /// <summary>true면 mouthParameters가 립싱크 파라미터를 대체한다. false면 model3 LipSync 그룹 → ParamMouthOpenY.</summary>
        public bool hasMouthParameters;
        /// <summary>립싱크 파라미터 id 목록(hasMouthParameters=true일 때만 유효).</summary>
        public string[] mouthParameters = new string[0];
        /// <summary>true면 harmonicParameters가 호흡 파라미터를 대체한다. false면 ParamBreath.</summary>
        public bool hasHarmonicParameters;
        /// <summary>호흡(하모닉 모션) 파라미터 id 목록(hasHarmonicParameters=true일 때만 유효).</summary>
        public string[] harmonicParameters = new string[0];

        /// <summary>표정 슬롯 기본값 — EmotionSlots.All 순서로 빈 file 4개.</summary>
        public static ExpressionSlot[] DefaultSlots()
        {
            var arr = new ExpressionSlot[EmotionSlots.All.Length];
            for (int i = 0; i < arr.Length; i++) arr[i] = new ExpressionSlot { slot = EmotionSlots.All[i], file = "" };
            return arr;
        }

        /// <summary>감정 이미지 슬롯 기본값 — EmotionImageSlots.All 순서로 빈 file 5개(정규 순서 불변식의 출처).</summary>
        public static EmotionImageSlot[] DefaultEmotionImageSlots()
        {
            var arr = new EmotionImageSlot[EmotionImageSlots.All.Length];
            for (int i = 0; i < arr.Length; i++) arr[i] = new EmotionImageSlot { slot = EmotionImageSlots.All[i], file = "" };
            return arr;
        }

        /// <summary>textureQuality 문자열의 enum 뷰 — 알 수 없는 값은 Original. set은 enum 이름을 그대로 쓴다.</summary>
        public TextureQuality TextureQuality
        {
            get => Enum.TryParse(textureQuality, true, out TextureQuality q) && Enum.IsDefined(typeof(TextureQuality), q)
                ? q : TextureQuality.Original;
            set => textureQuality = value.ToString();
        }

        /// <summary>
        /// 새로 가져오는 캐릭터의 기본값을 명시해 둔다(CharacterLibrary.FinishImport 전용) — Live2D는 텍스처 품질 ImportTextureQuality(Down4096).
        /// 필드 기본값을 바꾸지 않고 저장 파일에 적는 이유: 필드가 없는 기존 매니페스트(기존 캐릭터·동봉 루시아 사본)의 해석은 Original 그대로여야 한다.
        /// VRM은 텍스처 품질 옵션 대상이 아니라(캐릭터 탭이 잠근다) Original 그대로 둔다.
        /// </summary>
        public void ApplyImportDefaults()
        {
            if (Kind == CharacterKind.Live2D) TextureQuality = ImportTextureQuality;
        }

        /// <summary>type 문자열의 enum 뷰 — "Vrm"(대소문자 무관)만 Vrm, 그 외(빈 값 포함)는 Live2D.</summary>
        public CharacterKind Kind
        {
            get => string.Equals(type, "Vrm", StringComparison.OrdinalIgnoreCase) ? CharacterKind.Vrm : CharacterKind.Live2D;
            set => type = value == CharacterKind.Vrm ? "Vrm" : "Live2D";
        }

        /// <summary>motionSource 문자열의 enum 뷰 — builtin/mixed 외에는 Author. schema 3부터는 MotionChecklistMigration의 입력으로만 읽는다.</summary>
        public MotionSourcePolicy MotionSource
        {
            get => string.Equals(motionSource, "builtin", StringComparison.OrdinalIgnoreCase) ? MotionSourcePolicy.Builtin
                 : string.Equals(motionSource, "mixed", StringComparison.OrdinalIgnoreCase) ? MotionSourcePolicy.Mixed
                 : MotionSourcePolicy.Author;
            set => motionSource = value == MotionSourcePolicy.Builtin ? "builtin" : value == MotionSourcePolicy.Mixed ? "mixed" : "author";
        }

        /// <summary>옛 모션 출처 정책을 체크 상태로 옮겨야 하는가(schema &lt; 3). 변환은 로더가 MotionChecklistMigration으로 한다.</summary>
        public bool NeedsChecklistMigration => schemaVersion < 3;

        /// <summary>슬롯의 표정 파일(VRM은 표정 키). 슬롯이 없거나 비어 있으면 "".</summary>
        public string ExpressionFor(string slot)
        {
            foreach (var e in expressions) if (e.slot == slot) return e.file ?? "";
            return "";
        }

        /// <summary>슬롯의 표정 파일을 바꾼다. 없는 슬롯이면 항목을 덧붙인다(null은 빈 값으로).</summary>
        public void SetExpression(string slot, string file)
        {
            foreach (var e in expressions) if (e.slot == slot) { e.file = file ?? ""; return; }
            var list = new List<ExpressionSlot>(expressions) { new ExpressionSlot { slot = slot, file = file ?? "" } };
            expressions = list.ToArray();
        }

        /// <summary>슬롯의 감정 이미지 상대 경로. 없거나 비어 있으면 ""(= 내장 폴백).</summary>
        public string EmotionImageFor(string slot)
        {
            if (emotionImages == null) return "";
            foreach (var e in emotionImages) if (e != null && e.slot == slot) return e.file ?? "";
            return "";
        }

        /// <summary>
        /// 경로는 '/' 구분자로 정규화해 저장(NormalizeRelative). null/빈 값 = 슬롯 비움.
        /// 정규 슬롯(EmotionImageSlots.All)만 인정, 그 외 무시 — 정규 5슬롯 불변식 보호.
        /// </summary>
        public void SetEmotionImage(string slot, string file)
        {
            if (!EmotionImageSlots.IsValid(slot)) return;
            var norm = CharacterPaths.NormalizeRelative(file);
            if (emotionImages == null) emotionImages = DefaultEmotionImageSlots();
            foreach (var e in emotionImages) if (e != null && e.slot == slot) { e.file = norm; return; }
            var list = new List<EmotionImageSlot>(emotionImages) { new EmotionImageSlot { slot = slot, file = norm } };
            emotionImages = list.ToArray();
        }

        /// <summary>파츠 그룹(이름)에 사용자가 지정한 드로어블 접두사가 하나라도 있는가 — 2D 자동 영역(머리·몸·가슴·아래)의
        /// 그룹별 활성 판정(스펙 2026-09-09 §3-3 + 자동 파츠 그룹 §4: 지정이 있으면 그 그룹의 자동 영역을 끈다). 그룹이 없으면 false.</summary>
        public bool HasDrawablePrefixes(string groupName)
        {
            if (partGroups == null || string.IsNullOrEmpty(groupName)) return false;
            foreach (var g in partGroups)
            {
                if (g == null || g.name != groupName) continue;
                if (g.drawableIdPrefixes == null) return false;
                foreach (var p in g.drawableIdPrefixes) if (!string.IsNullOrEmpty(p)) return true;
                return false;
            }
            return false;
        }

        /// <summary>드로어블 이름이 어느 파츠 그룹에든 사용자가 직접 지정한 접두사와 맞는가(=이미 임자가 있는 드로어블).
        /// 매칭 규칙은 EmotialController.FindPartGroup과 같다(StartsWith, Ordinal) — 자동 영역이 지정 드로어블을
        /// 가리지 않게 하는 판정에 쓴다(민감 터치 스펙 2026-09-09 §3-4).</summary>
        public bool IsDrawableClaimed(string drawableName)
        {
            if (partGroups == null || string.IsNullOrEmpty(drawableName)) return false;
            foreach (var g in partGroups)
            {
                if (g == null || g.drawableIdPrefixes == null) continue;
                foreach (var p in g.drawableIdPrefixes)
                    if (!string.IsNullOrEmpty(p) && drawableName.StartsWith(p, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        /// <summary>대기·터치·파츠 그룹이 참조하는 모션 파일 합집합(중복 제거, 순서 = 최초 등장).</summary>
        public List<string> AllMotionFiles()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var result = new List<string>();
            void Add(IEnumerable<string> files) { if (files == null) return; foreach (var f in files) if (!string.IsNullOrEmpty(f) && seen.Add(f)) result.Add(f); }
            Add(idleMotions); Add(touchMotions); Add(reactMotions);
            if (partGroups != null) foreach (var g in partGroups) Add(g.motions);
            return result;
        }

        /// <summary>
        /// 참조 파일 부재 → 항목 제거 + 경고(스펙 §3.2 검증). model3(Live2D)/vrm(VRM) 부재는 치명.
        /// 주의: 이 메서드는 순수 함수가 아니다 — this(expressions/idleMotions/touchMotions/partGroups[].motions)를
        /// 그 자리에서 변형(mutate)해 누락 참조를 제거한다. 호출 후 원본 배열 내용은 더 이상 유효하지 않다.
        /// </summary>
        public ManifestValidation Validate(Func<string, bool> fileExists)
        {
            var r = new ManifestValidation();
            if (Kind == CharacterKind.Vrm)
            {
                if (string.IsNullOrEmpty(vrm) || !fileExists(vrm)) { r.Fatal = true; r.Warnings.Add($"vrm 없음: '{vrm}'"); return r; }
                // 표정은 파일이 아니라 VRM 표정 키 — 존재 검사는 로드 시 드라이버가 진단으로 남긴다.
            }
            else
            {
                if (string.IsNullOrEmpty(model3) || !fileExists(model3)) { r.Fatal = true; r.Warnings.Add($"model3 없음: '{model3}'"); return r; }
                foreach (var e in expressions)
                    if (!string.IsNullOrEmpty(e.file) && !fileExists(e.file)) { r.Warnings.Add($"표정 파일 없음({e.slot}): {e.file}"); e.file = ""; }
            }
            if (emotionImages != null)
                foreach (var e in emotionImages)
                    if (e != null && !string.IsNullOrEmpty(e.file) && !fileExists(e.file)) { r.Warnings.Add($"감정 이미지 파일 없음({e.slot}): {e.file}"); e.file = ""; }
            idleMotions = Filter(idleMotions, fileExists, r, "대기 모션");
            touchMotions = Filter(touchMotions, fileExists, r, "터치 모션");
            reactMotions = Filter(reactMotions, fileExists, r, "반응 모션");
            if (partGroups != null)
                foreach (var g in partGroups) g.motions = Filter(g.motions, fileExists, r, $"파츠 '{g.name}' 모션");
            return r;
        }

        /// <summary>Validate 헬퍼 — 존재하는 파일만 남기고, 빠진 파일은 label을 붙여 경고에 적는다. null 목록은 빈 배열.</summary>
        static string[] Filter(string[] files, Func<string, bool> exists, ManifestValidation r, string label)
        {
            if (files == null) return new string[0];
            var kept = new List<string>();
            foreach (var f in files)
            {
                if (string.IsNullOrEmpty(f)) continue;
                if (exists(f)) kept.Add(f); else r.Warnings.Add($"{label} 파일 없음: {f}");
            }
            return kept.ToArray();
        }

        /// <summary>들여쓰기된 JSON 직렬화(JsonUtility) — Save가 쓴다.</summary>
        public string ToJson() => JsonUtility.ToJson(this, true);

        /// <summary>
        /// JsonUtility 파싱 + has* 플래그 보정. 손으로 쓴/서드파티 매니페스트가 hasLookParameters 없이
        /// "lookParameters": [...] 만 적어도 값이 있으면 has*를 true로 간주한다(평면 스키마라 부분 문자열 검사로 충분).
        /// </summary>
        public static CharacterManifest FromJson(string json)
        {
            var m = JsonUtility.FromJson<CharacterManifest>(json);
            if (m == null) return null;
            // 추론은 has* 키가 JSON에 아예 없을 때만(손으로 쓴 매니페스트). 자동 매핑이 저장한 파일은
            // JsonUtility가 has*=false와 빈 배열을 항상 함께 기록하므로, 배열 키만 보고 true로 뒤집으면
            // "빈 배열 = 명시적 없음"이 되어 시선/호흡이 하나도 배선되지 않는다(2026-08-16 Hiyori 실측).
            if (!HasKey(json, "hasLookParameters") && HasKey(json, "lookParameters")) m.hasLookParameters = true;
            if (!HasKey(json, "hasMouthParameters") && HasKey(json, "mouthParameters")) m.hasMouthParameters = true;
            if (!HasKey(json, "hasHarmonicParameters") && HasKey(json, "harmonicParameters")) m.hasHarmonicParameters = true;
            if (!HasKey(json, "schemaVersion")) m.schemaVersion = 1;   // 손으로 쓴 매니페스트 — 체크리스트 변환 대상(스펙 2026-09-09 §3)
            m.Normalize();
            return m;
        }

        /// <summary>JSON 본문에 "key"가 등장하는가 — 평면 스키마 전제의 부분 문자열 검사(파서 없이 has* 추론용).</summary>
        static bool HasKey(string json, string key) => json != null && json.Contains("\"" + key + "\"");

        /// <summary>표정 4슬롯·감정 이미지 5슬롯·null 배열 불변식을 한 곳에서 강제. FromJson 말미에서 호출 — TryLoad도 이를 통해 물려받는다.</summary>
        void Normalize()
        {
            if (expressions == null || expressions.Length == 0) expressions = DefaultSlots();
            if (idleMotions == null) idleMotions = new string[0];
            if (touchMotions == null) touchMotions = new string[0];
            if (reactMotions == null) reactMotions = new string[0];
            if (partGroups == null) partGroups = new PartGroup[0];
            foreach (var g in partGroups)
            {
                if (g == null) continue;
                if (g.drawableIdPrefixes == null) g.drawableIdPrefixes = new string[0];
                if (g.motions == null) g.motions = new string[0];
                if (g.bones == null) g.bones = new string[0];
            }
            if (type == null) type = "";
            if (motionSource == null) motionSource = "";
            if (vrm == null) vrm = "";
            if (lookParameters == null) lookParameters = new LookParameterSpec[0];
            if (mouthParameters == null) mouthParameters = new string[0];
            if (harmonicParameters == null) harmonicParameters = new string[0];
            // 감정 이미지는 항상 정규 5슬롯·정규 순서로 재구성 — 알 수 없는 슬롯은 버리고, 빠진 슬롯은 빈 값으로 보충.
            var canon = DefaultEmotionImageSlots();
            if (emotionImages != null)
                foreach (var e in emotionImages)
                {
                    if (e == null) continue;
                    int i = EmotionImageSlots.BuiltInIndex(e.slot);
                    if (i >= 0) canon[i].file = CharacterPaths.NormalizeRelative(e.file);
                }
            emotionImages = canon;

            EnsureAutoGroups();

            // builtinDisabled 정규화(스펙 2026-09-09 모션 체크리스트 §3): '/' 구분·빈 값 제거·중복 제거
            {
                var keys = new List<string>();
                foreach (var k in builtinDisabled ?? new string[0])
                {
                    if (string.IsNullOrWhiteSpace(k)) continue;
                    var n = CharacterPaths.NormalizeRelative(k);
                    if (!keys.Contains(n)) keys.Add(n);
                }
                builtinDisabled = keys.ToArray();
            }
        }

        /// <summary>2D에서 항상 존재해야 하는 자동 그룹 토큰 — 머리·몸(자동 영역)과 가슴·아래(민감 부위).</summary>
        static readonly string[] Live2DAutoGroupTokens = { Vrm.VrmBoneGroups.Head, Vrm.VrmBoneGroups.Body, Vrm.VrmBoneGroups.Chest, Vrm.VrmBoneGroups.LowerBody };
        /// <summary>3D에서 보충하는 자동 그룹 토큰 — 민감 부위 2개(나머지 본 그룹은 자동 매핑이 만든다).</summary>
        static readonly string[] VrmAutoGroupTokens = { Vrm.VrmBoneGroups.Chest, Vrm.VrmBoneGroups.LowerBody };

        /// <summary>
        /// 자동 그룹을 보장한다 — 2D는 머리·몸(자동 영역, 스펙 2026-09-09 자동 파츠 그룹 §4)과 민감 부위(가슴/아래, 스펙 2026-08-28) 4개,
        /// 3D는 자동 매핑이 본 그룹 8개를 만들지만, 손으로 쓴/옛 매니페스트를 위해 민감 2개는 여기서도 보충. 항상 존재해야 매핑 UI에 노출되고 토큰 매칭·자동 배선이 갈 곳이 생긴다.
        /// 이미 같은 이름의 그룹이 있으면(hiyori Body = HitArea 지정) 건드리지 않는다 — 단, 이름만 같고 bones도 유효 drawableIdPrefixes도 없는 그룹
        /// (Id가 빈 HitArea, 사용자가 새로 지은 이름 등)은 토큰 매칭이 영영 안 걸리는 고아 구멍이라 bones만 보충한다(멱등, 사용자가 채운 값은 절대 안 건드림).
        /// Normalize(로드)와 CharacterAutoMapper.Build*(가져오기·자동 매핑 직후) 양쪽이 이 하나를 쓴다.
        /// </summary>
        public void EnsureAutoGroups()
        {
            if (partGroups == null) partGroups = new PartGroup[0];
            var tokens = Kind == CharacterKind.Vrm ? VrmAutoGroupTokens : Live2DAutoGroupTokens;
            var list = new List<PartGroup>(partGroups);
            foreach (var token in tokens)
            {
                PartGroup existing = null;
                foreach (var g in list) if (g != null && g.name == token) { existing = g; break; }
                if (existing == null)
                {
                    list.Add(new PartGroup { name = token, bones = new[] { token }, motions = new string[0], drawableIdPrefixes = new string[0] });
                    continue;
                }
                bool hasBones = existing.bones != null && existing.bones.Length > 0;
                bool hasPrefix = existing.drawableIdPrefixes != null && Array.Exists(existing.drawableIdPrefixes, p => !string.IsNullOrEmpty(p));
                if (!hasBones && !hasPrefix) existing.bones = new[] { token };
            }
            partGroups = list.ToArray();
        }

        /// <summary>
        /// name이 이 캐릭터 종류에서 EnsureAutoGroups가 늘 보장하는 자동 부위인가(2D: 머리·몸·가슴·아래 / 3D: 가슴·아래 — 이름은 토큰 그대로 견준다).
        /// 이런 부위는 지워서 저장해도 다음 로드(Normalize)에 되살아난다 — 표정·모션 설정 창이 [삭제]를 받지 않고 그 까닭을 알리는 데 쓴다(점검 2026-11-17 K-21).
        /// </summary>
        public bool IsAutoGroup(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            var tokens = Kind == CharacterKind.Vrm ? VrmAutoGroupTokens : Live2DAutoGroupTokens;
            return Array.IndexOf(tokens, name) >= 0;
        }

        /// <summary>원자적 저장(SettingsStore.Save와 동일 취지) — 임시 파일 경유 후 교체, 성공 시에만 true.
        /// 교체(File.Replace)는 대상이 일시적으로 잠겨 있으면(백신·인덱서·탐색기류) 튕긴다 — 매핑 창에서
        /// 정책을 연달아 바꾸다 저장 1회가 실패한 제보(2026-08-29)로, 읽기와 같은 정책으로 재시도한다.</summary>
        public bool Save(string characterDir)
        {
            Directory.CreateDirectory(characterDir);
            var path = Path.Combine(characterDir, FileName);
            var tmp = path + ".tmp";
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    File.WriteAllText(tmp, ToJson(), new System.Text.UTF8Encoding(false));
                    if (File.Exists(path)) File.Replace(tmp, path, null);
                    else File.Move(tmp, path);
                    return true;
                }
                catch (Exception e) when ((e is IOException || e is UnauthorizedAccessException) && attempt < IoRetries)
                {
                    System.Threading.Thread.Sleep(IoRetryDelayMs);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[CharacterManifest] 저장 실패({path}): {e.Message}");
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* 정리 실패 무시 */ }
                    return false;
                }
            }
        }

        /// <summary>기존 API 유지용 얇은 래퍼 — 상세 상태는 4-인자 오버로드(out status) 참고.</summary>
        public static bool TryLoad(string characterDir, out CharacterManifest manifest, out string error)
            => TryLoad(characterDir, out manifest, out error, out _);

        /// <summary>Missing/Corrupt/Unreadable을 구분해 돌려준다. 읽기 IO 실패는 최대 IoRetries회 재시도.</summary>
        public static bool TryLoad(string characterDir, out CharacterManifest manifest, out string error, out ManifestLoadStatus status)
        {
            manifest = null; error = ""; status = ManifestLoadStatus.Missing;
            var path = Path.Combine(characterDir, FileName);
            if (!File.Exists(path)) { error = "매니페스트 없음: " + path; return false; }

            string json;
            try
            {
                json = ReadAllTextWithRetry(path);
            }
            catch (IOException e)
            {
                error = "매니페스트 읽기 실패(일시적 IO): " + e.Message;
                status = ManifestLoadStatus.Unreadable;
                return false;
            }
            catch (UnauthorizedAccessException e)
            {
                error = "매니페스트 접근 거부: " + e.Message;
                status = ManifestLoadStatus.Unreadable;
                return false;
            }

            try
            {
                manifest = FromJson(json);
                if (manifest == null) { error = "매니페스트 파싱 실패: " + path; status = ManifestLoadStatus.Corrupt; return false; }
                status = ManifestLoadStatus.Loaded;
                return true;
            }
            catch (Exception e)
            {
                error = "매니페스트 파싱 실패: " + e.Message;
                manifest = null;
                status = ManifestLoadStatus.Corrupt;
                return false;
            }
        }

        /// <summary>일시적 IOException을 IoRetries회까지 IoRetryDelayMs 간격으로 재시도하는 읽기. 마지막 시도의 예외는 그대로 던진다.</summary>
        static string ReadAllTextWithRetry(string path)
        {
            for (int attempt = 1; ; attempt++)
            {
                try { return File.ReadAllText(path); }
                catch (IOException) when (attempt < IoRetries)
                {
                    System.Threading.Thread.Sleep(IoRetryDelayMs);
                }
            }
        }
    }
}

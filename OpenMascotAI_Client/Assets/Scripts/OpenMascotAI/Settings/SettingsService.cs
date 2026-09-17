// ──────────────────────────────────────────────────────────────────────────────
// Settings/SettingsService.cs
// 설정의 런타임 보관소(정적) — Current(확정)/Draft(설정창 편집 사본), 부팅 로드·마이그레이션, 커밋·취소·초기화.
// 앱 전역(AudioBridge·GUI·Characters·Windows 등)이 Current를 읽고, SettingController/SaveController가 Draft 수명을 관리한다. 메인스레드 전용.
// EN: Static runtime store for settings — Current (committed) vs Draft (settings-window copy), boot load with
//     migration, commit/cancel/reset. Read app-wide; Draft lifecycle driven by the settings window. Main thread only.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Settings
{
    /// <summary>
    /// 설정의 런타임 보관소. Current = 확정값(부팅 로드), Draft = 설정창 편집 사본.
    /// 커밋 = Current 교체 + 즉시 저장. 취소 = Draft 폐기.
    /// EnsureInitialized는 Awake 순서에 안전한 지연 초기화(멱등).
    /// </summary>
    public static class SettingsService
    {
        /// <summary>확정된 설정(부팅 로드·커밋 결과). Init 전에는 null.</summary>
        public static AppSettings Current { get; private set; }
        /// <summary>설정창이 열려 있는 동안의 편집 사본. 닫히면 null.</summary>
        public static AppSettings Draft { get; private set; }
        /// <summary>settings.json 경로(Init에서 정해짐).</summary>
        public static string FilePath { get; private set; }
        /// <summary>편집 중이면 Draft, 아니면 Current — 미리보기가 읽는 값.</summary>
        public static AppSettings Active => Draft ?? Current;
        /// <summary>Init을 마쳤는가.</summary>
        public static bool Initialized => Current != null;

        /// <summary>
        /// settings.json을 읽지 못해(잠김·접근 거부) 파일을 건드리지 않고 메모리 기본값으로 기동한 상태.
        /// 이 동안 Current는 실제 설정이 아니므로 사용자 조작이 아닌 자동 저장(부팅 시 기본값 채우기 등)은 건너뛰어야 한다.
        /// 저장이 성사되면(사용자의 명시적 저장·초기화) 파일이 메모리와 같아지므로 해제된다.
        /// </summary>
        public static bool LoadedFromFallback { get; private set; }

        /// <summary>실사용 진입점 — 경로·레거시 소스를 기본값으로 1회 초기화.</summary>
        public static void EnsureInitialized()
        {
            if (Initialized) return;
            Init(SettingsPaths.ResolveDefault(), new PlayerPrefsSource());
        }

        /// <summary>경로·레거시 소스를 지정해 초기화(테스트가 직접 부른다). 파일 없음 → 마이그레이션 또는 기본값 생성 후 저장,
        /// 손상 → 기본값 재생성, 읽기 실패 → 파일 보존·메모리 기본값(LoadedFromFallback). 끝에 UpgradeSchema·Normalize.</summary>
        public static void Init(string filePath, ILegacySource legacy)
        {
            FilePath = filePath;
            var loaded = SettingsStore.Load(filePath, out var status);
            LoadedFromFallback = status == LoadStatus.Unreadable;
            if (status == LoadStatus.Unreadable)
            {
                // 정상일 수 있는 파일을 못 읽은 것뿐 — 기본값으로 덮어쓰거나 레거시를 재마이그레이션하면
                // 실데이터를 잃는다. 메모리 기본값으로 기동만 하고 파일·레거시는 손대지 않는다
                // (이후 사용자가 설정을 바꿔 Save하면 그때 덮어쓴다 — 명시적 의도).
                Debug.LogWarning("[SettingsService] settings.json을 읽지 못해 이번 세션은 기본값으로 기동 (파일 보존)");
                loaded = new AppSettings();
            }
            else if (loaded == null)
            {
                bool migrated = false;
                if (legacy != null && LegacyMigration.HasLegacyData(legacy))
                {
                    loaded = LegacyMigration.Migrate(legacy);
                    migrated = true;
                }
                else
                {
                    loaded = new AppSettings();
                }
                loaded.UpgradeSchema();   // 디스크에 v2 형태가 잠깐이라도 남지 않게 — 뒤의 공통 UpgradeSchema는 멱등
                bool saved = SettingsStore.Save(filePath, loaded);
                // 저장이 실제로 성사됐을 때만 레거시 키 삭제 —
                // 저장 실패 시 키를 보존해 다음 부팅에서 재마이그레이션한다 (데이터 유실 창 봉쇄)
                if (migrated && saved)
                {
                    LegacyMigration.DeleteLegacyKeys(legacy);
                    Debug.Log("[SettingsService] PlayerPrefs → settings.json 마이그레이션 완료");
                }
            }
            loaded.UpgradeSchema();
            loaded.Normalize();
            Current = loaded;
            Draft = null;
        }

        /// <summary>Current를 저장. 성공 시 true (실패는 로그만, 메모리 값 유지).</summary>
        public static bool Save()
        {
            bool ok = SettingsStore.Save(FilePath, Current);
            if (ok) LoadedFromFallback = false;   // 파일이 메모리와 같아졌다 — 폴백 상태 해제
            return ok;
        }

        /// <summary>JSON 왕복 깊은 복사 — Draft 생성용(JsonUtility 직렬화 대상 필드만 복사된다).</summary>
        public static AppSettings Clone(AppSettings s)
            => JsonUtility.FromJson<AppSettings>(JsonUtility.ToJson(s));

        /// <summary>설정창 열기 — Current 복사본을 Draft로 만든다.</summary>
        public static AppSettings BeginDraft()
        {
            Draft = Clone(Current);
            return Draft;
        }

        /// <summary>확인 — Draft를 Current로 교체하고 즉시 저장. 호출 전에 CarryOverExternalFields를 거쳐야 설정창 밖 기록이 살아남는다.</summary>
        public static void CommitDraft()
        {
            if (Draft == null) return;
            Current = Draft;
            Draft = null;
            Save();
        }

        /// <summary>취소 — Draft를 버린다(Current 불변).</summary>
        public static void CancelDraft() => Draft = null;

        /// <summary>
        /// 설정창 밖(바인딩 미경유)에서 Current에 직접 기록되는 필드를 커밋 직전 Draft로 이월한다 —
        /// 안 하면 Current=Draft 교체가 트레이 도킹·서버 캐릭터명·창 위치/크기·잠금 상태·캐릭터 배치를
        /// 삼킨다. 서버 IP/포트는 일부러 이월하지 않는다(설정창 입력이 우선 — '서버 적용'은 즉시 승격 경로).
        /// character 섹션(대기 모션 등 설정창 편집 필드) 통째 이월은 금지 — 캐릭터별 배치·배율은
        /// 별도 섹션인 characters(CharacterState)로 분리되어 있어 그쪽만 통째로 이월한다.
        /// 설정창 밖 Current 기록자를 새로 만들면 반드시 여기(와 SettingsServiceTests)에 추가할 것.
        /// </summary>
        public static void CarryOverExternalFields(AppSettings cur, AppSettings draft)
        {
            if (cur == null || draft == null) return;
            draft.misc.statusDockLeft = cur.misc.statusDockLeft;   // 트레이 상태등 도킹 (UiRuntimeBootstrap)
            draft.misc.logConversationOnly = cur.misc.logConversationOnly;   // 로그창 '대화만 보기' 토글 (LogController)
            draft.voice.callName = cur.voice.callName;             // 서버 health의 캐릭터명 (ServerClient)
            draft.locking = cur.locking;   // 잠금 탭은 Current에 직접 기록 — 섹션째 (Draft는 잠금을 편집하지 않음)
            draft.windows = cur.windows;   // 창 위치·크기 (DraggableWindow) — 참조 이월로 충분
            draft.characters = cur.characters;   // 캐릭터별 위치·배율·현재 캐릭터 — 참조 이월(창 목록과 동일 규약)
            // update: 인트로·업데이트 탭이 Current에 직접 쓰는 필드만 이월. checkOnStartup은 설정창 토글이 Draft를 편집하므로 Draft 값 유지.
            draft.update.skippedVersion  = cur.update.skippedVersion;
            draft.update.pendingTag      = cur.update.pendingTag;
            draft.update.feedUrlOverride = cur.update.feedUrlOverride;
            // 자비스 마스터 토글은 탭·트레이가 Current에 직접 기록 — 나머지 jarvis 필드는 Draft 편집.
            if (cur.jarvis != null && draft.jarvis != null) draft.jarvis.enabled = cur.jarvis.enabled;
        }

        /// <summary>설정 초기화(구 ResetSettings의 DeleteAll 대체) — 기본값 교체 + 저장.
        /// UI 언어는 이월한다 — 초기화가 화면 언어를 OS 언어로 되돌리면(기본값은 미정 "") 지금 읽고 있는 화면이
        /// 통째로 바뀌어 초기화를 되돌릴 방법조차 못 읽게 된다(스펙 2026-09-15 ui-i18n §9).</summary>
        public static void ResetToDefaults()
        {
            string uiLanguage = Current != null && Current.misc != null ? Current.misc.uiLanguage : null;
            Current = new AppSettings();
            if (!string.IsNullOrEmpty(uiLanguage)) Current.misc.uiLanguage = uiLanguage;
            Draft = null;
            Save();
        }

        /// <summary>테스트 전용 — 정적 상태 초기화.</summary>
        public static void ResetForTests()
        {
            Current = null;
            Draft = null;
            FilePath = null;
            LoadedFromFallback = false;
        }
    }
}

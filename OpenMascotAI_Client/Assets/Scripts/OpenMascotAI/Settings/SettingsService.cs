// ──────────────────────────────────────────────────────────────────────────────
// Settings/SettingsService.cs
// 설정의 런타임 보관소(정적) — Current(확정)/Draft(설정창 편집 사본), 부팅 로드·마이그레이션, 커밋·취소·초기화,
// 미저장 변경 판정(HasUnsavedChanges, 설정창 밖 기록 필드 제외)·첫 실행 세션 표식(CreatedThisSession)·저장 프레임 제한 일회 이관(MigrateLegacyFrameLimit).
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
        /// 이 동안 Current는 실제 설정이 아니므로 사용자 조작이 아닌 자동 저장은 SaveAuto로 부른다(건너뛴다).
        /// 저장이 성사되면(사용자의 명시적 저장·초기화 — Save가 원본 사본을 먼저 남긴다) 파일이 메모리와 같아지므로 해제된다.
        /// </summary>
        public static bool LoadedFromFallback { get; private set; }

        /// <summary>
        /// 이번 실행이 settings.json을 처음 만들었는가(파일 없음 + 옛 PlayerPrefs 없음 = 새 설치의 첫 실행, C14).
        /// 손상돼 다시 만든 파일·옛 설정에서 옮겨 온 설치·못 읽은 파일은 쓰던 사람이라 아니다. 첫 실행 안내 말풍선이 본다
        /// (한 번 띄운 기록은 misc.firstRunHintShown).
        /// </summary>
        public static bool CreatedThisSession { get; private set; }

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
            CreatedThisSession = false;
            s_unreadableCopyMade = false;   // 새로 읽었다 — 앞서 뜬 사본은 이번 원본의 사본이 아니다
            s_frameLimitMigrationChecked = false;   // 새로 읽은 설정은 아직 프레임 제한 이관 판정 전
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
                    // 파일도 옛 설정도 없다 = 새 설치의 첫 실행. 손상 파일(Corrupt)을 다시 만든 경우는 쓰던 설치라 아니다.
                    CreatedThisSession = status == LoadStatus.Missing;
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

        /// <summary>못 읽은 원본을 덮기 전에 남기는 사본의 태그 — settings.json.unreadable-&lt;시각&gt;.bak.</summary>
        public const string UnreadableBackupTag = "unreadable";

        /// <summary>폴백 세션에서 설정창을 처음 열 때 한 번 띄우는 안내(K2 검토 후속) — 화면 문구라 쓰는 곳에서 Loc.T로 번역한다. 사람 이름은 넣지 않는다.</summary>
        public const string FallbackSessionNotice = "설정 파일을 읽지 못해 기본 설정으로 시작했어요. 여기서 저장하면 원래 파일은 .bak 사본으로 남겨 둬요.";   // loc-key

        // 이번 세션에 못 읽은 원본의 사본을 이미 남겼는가 — 사본은 성공하고 교체만 실패하는 잠금에서 명시적 저장마다 .bak이 쌓이지 않게 한 번만 뜬다.
        static bool s_unreadableCopyMade;

        // 폴백 세션에서 자동 저장을 건너뛴다는 경고를 이미 남겼는가 — 자동 저장은 자주 불리므로 한 번만 알린다.
        static bool s_autoSaveSkipWarned;

        /// <summary>
        /// Current를 저장 — 사용자가 설정 값을 직접 바꾸거나 확정한 경로만(설정창 확인·초기화·비밀번호 변경·서버 적용·트레이 자비스/도킹 토글 등).
        /// 위치·크기·3D 뷰·잠금 상태·업데이트 표식([지금 업데이트]·[나중에])처럼 쓰다 보면 생기는 기록은 SaveAuto. 성공 시 true (실패는 로그만, 메모리 값 유지).
        /// 폴백 세션(LoadedFromFallback)이면 먼저 원본을 다시 읽어 보고, 이 세션이 한 번도 반영하지 못한 원본을
        /// settings.json.unreadable-&lt;시각&gt;.bak으로 복사한 뒤 쓴다 — 사본을 못 뜨면(여전히 잠김) 쓰지 않고 false(D22).
        /// 사본은 세션당 하나 — 사본 뒤 저장만 실패해 다시 누르는 경우 같은 원본의 사본을 또 만들지 않는다(K2 검토 후속).
        /// </summary>
        public static bool Save()
        {
            if (LoadedFromFallback && !PreserveUnreadableOriginal()) return false;
            bool ok = SettingsStore.Save(FilePath, Current);
            if (ok) LoadedFromFallback = false;   // 파일이 메모리와 같아졌다 — 폴백 상태 해제
            return ok;
        }

        /// <summary>
        /// 자동 저장(부팅 기본값 채우기·서버 헬스 OK의 캐릭터명·사운드 장치 가져오기 등 사용자 조작이 아닌 기록).
        /// 폴백 세션이면 저장하지 않고 false — Current가 실제 설정이 아니라 기본값이라 실파일을 덮으면 설정을 잃는다(경고는 세션당 한 번).
        /// 아니면 Save와 같다.
        /// </summary>
        public static bool SaveAuto()
        {
            if (LoadedFromFallback)
            {
                if (!s_autoSaveSkipWarned)
                {
                    s_autoSaveSkipWarned = true;
                    Debug.LogWarning("[SettingsService] settings.json을 못 읽고 기본값으로 뜬 세션 — 자동 저장을 건너뛴다(원본 보존). " +
                                     "설정창에서 직접 저장하면 원본을 .bak으로 남긴 뒤 저장한다");
                }
                return false;
            }
            return Save();
        }

        /// <summary>
        /// 캐릭터 위치 기록 — 끌기 끝·배율 조절·가운데로 불러오기가 위치를 확정할 때(SaveController.SaveLive2DLocation). 저장할 뜻이 있는 조작이
        /// 아니라 자동 저장(SaveAuto) — settings.json을 못 읽은 세션이면 메모리에만 남기고 실파일을 덮지 않는다(D22). 저장했으면 true.
        /// </summary>
        public static bool RecordCharacterPosition(float x, float y, float z)
        {
            if (Current == null) return false;
            var ch = Current.CurrentCharacterState();
            ch.hasPosition = true;
            ch.posX = x;
            ch.posY = y;
            ch.posZ = z;
            return SaveAuto();
        }

        /// <summary>창 위치 기록 — 창 끌기 끝·끄는 도중 창 닫힘(DraggableWindow). 자동 저장(SaveAuto, D22). id가 비면 무시. 저장했으면 true.</summary>
        public static bool RecordWindowPosition(string windowId, float x, float y)
        {
            if (Current == null || string.IsNullOrEmpty(windowId)) return false;
            var rect = Current.Window(windowId);
            rect.hasPos = true;
            rect.x = x;
            rect.y = y;
            return SaveAuto();
        }

        /// <summary>창 크기 기록 — 크기 조절 끝(WindowResizeGrip → DraggableWindow.SaveSize). 자동 저장(SaveAuto, D22). id가 비면 무시. 저장했으면 true.</summary>
        public static bool RecordWindowSize(string windowId, float w, float h)
        {
            if (Current == null || string.IsNullOrEmpty(windowId)) return false;
            var rect = Current.Window(windowId);
            rect.hasSize = true;
            rect.w = w;
            rect.h = h;
            return SaveAuto();
        }

        /// <summary>
        /// [지금 업데이트](설정창 업데이트 탭) — 재시작을 넘기는 표식 pendingTag = tag를 세우고 [나중에] 기록 skippedVersion을 비운 뒤 자동 저장(SaveAuto).
        /// 저장하는 값이 이 표식뿐이라 못 읽은 세션(폴백)에서 실파일을 덮지 않는다(D22 재검토). 저장하지 못하면(폴백 세션·쓰기 실패) 메모리의
        /// 두 값도 되돌린다 — 남기면 같은 세션의 소프트 재시작(언어 변경 등) 때 인트로가 묻지 않고 업데이트를 진행한다. tag가 비면 무시. 저장했으면 true.
        /// </summary>
        public static bool MarkUpdateNow(string tag)
        {
            if (Current == null || string.IsNullOrEmpty(tag)) return false;
            var u = Current.update;
            string prevPending = u.pendingTag, prevSkipped = u.skippedVersion;
            u.pendingTag = tag;
            u.skippedVersion = "";
            if (SaveAuto()) return true;
            u.pendingTag = prevPending;
            u.skippedVersion = prevSkipped;
            return false;
        }

        /// <summary>
        /// 업데이트 전 저사양 프리셋 사용자의 저장 프레임 제한 일회 이관(G18 사용자 확인, K11) — 판정은 FrameLimitMigrationRules,
        /// suggestedFpsOf는 presetId → 프리셋 권장 fps(GraphicsPresetLibrary.SuggestedFpsOf, 모르면 null). 판정이 무언가를 바꾸면(값 이동 또는 표식)
        /// 자동 저장(SaveAuto — 사용자 조작이 아닌 이관 기록). 부팅 이음매(SaveController.EnsureSettingsLoaded)가 그래픽 적용(인트로 프레임 상한·그래픽 탭
        /// 로드) 전에 부른다. 판정은 Init 뒤 첫 호출 한 번뿐이다 — 이음매는 설정창을 열 때도 지나는데, Draft가 있을 때 Current의 값만 옮기면 확인이
        /// Draft로 덮어 값은 되돌고 표식만 남는다. 못 읽은 세션(폴백)은 Current가 실제 설정이 아니라 건드리지 않는다(다음 기동에 판정). 저장했으면 true.
        /// </summary>
        public static bool MigrateLegacyFrameLimit(System.Func<int, int> suggestedFpsOf)
        {
            if (Current == null || s_frameLimitMigrationChecked) return false;
            s_frameLimitMigrationChecked = true;
            if (LoadedFromFallback) return false;
            if (!FrameLimitMigrationRules.Apply(Current.graphics, CreatedThisSession, suggestedFpsOf)) return false;
            return SaveAuto();
        }

        // 이번 Init 뒤 저장 프레임 제한 이관을 이미 판정했는가 — MigrateLegacyFrameLimit는 세션의 첫 부팅 이음매에서만 판정한다.
        static bool s_frameLimitMigrationChecked;

        /// <summary>
        /// 폴백 세션의 명시적 저장 직전 — 원본을 한 번 더 읽어 본 뒤(그 사이 잠금이 풀렸을 수 있다) 덮어도 되는지 정한다.
        /// 없어졌거나(Missing) 손상돼 Load가 이미 .bak으로 치웠으면(Corrupt) 남길 것이 없다. 읽혔든 여전히 못 읽든 원본은
        /// 이 세션이 반영하지 못한 실제 설정이므로 사본을 남기고, 사본조차 못 뜨면 false(쓰지 않는다).
        /// </summary>
        static bool PreserveUnreadableOriginal()
        {
            // 이번 세션에 이미 사본을 떴다 — 그 뒤 저장이 실패했다면 원본은 그대로라 첫 사본이 여전히 원본이다(세션당 하나, K2 검토 후속).
            if (s_unreadableCopyMade) return true;
            SettingsStore.Load(FilePath, out var status);
            if (status == LoadStatus.Missing || status == LoadStatus.Corrupt) return true;
            var copy = AtomicFile.CopyAside(FilePath, UnreadableBackupTag, System.DateTime.Now);
            if (copy == null)
            {
                Debug.LogWarning("[SettingsService] 못 읽은 settings.json의 사본을 만들지 못해 저장하지 않는다(원본 보존) — 잠금이 풀린 뒤 다시 저장하면 된다");
                return false;
            }
            s_unreadableCopyMade = true;
            Debug.LogWarning("[SettingsService] 기동 때 못 읽은 settings.json을 " + System.IO.Path.GetFileName(copy) +
                             "로 보존하고 지금 설정으로 저장한다" + (status == LoadStatus.Loaded ? " (원본은 지금은 읽힌다 — 필요하면 그 파일로 되돌릴 수 있다)" : ""));
            return true;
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

        /// <summary>
        /// 확인 — CommitDraft와 같되 저장 결과를 돌려주고, 저장하지 못하면 Current·Draft를 그대로 되돌린다(점검 2026-11-17 K-10 — 전에는 결과를 버려
        /// 파일에 못 썼는데도 "설정을 저장했어요"가 나갔다). 설정창([확인])이 이 결과로 창을 닫을지 정한다. Draft가 없으면 Current를 그대로 저장한 결과.
        /// </summary>
        public static bool TryCommitDraft()
        {
            if (Draft == null) return Save();
            var previous = Current;
            var draft = Draft;
            Current = draft;
            Draft = null;
            if (Save()) return true;
            Current = previous;
            Draft = draft;
            return false;
        }

        /// <summary>취소 — Draft를 버린다(Current 불변).</summary>
        public static void CancelDraft() => Draft = null;

        /// <summary>지금 설정창 편집(Draft)에 저장되지 않은 변경이 있는가(C3) — Draft가 없으면 false. <see cref="HasUnsavedChanges(AppSettings, AppSettings)"/>.</summary>
        public static bool HasUnsavedChanges() => HasUnsavedChanges(Current, Draft);

        /// <summary>
        /// draft를 확인으로 커밋하면 current가 바뀌는가(C3 "저장하지 않은 변경이 있어요"·닫기 확인 카드). 설정창 밖에서 Current에 바로 쓰는 필드
        /// (트레이·로그창·서버 헬스·잠금·창 위치·캐릭터 배치·업데이트 표식·자비스 마스터)는 이미 저장된 값이라 빼야 한다 — 그 목록은
        /// <see cref="CarryOverExternalFields"/> 한 곳이다: draft의 사본에 같은 이월을 적용한 뒤 두 JSON을 비교하므로 이월 목록이 늘면
        /// 이 판정도 저절로 따라간다. 입력은 바꾸지 않는다(사본에만 이월). 둘 중 하나라도 null이면 false.
        /// 3D 뷰(회전·조명)는 Draft 밖(characters)이라 여기서 보이지 않는다 — CharacterViewSnapshot.Differs가 따로 본다.
        /// </summary>
        public static bool HasUnsavedChanges(AppSettings current, AppSettings draft)
        {
            if (current == null || draft == null) return false;
            var probe = Clone(draft);
            CarryOverExternalFields(current, probe);
            return JsonUtility.ToJson(probe) != JsonUtility.ToJson(current);
        }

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
            draft.misc.lastMicOn = cur.misc.lastMicOn;             // 마지막 마이크 상태 — 트레이·캐릭터 메뉴 토글 (ServerClient.NoteUserToggle, D27)
            draft.misc.lastRealTalkOn = cur.misc.lastRealTalkOn;   // 마지막 리얼톡 상태 — 트레이·캐릭터 메뉴·자비스 토글 (같은 곳)
            draft.misc.firstRunHintShown = cur.misc.firstRunHintShown;   // 첫 실행 안내를 띄운 기록 — 안내 말풍선 러너 (UiRuntimeBootstrap.Core, C14)
            draft.misc.quietMode = cur.misc.quietMode;                   // 조용한 모드 — 트레이·캐릭터 메뉴 토글 (UiRuntimeBootstrap.Tray, F10)
            draft.misc.lastGreetingDate = cur.misc.lastGreetingDate;     // 하루 첫 인사를 마친 날짜 — greeting_result (ServerClient, F22)
            draft.misc.showAdvanced = cur.misc.showAdvanced;             // '고급 설정 보기' — 설정 창 메뉴 아래 스위치가 Current에 바로 쓴다(스펙 2026-10-16 character-app-ui §4-1)
            // 저장 프레임 제한 일회 이관 표식 — 부팅 이음매가 Current에 세운다(MigrateLegacyFrameLimit, K11). 프리셋·프레임 제한 값 자체는 Draft 편집.
            draft.graphics.frameLimitMigrated = cur.graphics.frameLimitMigrated;
            // 트레이 "30분·1시간 조용히"(일시 방해 금지, F13) — 트레이·캐릭터 메뉴 토글이 Current에 직접 기록한다. 시간대·프로그램 목록은 Draft 편집.
            if (cur.doNotDisturb != null && draft.doNotDisturb != null)
            {
                draft.doNotDisturb.snoozeUntilUtcTicks = cur.doNotDisturb.snoozeUntilUtcTicks;
                draft.doNotDisturb.snoozeMinutes = cur.doNotDisturb.snoozeMinutes;
            }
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
            CreatedThisSession = false;
            s_autoSaveSkipWarned = false;
            s_unreadableCopyMade = false;
            s_frameLimitMigrationChecked = false;
        }
    }
}

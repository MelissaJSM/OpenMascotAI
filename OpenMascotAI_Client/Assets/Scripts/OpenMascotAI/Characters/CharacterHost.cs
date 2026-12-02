// ──────────────────────────────────────────────────────────────────────────────
// Characters/CharacterHost.cs
// 현재 캐릭터(LoadedCharacter)의 소유자 MonoBehaviour — 기동 로드·교체(동기/코루틴)·가져오기(워커 복사)·파괴·CharacterChanged 발행.
// GameManager가 Awake에서 Initialize(ctx)로 띄우고, 설정창·자비스가 SwitchTo/ImportAsync/ReloadCurrent를 부른다.
// 메인 스레드 전용. 교체 중(IsLoading)에는 다른 교체·가져오기를 거절한다.
// EN: MonoBehaviour that owns the live character: boot load, sync/async switch, background-copy import,
//     disposal, and the CharacterChanged event consumers rebind on. Initialized by GameManager;
//     driven by the settings window and Jarvis. Main-thread only; rejects re-entrant switches while loading.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Threading.Tasks;
using OpenMascotAI.Settings;
using OpenMascotAI.Diagnostics;
using UnityEngine;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Characters
{
    /// <summary>
    /// 현재 캐릭터의 소유자(스펙 §6.3). GameManager GO에 붙어 기동 시 동기 로드, 교체는 코루틴.
    /// 새 캐릭터 로드 성공 후에만 이전을 파괴하고 CharacterChanged(next)를 발행한다.
    /// </summary>
    public sealed class CharacterHost : MonoBehaviour
    {
        /// <summary>캐릭터 폴더 관리자 — Initialize에서 생성. 설정창 캐릭터 탭이 Scan/Delete/RestoreDefault에 쓴다.</summary>
        public CharacterLibrary Library { get; private set; }
        /// <summary>지금 화면에 있는 캐릭터. 로드 전·실패 시 null. 교체되면 이전 인스턴스는 이미 Dispose된 상태.</summary>
        public LoadedCharacter Current { get; private set; }
        /// <summary>로더에 넘기는 씬 참조(부모 Transform·립싱크 AudioSource·시선 타깃).</summary>
        public LoaderContext Context { get; private set; }
        /// <summary>교체·가져오기 진행 중 — true면 SwitchTo/SwitchToSync/ImportAsync가 BusyMessage로 거절한다.</summary>
        public bool IsLoading { get; private set; }

        /// <summary>
        /// 교체·가져오기를 거절한 이유(이미 다른 캐릭터를 불러오는 중 — IsLoading). 캐릭터 카드는 가져오기가 이 이유로 실패하면 본문에서 끝난 뒤 다시 하라고 한다
        /// (Characters/Ui/CharacterUiModel.FailureBody — C4a 검토 후속: 이유 글을 해요체로 바꾸고 견줄 수 있게 이름을 붙였다).
        /// </summary>
        public static string BusyMessage => Loc.T("다른 캐릭터를 불러오는 중이에요");

        /// <summary>
        /// 새 캐릭터가 준비된 뒤(이전은 이미 파괴됨) 발행. 소비자는 여기서 재바인드한다.
        /// 핸들러 안에서 SwitchTo/SwitchToSync를 호출하지 말 것(재진입 금지).
        /// 한 핸들러가 던져도 나머지 핸들러는 계속 실행된다(스펙 §6.4) — 예외는 로그로만 남는다.
        /// </summary>
        public event Action<LoadedCharacter> CharacterChanged;

        /// <summary>
        /// 감정 이미지 슬롯이 바뀐 뒤(파일·매니페스트·LoadedCharacter.EmotionImages 모두 갱신 완료) 발행. 인자 = 슬롯 이름.
        /// 설정 카드가 NotifyEmotionImageChanged로 쏜다. 캐릭터 교체 자체는 CharacterChanged로 충분(전 슬롯이 바뀜).
        /// </summary>
        public event Action<string> EmotionImageChanged;

        // 측정 전용 — 첫 Adopt(기동 캐릭터 표시) 시각을 PerfProbe.Startup에 한 번만 찍는다.
        bool _startupShownMarked;

        /// <summary>핸들러별 격리 발행 — RaiseIsolated를 거친다(RaiseCharacterChanged와 동일 규약).</summary>
        public void NotifyEmotionImageChanged(string slot) => RaiseIsolated(EmotionImageChanged, slot);

        /// <summary>기동 경로: 라이브러리 준비 → 기본 캐릭터 보장 → currentId 로드(실패 시 기본 캐릭터 CharacterPaths.DefaultId로 폴백).</summary>
        public void Initialize(LoaderContext ctx, string portableRoot = null, string packRoot = null)
        {
            Context = ctx ?? new LoaderContext();
            var portable = portableRoot ?? CharacterPaths.PortableRoot();
            Library = new CharacterLibrary(CharacterPaths.RuntimeRoot(portable), packRoot ?? CharacterPaths.PackRootDefault());
            SettingsService.EnsureInitialized();
            if (!Library.EnsureDefault(out var err)) Debug.LogError("[CharacterHost] 기본 캐릭터 준비 실패: " + err);

            var wanted = SettingsService.Current.characters.currentId;
            if (string.IsNullOrEmpty(wanted)) wanted = CharacterPaths.DefaultId;
            var wantedEntry = Library.Get(wanted);
            if (wantedEntry != null && wantedEntry.Manifest != null && wantedEntry.Manifest.Kind == CharacterKind.Vrm)
            {
                // VRM은 비동기 로드만 가능(스펙 2026-08-17 §3.3): 로드 완료까지 캐릭터 없이 UI만 뜬다. 실패하면 기본 캐릭터로 폴백.
                SwitchTo(wanted, (ok, err) =>
                {
                    if (ok) return;
                    Debug.LogWarning($"[CharacterHost] '{wanted}' VRM 로드 실패({err}) → 기본 캐릭터로 폴백");
                    if (!SwitchToSync(CharacterPaths.DefaultId, out var fbErr) && Current == null)
                        Debug.LogError("[CharacterHost] 기본 캐릭터 로드 실패 — 캐릭터 없이 기동: " + fbErr);
                });
                return;
            }
            // 위에서 이미 읽어들인 wantedEntry를 재사용 — 같은 매니페스트를 두 번 읽고 파싱·Validate하지 않는다(A8).
            // wantedEntry가 null이면(존재하지 않는 id) 문자열 오버로드로 폴백해 기존과 동일한 "캐릭터 없음: {0}" 메시지를 낸다.
            string loadErr;
            bool switched = wantedEntry != null
                ? SwitchToSyncEntry(wantedEntry, out loadErr)
                : SwitchToSync(wanted, out loadErr);
            if (!switched)
            {
                // 폴백 경고는 실제로 폴백을 시도할 때만 — wanted가 이미 기본 캐릭터면 폴백할 곳이 없다.
                if (wanted != CharacterPaths.DefaultId)
                {
                    Debug.LogWarning($"[CharacterHost] '{wanted}' 로드 실패({loadErr}) → 기본 캐릭터로 폴백");
                    SwitchToSync(CharacterPaths.DefaultId, out loadErr);
                }
                if (Current == null)
                    Debug.LogError("[CharacterHost] 기본 캐릭터 로드 실패 — 캐릭터 없이 기동: " + loadErr);
            }
        }

        /// <summary>동기 교체(기동·테스트·에디터). 실패 시 현재 유지.</summary>
        public bool SwitchToSync(string id, out string error)
        {
            error = "";
            if (IsLoading) { error = BusyMessage; return false; }
            var entry = Library?.Get(id);
            if (entry == null) { error = Loc.F("캐릭터 폴더에 그 캐릭터가 없어요: {0}", id); return false; }
            return SwitchToSyncEntry(entry, out error);
        }

        /// <summary>동기 교체 — 이미 읽어들인 entry를 재사용한다(부팅 경로가 같은 매니페스트를 두 번 읽지 않도록, A8).
        /// entry는 Library.Get()이 만든 것과 동등해야 한다(Validate가 이미 반영된 상태). 이름을 SwitchToSync(string)과
        /// 겹치는 오버로드 대신 SwitchToSyncEntry로 분리한다 — CharacterEntry가 null일 수 있어 오버로드 상태에서는
        /// 호출부의 null 리터럴/기본값이 어느 쪽으로 갈지 모호해질 수 있었다(리뷰 M9).</summary>
        public bool SwitchToSyncEntry(CharacterEntry entry, out string error)
        {
            error = "";
            if (IsLoading) { error = BusyMessage; return false; }
            if (entry == null) { error = Loc.T("불러올 캐릭터가 없어요"); return false; }
            IsLoading = true;
            try
            {
                if (!CharacterLoader.TryLoadSync(entry, Context, out var next, out error)) return false;
                Adopt(next);
                return true;
            }
            finally { IsLoading = false; }
        }

        /// <summary>비동기 교체(설정창). done(success, error).</summary>
        public void SwitchTo(string id, Action<bool, string> done)
        {
            if (IsLoading) { done?.Invoke(false, BusyMessage); return; }
            var entry = Library?.Get(id);
            if (entry == null) { done?.Invoke(false, Loc.F("캐릭터 폴더에 그 캐릭터가 없어요: {0}", id)); return; }
            StartCoroutine(SwitchRoutine(entry, done));
        }

        /// <summary>현재 캐릭터 재로드(텍스처 품질 변경 등).</summary>
        public void ReloadCurrent(Action<bool, string> done)
        {
            if (Current == null) { done?.Invoke(false, Loc.T("지금 불러온 캐릭터가 없어요")); return; }
            SwitchTo(Current.Id, done);
        }

        /// <summary>SwitchTo의 코루틴 본체 — 로드가 끝날 때까지 IsLoading을 세우고, 성공했을 때만 Adopt로 교체한다.</summary>
        IEnumerator SwitchRoutine(CharacterEntry entry, Action<bool, string> done)
        {
            IsLoading = true;
            LoadedCharacter next = null; string err = "";
            yield return CharacterLoader.LoadAsync(entry, Context, (c, e) => { next = c; err = e; });
            IsLoading = false;
            if (next == null) { done?.Invoke(false, err); yield break; }
            Adopt(next);
            done?.Invoke(true, "");
        }

        // ── 가져오기 ────────────────────────────────────────────────────────
        // 복사 진행률은 워커 스레드가 쓰고 코루틴이 읽는다 — volatile로 최신 값이 보이게만 하면 되고,
        // 두 값이 서로 다른 순간의 것이어도 표시가 한 프레임 어긋날 뿐이라 잠금은 쓰지 않는다.
        volatile int _copyDone, _copyTotal;

        /// <summary>
        /// 비동기 가져오기(스펙 §8-4). 검증·마무리는 메인 스레드, 파일 복사만 워커 스레드로 돌려
        /// 큰 모델을 가져올 때 화면이 얼지 않게 한다. progress(done, total)는 값이 바뀔 때만 호출된다.
        /// model3Path는 .model3.json 외에 .vrm 경로도 받는다(라이브러리가 확장자로 분기).
        /// </summary>
        public void ImportAsync(string model3Path, Action<int, int> progress, Action<ImportResult> done)
        {
            if (IsLoading) { done?.Invoke(ImportResult.Fail(BusyMessage)); return; }
            if (Library == null) { done?.Invoke(ImportResult.Fail(Loc.T("캐릭터 목록이 아직 준비되지 않았어요."))); return; }
            if (!Library.ValidateImport(model3Path, out var plan, out var error)) { done?.Invoke(ImportResult.Fail(error)); return; }
            try
            {
                StartCoroutine(ImportRoutine(plan, progress, done));
            }
            catch (Exception e)
            {
                // StartCoroutine 자체가 실패하면(예: 이 컴포넌트가 비활성 상태) 코루틴 본문은 한 줄도 돌지 않으므로
                // IsLoading은 아직 false다 — 여기서 풀어줄 잠금이 없다, 실패만 알리면 된다.
                done?.Invoke(ImportResult.Fail(Loc.F("가져오기를 시작하지 못했어요: {0}", e.Message)));
            }
        }

        /// <summary>ImportAsync의 코루틴 본체 — 복사는 Task.Run(워커), 진행률은 volatile 필드를 프레임마다 폴링해 메인에서 알린다.
        /// 복사 실패면 대상 폴더를 지우고 실패 통지, 성공이면 FinishImport(자동 매핑·저장·로드)까지 메인에서 마친다.</summary>
        IEnumerator ImportRoutine(ImportPlan plan, Action<int, int> progress, Action<ImportResult> done)
        {
            // IsLoading은 코루틴이 실제로 돌기 시작한 뒤(첫 줄)에 세운다 — ImportAsync에서 미리 세우면
            // StartCoroutine 자체가 실패했을 때 IsLoading이 true로 박힌 채 풀어줄 코루틴이 없어 영구 잠금이 된다.
            IsLoading = true;
            _copyDone = 0; _copyTotal = 0;
            var task = plan.Kind == CharacterKind.Vrm
                ? Task.Run(() => CharacterLibrary.CopyFiles(plan.SourceDir, plan.Files, plan.DestinationDir, (d, t) => { _copyDone = d; _copyTotal = t; }))
                : Task.Run(() => CharacterLibrary.CopyDirectory(plan.SourceDir, plan.DestinationDir, (d, t) => { _copyDone = d; _copyTotal = t; }));
            int lastDone = -1, lastTotal = -1;
            while (!task.IsCompleted)
            {
                int d = _copyDone, t = _copyTotal;
                if (d != lastDone || t != lastTotal) { lastDone = d; lastTotal = t; progress?.Invoke(d, t); }
                yield return null;
            }
            // 완료 직전의 갱신은 폴링이 놓칠 수 있다 — 마지막 값을 한 번 더 흘려 보낸다.
            if (_copyDone != lastDone || _copyTotal != lastTotal) progress?.Invoke(_copyDone, _copyTotal);

            if (task.IsFaulted)
            {
                // 반쯤 복사된 폴더는 다음 Scan에서 깨진 캐릭터로 보인다 — 반드시 지운다.
                CharacterLibrary.DeleteQuietly(plan.DestinationDir);
                IsLoading = false;
                var msg = task.Exception != null ? task.Exception.GetBaseException().Message : Loc.T("까닭을 알 수 없어요");
                done?.Invoke(ImportResult.Fail(CharacterLibrary.CopyFailedMessage(msg)));
                yield break;
            }
            var r = Library.FinishImport(plan);
            IsLoading = false;
            done?.Invoke(r);
        }

        /// <summary>로드에 성공한 next를 현재 캐릭터로 채택 — 이전 캐릭터 파괴·미사용 에셋 회수 → currentId 저장(바뀌었을 때만) → 진단 로그 → 메시 표시 → CharacterChanged 발행.
        /// 동기·코루틴 교체 양쪽의 합류점이라 순서 계약(ShowMeshes가 발행보다 앞)을 여기서 지킨다.</summary>
        void Adopt(LoadedCharacter next)
        {
            var prev = Current;
            if (prev != null)
            {
                // Dispose가 Driver.Unbind()를 부르고 Unbind가 StopAll까지 하므로 여기서 따로 멈추지 않는다.
                prev.Dispose();
                // 텍스처(8192²)·마스크 RT는 교체 1회당 여기서만 회수한다(스펙 §4.2).
                Resources.UnloadUnusedAssets();
            }
            Current = next;
            SettingsService.EnsureInitialized();
            // 부팅 Adopt는 대개 저장된 id를 그대로 다시 싣는다 — 같은 값이면 settings.json을 건드리지 않는다
            // (매 기동 쓰기는 디스크 낭비이자, 저장 실패 시 멀쩡한 파일을 망칠 수 있는 창이다).
            var settings = SettingsService.Current;
            if (!string.Equals(settings.characters.currentId, next.Id, StringComparison.Ordinal))
            {
                settings.characters.currentId = next.Id;
                // 첫 채택(prev 없음)은 부팅 자동 기록 — SaveAuto는 settings.json을 못 읽은 세션이면 건너뛴다(실파일을 기본값으로 덮지 않게, D22).
                // 교체(prev 있음)는 사용자가 고른 것이라 명시적 저장.
                bool saved = prev == null ? SettingsService.SaveAuto() : SettingsService.Save();
                if (!saved && !SettingsService.LoadedFromFallback)
                    Debug.LogWarning("[CharacterHost] 설정 저장 실패 — 다음 변경 시 재시도");
            }
            LogAdopt(next);
            // 메시를 여기서 켠다 — 로더가 아니라(2026-08-20 회귀 수정, LoadedCharacter.ShowMeshes 주석 참조).
            // CharacterChanged 바로 앞: 바운즈 계산이 꺼진 렌더러를 건너뛰므로 순서를 뒤집으면
            // 그 프레임의 위치·배율이 빈 바운즈로 계산된다. 발행이 던져도(RaiseIsolated가 삼킨다)
            // 이미 켜져 있으므로 캐릭터가 영영 안 보이는 일은 없다.
            next.ShowMeshes();
            PerfProbe.MarkCharacterLoad("adopt");
            if (!_startupShownMarked)
            {
                _startupShownMarked = true;
                PerfProbe.Startup.Mark("character_shown", Time.realtimeSinceStartupAsDouble * 1000.0);
            }
            RaiseCharacterChanged(next);
        }

        // 요약에 남길 진단 — 배선이 실제로 붙었는지 한눈에 보이는 줄만 고른다.
        static readonly string[] SummaryKeys = { "시선 파라미터", "립싱크", "호흡 파라미터", "BaseScale", "텍스처" };   // loc-ignore — 진단 문구(한국어) 매칭 토큰

        /// <summary>진단 전량은 Verbose(디버그 탭), 콘솔에는 핵심 배선 1줄 요약 — 평상시 로그 소음을 줄인다.</summary>
        static void LogAdopt(LoadedCharacter next)
        {
            foreach (var d in next.Diagnostics) DebugLog.Verbose($"[CharacterHost:{next.Id}] {d}");
            var picked = new System.Collections.Generic.List<string>();
            foreach (var d in next.Diagnostics)
                foreach (var k in SummaryKeys)
                    if (d.Contains(k)) { picked.Add(d); break; }
            Debug.Log($"[CharacterHost:{next.Id}] " + (picked.Count > 0 ? string.Join("; ", picked) : "진단 없음"));
            // 매니페스트/임포트 단계 경고는 디버그 여부와 무관하게 항상 알린다 — 손상 복구·깨진 참조 재생성 등
            // 조용히 넘기면 안 되는 사실이라서다(스펙 §6.2).
            if (next.Entry != null && next.Entry.Warnings.Count > 0)
                Debug.LogWarning($"[CharacterHost:{next.Id}] " + string.Join(" | ", next.Entry.Warnings));
        }

        /// <summary>새 캐릭터 발행 — RaiseIsolated를 거친다(스펙 §6.4).</summary>
        void RaiseCharacterChanged(LoadedCharacter next) => RaiseIsolated(CharacterChanged, next);

        /// <summary>핸들러를 하나씩 격리 호출 — 한 소비자가 던져도 나머지는 계속된다(스펙 §6.4). 모든 이벤트 발행은 이것을 거친다.</summary>
        static void RaiseIsolated<T>(Action<T> handlers, T arg)
        {
            if (handlers == null) return;
            var list = handlers.GetInvocationList();
            for (int i = 0; i < list.Length; i++)
            {
                try { ((Action<T>)list[i])(arg); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        /// <summary>종료·테스트 정리 — 진행 중 교체 중단 + 현재 캐릭터 파괴.</summary>
        public void Shutdown()
        {
            StopAllCoroutines();
            IsLoading = false;
            Current?.Dispose();
            Current = null;
        }

        // 코루틴이 비활성화로 중단되면 finally 없이 멈추므로 잠금을 여기서 푼다(재활성 후 교체 가능).
        void OnDisable() => IsLoading = false;

        /// <summary>GameManager GO 파괴(앱 종료) 시 현재 캐릭터까지 함께 정리한다.</summary>
        void OnDestroy() => Shutdown();
    }
}

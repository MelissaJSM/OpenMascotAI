// ──────────────────────────────────────────────────────────────────────────────
// Characters/Vrm/Motion/VrmMotionSet.cs
// VRM 캐릭터 1개의 모션 클립 카탈로그 — 매니페스트 .vrma + 앱 동봉 기본 세트(감정별 대기·부위별 터치·감정 반응)를 로드·소유하고
// 합집합 선택 규칙(PickUnion/PickSensitiveUnion)을 제공한다. VrmCharacterLoader.RebuildMotionSetRoutine이 만들어 LoadedCharacter.VrmMotions에 두고,
// EmotialController가 골라 VrmDriver.PlayMotion에 넘긴다. 로드는 코루틴(클립 1개 = 1프레임)이며 메인 스레드 전용.
// 매핑 창의 체크·프리셋 변경은 SyncManifestClips로 매니페스트(폴더) 클립만 증감한다(기본 세트 유지, P30).
// EN: Per-character VRMA clip catalog: loads/owns manifest clips plus the bundled default set (idle/touch/react buckets)
//     and implements the union pick rules. Built frame-sliced by VrmCharacterLoader; consumed by EmotialController.
//     Checklist edits only add/remove manifest clips via SyncManifestClips (the default set is kept).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace OpenMascotAI.Characters.Vrm.Motion
{
    /// <summary>
    /// 캐릭터 1개의 모션 세트: 매니페스트가 가리키는 폴더 .vrma(rel → 클립) + 앱 동봉 기본 세트. 소유·폐기 책임 포함.
    /// 기본 세트는 감정별 대기(idle/&lt;감정&gt;)·부위별 터치(touch/&lt;부위&gt;)·감정 전환 반응(react/&lt;감정&gt;)으로 나뉜다(스펙 §2).
    /// DefaultIdle/DefaultTouch는 분류와 무관한 전체 평탄 목록 — 최종 폴백이자 기존 호출부 호환용이다.
    /// </summary>
    public sealed class VrmMotionSet : IDisposable
    {
        /// <summary>매니페스트 상대 경로 → 로드된 클립(캐릭터 폴더의 .vrma).</summary>
        public readonly Dictionary<string, IVrmMotionClip> Clips = new Dictionary<string, IVrmMotionClip>(StringComparer.Ordinal);
        /// <summary>기본 세트 idle 전체 평탄 목록(감정 무관 폴백).</summary>
        public readonly List<IVrmMotionClip> DefaultIdle = new List<IVrmMotionClip>();
        /// <summary>기본 세트 touch 전체 평탄 목록(부위 무관 폴백).</summary>
        public readonly List<IVrmMotionClip> DefaultTouch = new List<IVrmMotionClip>();
        /// <summary>기본 세트 idle을 감정 버킷(DefaultVrmaScan.Moods)별로.</summary>
        public readonly Dictionary<string, List<IVrmMotionClip>> DefaultIdleByMood = new Dictionary<string, List<IVrmMotionClip>>(StringComparer.Ordinal);
        /// <summary>기본 세트 touch를 부위 버킷(DefaultVrmaScan.Parts)별로.</summary>
        public readonly Dictionary<string, List<IVrmMotionClip>> DefaultTouchByPart = new Dictionary<string, List<IVrmMotionClip>>(StringComparer.Ordinal);
        /// <summary>기본 세트 react(감정 전환 반응)를 감정 버킷별로. 평탄 폴백은 없다.</summary>
        public readonly Dictionary<string, List<IVrmMotionClip>> DefaultReactByMood = new Dictionary<string, List<IVrmMotionClip>>(StringComparer.Ordinal);
        /// <summary>내장 클립 → 키(스펙 2026-09-09 모션 체크리스트 §3-1). 매니페스트 builtinDisabled와 대조한다.</summary>
        public readonly Dictionary<IVrmMotionClip, string> DefaultKeys = new Dictionary<IVrmMotionClip, string>();
        /// <summary>DefaultKeys의 역방향 — 내장 키 → 클립(체크리스트 UI·프리셋용).</summary>
        public readonly Dictionary<string, IVrmMotionClip> DefaultByKey = new Dictionary<string, IVrmMotionClip>(StringComparer.Ordinal);
        readonly List<IDisposable> _owned = new List<IDisposable>();   // 이 세트가 만든 클립 전부 — Dispose가 회수(증분으로 뺀 클립은 그때 바로 폐기·제거)
        bool _disposed;
        bool _defaultsComplete;   // LoadRoutine이 기본 세트까지 끝까지 돌았는가 — DefaultsComplete

        /// <summary>LoadRoutine이 기본 세트까지 끝까지 실었고 아직 폐기되지 않았는가 — 증분 재빌드(SyncManifestClips)의 전제.
        /// 로드가 도중에 중단·예외로 끝난 세트는 기본 세트가 비어 있을 수 있어 VrmCharacterLoader.RebuildMotionSet이 전체 재로드로 간다.</summary>
        public bool DefaultsComplete => _defaultsComplete && !_disposed;

        /// <summary>
        /// 매니페스트(폴더) 클립만 wanted에 맞춘다(P30) — 빠진 rel의 클립은 목록에서 빼고 폐기하고, 새 rel은 load로 싣고,
        /// 이미 실린 클립과 기본 세트는 그대로 둔다. 매핑 창의 체크·프리셋 변경마다 기본 52클립까지 다시 읽던 한 프레임 멈춤
        /// (에디터 실측 576~608ms)을 없앤다. 내장(기본 세트) 체크는 재생 시점 필터(builtinDisabled)라 여기서 할 일이 없다.
        /// 반환: 뺀 클립(이미 폐기됨) — 호출자는 재생 큐에 남아 있으면 정지한다. load가 클립 없이 오류를 주면 diagnostics에 남긴다.
        /// 새로 실은 클립도 이 세트가 소유한다(Dispose가 회수). 메인 스레드 전용.
        /// </summary>
        public List<IVrmMotionClip> SyncManifestClips(IEnumerable<string> wanted, Func<string, (IVrmMotionClip clip, string error)> load, List<string> diagnostics)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var order = new List<string>();
            var want = new HashSet<string>(StringComparer.Ordinal);
            if (wanted != null)
                foreach (var rel in wanted)
                    if (!string.IsNullOrEmpty(rel) && want.Add(rel)) order.Add(rel);

            var removed = new List<IVrmMotionClip>();
            foreach (var kv in new List<KeyValuePair<string, IVrmMotionClip>>(Clips))
            {
                if (want.Contains(kv.Key)) continue;
                Clips.Remove(kv.Key);
                removed.Add(kv.Value);
                if (kv.Value is IDisposable owned) { owned.Dispose(); _owned.Remove(owned); }
            }

            int added = 0;
            if (load != null)
                foreach (var rel in order)
                {
                    if (Clips.ContainsKey(rel)) continue;
                    var (clip, error) = load(rel);
                    if (clip == null) { if (!string.IsNullOrEmpty(error)) diagnostics?.Add(error); continue; }
                    Clips[rel] = clip; added++;
                    if (clip is IDisposable owned) _owned.Add(owned);
                }
            diagnostics?.Add($"VRMA 폴더 {Clips.Count}(+{added} -{removed.Count})·기본 세트 유지·로드 {sw.ElapsedMilliseconds}ms");
            return removed;
        }

        /// <summary>SyncManifestClips의 실제 로더판 — characterDir의 .vrma를 VrmaClip.LoadSync로 holder 아래에 싣는다(LoadRoutine과 같은 진단 문구).</summary>
        public List<IVrmMotionClip> SyncManifestClips(string characterDir, IEnumerable<string> relFiles, Transform holder, List<string> diagnostics)
            => SyncManifestClips(relFiles, rel =>
            {
                var path = Path.Combine(characterDir ?? "", rel);
                if (!File.Exists(path)) return (null, "모션 파일 없음: " + rel);
                var clip = VrmaClip.LoadSync(path, holder, out var err);
                return (clip, err);
            }, diagnostics);

        /// <summary>이미 폐기됐는가 — 프레임 분산 로드(LoadRoutine)가 중단을 판정하는 근거.</summary>
        public bool IsDisposed => _disposed;

        /// <summary>
        /// clip이 이 세트의 살아 있는 클립인가 — 매니페스트(폴더) 클립 또는 기본 세트 클립이고, 세트가 폐기되지 않았다.
        /// 증분 재빌드(SyncManifestClips)가 뺀 클립은 이미 폐기돼 false — 붙잡아 둔 클립(로딩 루프 등)을 다시 재생하기 전에 묻는다(K4 후속).
        /// </summary>
        public bool Contains(IVrmMotionClip clip)
        {
            if (clip == null || _disposed) return false;
            if (DefaultKeys.ContainsKey(clip)) return true;
            foreach (var kv in Clips)
                if (ReferenceEquals(kv.Value, clip)) return true;
            return false;
        }

        /// <summary>
        /// 선택 규칙(스펙 §4.6 + §3): 목록 중 로드된 것 → 없으면 기본 세트 → 없으면 null. rand(count) = 0..count-1.
        /// exclude가 후보에 있고 후보가 2개 이상이면 제외한다(직전 클립 반복 방지 — 스펙 §6).
        /// </summary>
        public IVrmMotionClip Pick(string[] files, List<IVrmMotionClip> defaults, Func<int> randIndex, IVrmMotionClip exclude = null)
        {
            var candidates = new List<IVrmMotionClip>();
            if (files != null) foreach (var f in files) if (!string.IsNullOrEmpty(f) && Clips.TryGetValue(f, out var c)) candidates.Add(c);
            if (candidates.Count == 0 && defaults != null) candidates.AddRange(defaults);
            if (candidates.Count == 0) return null;
            if (exclude != null && candidates.Count > 1) candidates.Remove(exclude);
            if (candidates.Count == 0) return null;
            int i = randIndex != null ? randIndex() : 0;
            if (i < 0 || i >= candidates.Count) i = ((i % candidates.Count) + candidates.Count) % candidates.Count;
            return candidates[i];
        }

        /// <summary>
        /// 클립을 매니페스트 목록에서 골랐을 때 <see cref="PickUnion"/>이 돌려주는 출처.
        /// 버킷 이름과 절대 겹치지 않게 폴더 어휘(DefaultVrmaScan.Parts/Moods) 밖의 값을 쓴다.
        /// </summary>
        public const string SourceManifest = "(manifest)";
        /// <summary>버킷을 하나도 못 찾아 평탄 폴백 목록에서 골랐을 때의 출처.</summary>
        public const string SourceFlat = "(flat)";

        /// <summary>
        /// 합집합 픽(스펙 2026-09-09 모션 체크리스트 §4-2): 목록의 로드된 클립 ∪ 요청 버킷의 켜진 내장 클립을 한 풀로 섞는다.
        /// 풀이 비면 폴백 버킷의 켜진 내장 → 평탄 목록의 켜진 내장으로 흘러간다 — 체크가 남아 있는 한 항상 무언가 재생된다.
        /// 전부 비면 null(재생 없음).
        ///
        /// source는 "실제로 어느 단계에서 골랐는가"다. 요청한 bucket이 아니라 <b>고른 곳</b>을 돌려준다는 게
        /// 핵심이다 — 저작 규약(왼쪽 기준 저작인가)은 폴더에 붙어 있지 요청에 붙어 있지 않기 때문이다.
        /// touch/arm·touch/leg만 왼쪽 기준으로 저작돼 있고 그 밖(head·body·general·평탄 목록·매니페스트
        /// 목록)은 그렇지 않으므로, 오른쪽 접촉의 미러링 여부는 이 값으로만 판단해야 한다
        /// (VrmBoneGroups.ShouldMirrorTouch). arm 버킷이 비어 general로 흘러간 순간
        /// 요청 기준으로 뒤집으면 반대쪽 팔이 움직인다. 못 고르면 source는 null.
        ///
        /// 1순위 풀은 매니페스트와 내장이 섞여 있으므로 source는 고른 클립이 매니페스트 것이냐로 갈린다
        /// (SourceManifest ↔ 버킷 이름) — 매니페스트 .vrma는 왼쪽 기준 저작을 약속하지 않으니 반전 대상이 아니다.
        /// </summary>
        public IVrmMotionClip PickUnion(string[] files, Dictionary<string, List<IVrmMotionClip>> byBucket, string bucket, string fallbackBucket,
                                        List<IVrmMotionClip> flatDefaults, string[] builtinDisabled, Func<int> randIndex, IVrmMotionClip exclude, out string source)
        {
            var manifest = new List<IVrmMotionClip>();
            if (files != null) foreach (var f in files) if (!string.IsNullOrEmpty(f) && Clips.TryGetValue(f, out var c)) manifest.Add(c);
            var pool = new List<IVrmMotionClip>(manifest);
            if (byBucket != null && !string.IsNullOrEmpty(bucket) && byBucket.TryGetValue(bucket, out var bp)) AddEnabled(pool, bp, builtinDisabled);
            if (pool.Count > 0)
            {
                var picked = Pick(null, pool, randIndex, exclude);
                if (picked != null) { source = manifest.Contains(picked) ? SourceManifest : bucket; return picked; }
            }
            if (byBucket != null && !string.IsNullOrEmpty(fallbackBucket) && byBucket.TryGetValue(fallbackBucket, out var fb))
            {
                var fp = new List<IVrmMotionClip>(); AddEnabled(fp, fb, builtinDisabled);
                var picked = Pick(null, fp, randIndex, exclude);
                if (picked != null) { source = fallbackBucket; return picked; }
            }
            if (flatDefaults != null)
            {
                var flat = new List<IVrmMotionClip>(); AddEnabled(flat, flatDefaults, builtinDisabled);
                var picked = Pick(null, flat, randIndex, exclude);
                if (picked != null) { source = SourceFlat; return picked; }
            }
            source = null; return null;
        }

        /// <summary>민감 부위 합집합 픽(스펙 §4-2): 해당 단계의 켜진 내장 ∪ 그룹 목록의 체크 클립 → 비면 단계 없는 켜진 내장(common) → null.</summary>
        public IVrmMotionClip PickSensitiveUnion(string[] groupFiles, string folder, int stage, string[] builtinDisabled, Func<int> randIndex, IVrmMotionClip exclude)
        {
            var pool = new List<IVrmMotionClip>();
            if (groupFiles != null) foreach (var f in groupFiles) if (!string.IsNullOrEmpty(f) && Clips.TryGetValue(f, out var c)) pool.Add(c);
            var common = new List<IVrmMotionClip>();
            if (!string.IsNullOrEmpty(folder) && DefaultTouchByPart.TryGetValue(folder, out var bucket))
                foreach (var c in bucket)
                {
                    if (!IsEnabled(c, builtinDisabled)) continue;
                    int s = DefaultVrmaScan.StageOfName(c.Name);
                    if (s == stage) pool.Add(c); else if (s < 0) common.Add(c);
                }
            var picked = Pick(null, pool, randIndex, exclude);
            return picked ?? Pick(null, common, randIndex, exclude);
        }

        /// <summary>from 중 체크가 켜진(builtinDisabled에 없는) 클립만 into에 덧붙인다.</summary>
        void AddEnabled(List<IVrmMotionClip> into, List<IVrmMotionClip> from, string[] builtinDisabled)
        { foreach (var c in from) if (IsEnabled(c, builtinDisabled)) into.Add(c); }

        /// <summary>
        /// 폴더 .vrma(매니페스트 idle/touch/그룹 목록의 합집합)와 기본 세트를 동기 로드. 실패는 diagnostics에.
        /// LoadRoutine을 그 자리에서 끝까지 돌리는 것뿐이라 결과 상태는 프레임 분산판과 완전히 같다
        /// (에디터 테스트·비플레이 모드·설정 재빌드 경로 — Vrm10.LoadPathAsync의 ImmediateCaller와 같은 규약).
        /// </summary>
        public void Load(string characterDir, IEnumerable<string> relFiles, string packRoot, Transform holder, List<string> diagnostics)
        {
            var e = LoadRoutine(characterDir, relFiles, packRoot, holder, diagnostics);
            while (e.MoveNext()) { }
        }

        /// <summary>
        /// Load의 프레임 분산판 — 클립 1개를 로드할 때마다 yield한다.
        ///
        /// 슬라이스가 왜 1개인가: 클립 1개가 ~15ms(UniVRM glTF 파싱 + Humanoid 계층 생성)로 이미 60Hz 프레임
        /// 예산(16.7ms)에 맞먹고, UniVRM 임포터가 원자적이라 그보다 잘게 쪼갤 수단이 없다. 즉 1개가 가능한
        /// 최소 슬라이스이며 2개씩 묶으면 최악 프레임이 곧바로 두 배가 된다. 목표는 총 시간 단축이 아니라
        /// 프레임 끊김 제거이므로 1개로 고정한다(카탈로그가 커져도 최악 프레임은 그대로, 프레임 수만 는다).
        ///
        /// 로드 순서는 급한 순: 매니페스트 목록(사용자가 지정 — PickUnion의 매니페스트 후보) → touch(찌르면 그 즉시 필요)
        /// → idle(대기 타이머라 수 초 뒤) → react(감정 전환이라 응답이 와야 하므로 한참 뒤).
        ///
        /// diagnostics의 "로드 N ms"는 프레임 사이 대기를 뺀 실작업 시간이다 — 동기 시절 값과 그대로 비교된다.
        /// </summary>
        public IEnumerator LoadRoutine(string characterDir, IEnumerable<string> relFiles, string packRoot, Transform holder, List<string> diagnostics)
        {
            var sw = new System.Diagnostics.Stopwatch();
            bool holderExpected = holder != null;
            if (Aborted(holderExpected, holder, diagnostics)) yield break;
            sw.Start();
            foreach (var rel in relFiles)
            {
                if (string.IsNullOrEmpty(rel) || Clips.ContainsKey(rel)) continue;
                var path = Path.Combine(characterDir, rel);
                if (!File.Exists(path)) { diagnostics?.Add("모션 파일 없음: " + rel); continue; }
                var clip = VrmaClip.LoadSync(path, holder, out var err);
                if (clip == null) { diagnostics?.Add(err); continue; }
                Clips[rel] = clip; _owned.Add(clip);
                sw.Stop(); yield return null; sw.Start();
                if (Aborted(holderExpected, holder, diagnostics)) yield break;
            }
            foreach (var step in new[]
                     {
                         (dir: CharacterPaths.DefaultVrmaTouchDir(packRoot), buckets: DefaultVrmaScan.Parts, fallback: "general", into: DefaultTouchByPart, flat: DefaultTouch),
                         (dir: CharacterPaths.DefaultVrmaIdleDir(packRoot),  buckets: DefaultVrmaScan.Moods, fallback: "neutral", into: DefaultIdleByMood,  flat: DefaultIdle),
                         (dir: CharacterPaths.DefaultVrmaReactDir(packRoot), buckets: DefaultVrmaScan.Moods, fallback: "neutral", into: DefaultReactByMood, flat: (List<IVrmMotionClip>)null),
                     })
            {
                // 중첩 코루틴을 직접 돌린다 — Unity 스케줄러 밖(동기 Load·에디터 테스트)에서도 같은 코드가 돌아야 한다.
                var inner = LoadBucketsRoutine(step.dir, step.buckets, step.fallback, step.into, step.flat, holder, diagnostics, sw, holderExpected,
                                               CharacterPaths.DefaultVrmaRoot(packRoot));
                while (inner.MoveNext()) yield return inner.Current;
                if (Aborted(holderExpected, holder, diagnostics)) yield break;
            }
            sw.Stop();
            // 버킷별 내역까지 적는 이유: 총합만으로는 "폴더 이름을 잘못 써서 통째로 빈 버킷"이 보이지 않는다.
            // 그 증상은 앱에서 "특정 감정/부위에서만 모션이 안 나온다"로 나타나 원인을 짚기 어려운데,
            // 여기서 해당 버킷이 0으로 찍히면 즉시 드러난다. 소요 시간은 카탈로그를 더 키울 때의 판단 근거다.
            diagnostics?.Add($"VRMA 폴더 {Clips.Count}·기본 idle {DefaultIdle.Count}({Breakdown(DefaultIdleByMood, DefaultVrmaScan.Moods)})" +
                             $"·기본 touch {DefaultTouch.Count}({Breakdown(DefaultTouchByPart, DefaultVrmaScan.Parts)})" +
                             $"·기본 react {CountAll(DefaultReactByMood)}({Breakdown(DefaultReactByMood, DefaultVrmaScan.Moods)})" +
                             $"·로드 {sw.ElapsedMilliseconds}ms");
            _defaultsComplete = true;   // 기본 세트까지 끝 — 이후 체크 변경은 SyncManifestClips로 증분
        }

        /// <summary>버킷 사전의 클립 총수(진단 문구용).</summary>
        static int CountAll(Dictionary<string, List<IVrmMotionClip>> byBucket)
        {
            int n = 0;
            foreach (var kv in byBucket) n += kv.Value.Count;
            return n;
        }

        /// <summary>
        /// 선언된 버킷 순서대로 "이름 개수"를 이어 붙인다. 비어 있는 버킷도 0으로 반드시 찍는다 —
        /// 없는 줄이 아니라 0이라는 줄이 있어야 "폴더가 비었다/이름이 틀렸다"를 진단할 수 있다.
        /// 선언 목록 밖의 키는 Scan이 만들지 않지만, 혹시 생기면 뒤에 덧붙여 조용히 사라지지 않게 한다.
        /// </summary>
        static string Breakdown(Dictionary<string, List<IVrmMotionClip>> byBucket, string[] buckets)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var b in buckets)
            {
                if (sb.Length > 0) sb.Append('/');
                sb.Append(b).Append(' ').Append(byBucket.TryGetValue(b, out var list) ? list.Count : 0);
            }
            foreach (var kv in byBucket)
            {
                if (Array.IndexOf(buckets, kv.Key) >= 0) continue;
                sb.Append('/').Append(kv.Key).Append(' ').Append(kv.Value.Count);
            }
            return sb.ToString();
        }

        /// <summary>
        /// 폴더 스캔은 개별 클립 로드 실패와 동일하게 비치명적으로 다룬다: 권한 문제·부분 설치·손상된 압축 해제로
        /// 디렉터리 열거가 예외를 던져도 diagnostics에 남기고 그 버킷만 비운 채 캐릭터 로드는 계속한다.
        /// 기본 모션 세트는 있으면 좋은 보조 자산이지 캐릭터 로드의 필수 전제가 아니므로, 시끄럽게 실패시켜
        /// 캐릭터 전체를 못 띄우게 하기보다 진단 패널에 남기고 살려두는 쪽이 사용자에게 낫다.
        /// </summary>
        IEnumerator LoadBucketsRoutine(string dir, string[] buckets, string fallbackBucket,
                                       Dictionary<string, List<IVrmMotionClip>> into, List<IVrmMotionClip> flat,
                                       Transform holder, List<string> diagnostics,
                                       System.Diagnostics.Stopwatch sw, bool holderExpected, string keyRoot)
        {
            List<DefaultVrmaScan.Found> found;
            try
            {
                found = DefaultVrmaScan.Scan(dir, buckets, fallbackBucket, diagnostics, keyRoot);
            }
            catch (Exception ex)
            {
                diagnostics?.Add("기본 모션 폴더를 읽지 못함: " + dir + " — " + ex.Message);
                yield break;
            }

            foreach (var f in found)
            {
                var clip = VrmaClip.LoadSync(f.Path, holder, out var err);
                if (clip == null) { diagnostics?.Add(err); continue; }
                if (!into.TryGetValue(f.Bucket, out var list)) into[f.Bucket] = list = new List<IVrmMotionClip>();
                list.Add(clip);
                flat?.Add(clip);
                DefaultKeys[clip] = f.Key;
                DefaultByKey[f.Key] = clip;
                _owned.Add(clip);
                sw.Stop(); yield return null; sw.Start();
                if (Aborted(holderExpected, holder, diagnostics)) yield break;
            }
        }

        /// <summary>
        /// 프레임을 넘기는 사이에 캐릭터가 교체·폐기될 수 있다(설정창에서 연속 전환, 로드 실패 정리). 그 경우
        /// 남은 로드를 버린다 — 폐기된 세트를 뒤늦게 채우거나(그 클립은 아무도 Dispose하지 않아 곧 누수),
        /// 파괴된 홀더 Transform에 인스턴스를 붙이는 일을 여기서 끊는다.
        /// 홀더만 사라지고 세트는 아직 살아 있으면 스스로 Dispose해 이미 만든 클립까지 회수한다.
        /// 판정은 yield 직후에만 한다 — 코루틴은 메인 스레드라 한 슬라이스 안에서는 끼어들 수 없다.
        /// </summary>
        bool Aborted(bool holderExpected, Transform holder, List<string> diagnostics)
        {
            if (!_disposed && (!holderExpected || holder != null)) return false;
            if (!_disposed) { diagnostics?.Add("모션 로드 중단: 클립 홀더가 파괴됨"); Dispose(); }
            return true;
        }

        /// <summary>내장 클립이 켜져 있는가(builtinDisabled에 키가 없음). 매니페스트 클립(키 없음)은 항상 true.</summary>
        public bool IsEnabled(IVrmMotionClip clip, string[] builtinDisabled)
            => clip != null && (!DefaultKeys.TryGetValue(clip, out var key) || builtinDisabled == null || Array.IndexOf(builtinDisabled, key) < 0);

        /// <summary>소유한 클립을 전부 파괴하고 모든 목록을 비운다. 진행 중인 LoadRoutine은 다음 yield에서 스스로 중단한다(Aborted).</summary>
        public void Dispose()
        {
            _disposed = true;
            _defaultsComplete = false;
            foreach (var c in _owned) c.Dispose();
            _owned.Clear(); Clips.Clear(); DefaultIdle.Clear(); DefaultTouch.Clear();
            DefaultIdleByMood.Clear(); DefaultTouchByPart.Clear(); DefaultReactByMood.Clear();
            DefaultKeys.Clear(); DefaultByKey.Clear();
        }
    }
}

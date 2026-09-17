// ──────────────────────────────────────────────────────────────────────────────
// Editor/Vrma/VrmaBuilder.cs
// 절차적 VRMA 클립 저작기 — 키프레임(VrmaPose)을 VrmaCurve 스플라인으로 잇고 본별 지연·노이즈를 얹어
// 임의 시각의 포즈를 샘플한다. DefaultMotionCatalog의 Build* 함수가 만들고, VrmaExporter.Write가 프레임마다
// SampleAt으로 베이크하며, MaxAngularSpeedDegPerSec는 스프링본 안전 게이트(GenerateAll 경고·테스트)에 쓰인다.
// EN: Procedural VRMA clip author — joins VrmaPose keyframes with VrmaCurve splines, adds per-bone lag and
//     noise, and samples a pose at any time. Built by DefaultMotionCatalog, baked by VrmaExporter.Write;
//     MaxAngularSpeedDegPerSec is the spring-bone safety gate. Pure C#, no Unity assets.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using UnityEngine;

namespace OpenMascotAI.Vrma
{
    /// <summary>
    /// 절차적 클립 저작기. 키프레임을 스플라인으로 잇고, 본별 지연(팔로우스루)과 미세 노이즈를 얹는다.
    /// Unity 씬·에셋에 의존하지 않는다 — 내보내기는 VrmaExporter의 몫이라 여기는 전부 테스트 가능하다.
    ///
    /// 길이 규약: Length = 저작 길이 + 최대 지연. 마지막 안식 자세 키가 여분 구간 동안 유지되므로
    /// 지연된 본도 t=Length에서 안식 자세가 된다(스펙 §4.3 계약). 노이즈도 양 끝에서 0이 되는 엔벨로프를 쓴다.
    ///
    /// 성능: SampleAt은 익스포트(60fps × 클립 길이)와 각속도 검사에서 수천 번 불린다. 그래서 키가
    /// 확정된 뒤 본 목록과 축별 값 배열을 한 번만 만들어 캐시하고(<see cref="EnsureCache"/>), 샘플마다
    /// 리스트·해시셋을 새로 만들지 않는다. 캐시는 <see cref="Key"/>가 호출되면 무효화된다.
    /// </summary>
    public sealed class VrmaBuilder
    {
        /// <summary>이 값을 넘는 각속도는 스프링본을 튀게 한다(스펙 §9). 카탈로그 전 클립이 테스트로 검사받는다.</summary>
        public const float SpringBoneSafeDegPerSec = 420f;

        /// <summary>클립 이름(카탈로그 파일명과 같다). 예외 메시지에만 쓴다.</summary>
        public string Name { get; }
        /// <summary>베이크 프레임률. 익스포터의 프레임 시각과 각속도 검사의 스텝(1/Fps)이 여기서 나온다.</summary>
        public int Fps { get; }
        /// <summary>저작 길이(마지막 키 시각). 지연 여분은 포함하지 않는다.</summary>
        public float AuthoredLength { get; }
        /// <summary>실제 클립 길이 = 저작 길이 + 최대 지연.</summary>
        public float Length => AuthoredLength + _maxLag;
        /// <summary>
        /// 베이크할 프레임 수. 반올림이 아니라 올림이라, 마지막 프레임 시각은 결코 Length보다
        /// 이르지 않는다 — 반올림이면 최대 0.5/Fps만큼 못 미쳐 마지막 베이크 프레임에 잔여 각도가
        /// 남고(끝 기울기 × 0.5/Fps), 루프 클립에서 이음매로 보인다. Length를 살짝 넘겨 샘플하는 건
        /// 안전하다: VrmaCurve는 끝값으로 클램프하고 노이즈 엔벨로프는 Clamp01로 0이 된다.
        /// 1e-4 여유는 2.0초처럼 딱 떨어지는 길이가 부동소수 오차로 한 프레임 더 늘지 않게 한다.
        /// </summary>
        public int FrameCount => Mathf.CeilToInt(Length * Fps - 1e-4f) + 1;

        readonly List<float> _times = new List<float>();        // 키 시각(오름차순), _poses와 같은 인덱스
        readonly List<VrmaPose> _poses = new List<VrmaPose>();  // 키 포즈 사본(Key에서 Clone)
        readonly Dictionary<HumanBodyBones, float> _lag = new Dictionary<HumanBodyBones, float>();  // 본별 지연(초)
        float _maxLag;      // _lag 최대값 — Length에 더해지는 여분 구간
        float _noiseAmp;    // 노이즈 진폭(도), 0이면 노이즈 없음
        float _noiseFreq;   // 노이즈 격자 주파수(VrmaCurve.Noise의 freq)
        int _noiseSeed;     // 노이즈 시드 — 본마다 +3씩 어긋나게 쓴다

        // --- 샘플링 캐시(키가 바뀌면 무효화) ---
        List<HumanBodyBones> _bones;                        // 어느 키에든 등장한 본, 최초 등장 순서
        Dictionary<HumanBodyBones, float[][]> _channels;    // 본 → [축 0..2][키 인덱스]
        float[] _hipsX, _hipsZ;

        /// <summary>이름·저작 길이(초)·프레임률로 빈 저작기를 만든다. 키는 <see cref="Key"/>로 채운다.</summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// fps가 0 이하이거나 length가 음수이면 던진다. fps &lt;= 0이면 FrameCount가 1이 되어
        /// MaxAngularSpeedDegPerSec의 루프가 한 번도 돌지 않고 0f를 반환한다 — 안전 게이트가
        /// 조용히 꺼진 채 통과하므로, Key의 검증과 같은 기준으로 여기서 막는다.
        /// </exception>
        public VrmaBuilder(string name, float length, int fps = 60)
        {
            if (fps <= 0)
                throw new ArgumentOutOfRangeException(nameof(fps), fps,
                    $"VrmaBuilder('{name}'): fps는 양수여야 한다 — 0 이하면 각속도 안전 검사가 무력화된다.");
            if (length < 0f)
                throw new ArgumentOutOfRangeException(nameof(length), length,
                    $"VrmaBuilder('{name}'): 저작 길이는 음수일 수 없다.");
            Name = name;
            AuthoredLength = length;
            Fps = fps;
        }

        /// <summary>
        /// 키 추가. 시각 오름차순으로 호출할 것. edit은 안식 자세 사본을 받아 수정한다.
        /// 동일 시각 키(스텝 홀드)는 허용한다 — VrmaCurve가 근접 키를 흡수한다.
        /// </summary>
        /// <exception cref="ArgumentException">
        /// time이 직전 키보다 이르면 던진다. VrmaCurve.Sample은 시간 오름차순을 전제하므로,
        /// 순서가 어긋난 키는 예외 없이 두면 조용히 틀린 클립(구간 탐색이 어긋난 보간)을 만든다.
        /// 저작 도구에서는 즉시 실패가 낫다.
        /// time이 AuthoredLength를 넘어도 던진다 — 클립은 Length에서 끝나므로 그 뒤의 키는
        /// 아무도 보지 못하고, 잘려나간 지점이 안식 자세가 아니면 클립 끝에서 자세가 튄다.
        /// </exception>
        public VrmaBuilder Key(float time, Action<VrmaPose> edit)
        {
            if (edit == null) throw new ArgumentNullException(nameof(edit));
            if (_times.Count > 0 && time < _times[_times.Count - 1])
                throw new ArgumentException(
                    $"VrmaBuilder('{Name}').Key: 키 시각은 오름차순이어야 한다 " +
                    $"(직전 {_times[_times.Count - 1]}초 뒤에 {time}초).", nameof(time));
            if (time > AuthoredLength + 1e-4f)
                throw new ArgumentException(
                    $"VrmaBuilder('{Name}').Key: 키 시각 {time}초가 저작 길이 {AuthoredLength}초를 넘는다 — " +
                    "클립이 잘려 끝에서 안식 자세가 되지 않는다.", nameof(time));

            var pose = VrmaPose.Rest();
            edit(pose);
            _times.Add(time);
            // 사본을 저장한다. edit이 pose 참조를 밖으로 들고 나가 나중에 고쳐도 캐시와 어긋나지
            // 않게 — 키당 한 번뿐인 비용이라, 수천 번 불리는 SampleAt의 불변식을 관례가 아닌 보장으로 만든다.
            _poses.Add(pose.Clone());
            InvalidateCache();
            return this;
        }

        /// <summary>
        /// 본 하나를 seconds만큼 뒤처지게 한다(팔로우스루). 최대 지연이 클립 길이에 더해진다.
        /// 같은 본에 두 번 호출하면 마지막 값이 이기고, 최대 지연도 현재 값들로 다시 계산한다.
        /// </summary>
        /// <exception cref="ArgumentException">
        /// seconds가 음수이면 던진다. 음수 지연은 본을 앞당겨 t=0에서 미래 포즈를 샘플하게 만드는데,
        /// _maxLag는 음수를 반영하지 않으므로 Length가 그만큼 보상해 주지도 않는다. 결과적으로
        /// 클립 시작이 안식 자세가 아니게 되고(스펙 §4.3 위반), 루프 클립에서는 매 회 감김마다
        /// 한 프레임짜리 점프가 된다 — MaxAngularSpeedDegPerSec은 t=Length와 t=0을 비교하지
        /// 않으므로 그 점프를 보지 못한다. 진짜 앞당김(anticipation)을 지원하려면 Length에
        /// |최소지연|까지 더하고 전 샘플을 이동시키는 설계 변경이 필요하다.
        /// </exception>
        public VrmaBuilder Lag(HumanBodyBones bone, float seconds)
        {
            if (seconds < 0f)
                throw new ArgumentException(
                    $"VrmaBuilder('{Name}').Lag: 음수 지연은 클립 시작이 안식 자세가 아니게 만든다 " +
                    $"(t=0에서 {-seconds}초 뒤 포즈를 샘플). 앞당김이 필요하면 키 시각을 앞으로 옮길 것.",
                    nameof(seconds));

            _lag[bone] = seconds;
            _maxLag = 0f;   // 단조 증가 러닝맥스는 값을 낮춰도 줄지 않아 죽은 여분 구간을 남긴다
            foreach (var v in _lag.Values) if (v > _maxLag) _maxLag = v;
            return this;
        }

        /// <summary>모든 본에 미세 노이즈를 얹는다. seed 고정 = 결정적.</summary>
        public VrmaBuilder Noise(float ampDeg, float freq, int seed)
        {
            _noiseAmp = ampDeg;
            _noiseFreq = freq;
            _noiseSeed = seed;
            return this;
        }

        /// <summary>
        /// 시각 t의 포즈. 본별로 t−lag에서 샘플하고 노이즈를 더한다.
        /// 노이즈 값은 지연된 시각 bt에서 뽑지만(지연된 본은 노이즈도 함께 지연되는 게 자연스럽다),
        /// 엔벨로프는 지연되지 않은 t로 계산한다 — 그래야 t=0과 t=Length에서 지연 유무와 무관하게
        /// 노이즈가 정확히 0이 되어 안식 자세 계약이 유지된다.
        /// t가 [0, Length] 밖이면 커브는 끝값으로 클램프되고 엔벨로프도 Clamp01로 0이 된다.
        /// </summary>
        public VrmaPose SampleAt(float t)
        {
            if (_times.Count == 0) return VrmaPose.Rest();
            EnsureCache();

            var result = new VrmaPose();
            // 노이즈 엔벨로프: 반주기 사인(0→1→0). 클립 양 끝에서 정확히 0이라 안식 자세 계약이 지켜진다.
            float env = Length > 1e-6f ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / Length)) : 0f;
            float amp = _noiseAmp * env;

            for (int i = 0; i < _bones.Count; i++)
            {
                var bone = _bones[i];
                // 지연된 본은 과거 시각(t − lag)의 키 값을 읽는다 — 이것이 팔로우스루의 전부다.
                float bt = t - (_lag.TryGetValue(bone, out var l) ? l : 0f);
                var ch = _channels[bone];
                float x = VrmaCurve.Sample(_times, ch[0], bt);
                float y = VrmaCurve.Sample(_times, ch[1], bt);
                float z = VrmaCurve.Sample(_times, ch[2], bt);
                if (_noiseAmp > 0f)
                {
                    int s = _noiseSeed + (int)bone * 3;
                    x += amp * VrmaCurve.Noise(s, bt, _noiseFreq);
                    y += amp * VrmaCurve.Noise(s + 1, bt, _noiseFreq);
                    z += amp * VrmaCurve.Noise(s + 2, bt, _noiseFreq);
                }
                result.Set(bone, x, y, z);   // 위치 인자 3축 = 완전 교체(병합 아님)
            }

            // 힙 오프셋은 지연·노이즈 없이 t에서 그대로 — 발 고정 계약상 y는 항상 0.
            result.HipsOffset = new Vector3(
                VrmaCurve.Sample(_times, _hipsX, t),
                0f,
                VrmaCurve.Sample(_times, _hipsZ, t));
            return result;
        }

        /// <summary>
        /// 전 프레임을 훑어 본별 최대 각속도(도/초)를 구한다. 스프링본 안전 검사용.
        /// 인접 프레임의 회전을 쿼터니언으로 바꿔 그 사이 각을 재므로 참값이다 — 오일러 3축 델타
        /// 벡터의 크기는 참 각속도와 √(1±sin pitch) 배까지 어긋나, 카탈로그의 ±70° 범위에서는
        /// 420을 읽은 클립이 실제로는 585도/초일 수도, 105도/초짜리 순한 클립이 420으로 읽힐 수도
        /// 있었다. 비용은 같은 수준이라 근사치를 쓸 이유가 없다.
        /// </summary>
        public float MaxAngularSpeedDegPerSec()
        {
            if (_times.Count == 0) return 0f;
            EnsureCache();

            float step = 1f / Fps;
            float worst = 0f;
            var prev = SampleAt(0f);
            int frames = FrameCount;
            for (int f = 1; f < frames; f++)   // 정수 프레임 카운터 — float 누적 드리프트 회피
            {
                var cur = SampleAt(f * step);
                for (int i = 0; i < _bones.Count; i++)
                {
                    float d = Quaternion.Angle(
                        Quaternion.Euler(prev.Get(_bones[i])),
                        Quaternion.Euler(cur.Get(_bones[i]))) / step;
                    if (d > worst) worst = d;
                }
                prev = cur;
            }
            return worst;
        }

        /// <summary>샘플링 캐시를 버린다(_bones가 null이면 다음 SampleAt이 다시 만든다). Key마다 호출.</summary>
        void InvalidateCache() => _bones = null;

        /// <summary>
        /// 본 목록과 축별 값 배열을 만든다. 어느 키에든 등장한 본만 채널을 갖는다 —
        /// VrmaPose.Rest()가 팔 4본을 항상 넣으므로 안식 자세 본은 언제나 포함된다.
        /// </summary>
        void EnsureCache()
        {
            if (_bones != null) return;

            int n = _poses.Count;
            _bones = new List<HumanBodyBones>();
            _channels = new Dictionary<HumanBodyBones, float[][]>();
            foreach (var pose in _poses)
                foreach (var kv in pose.Rotations)
                    if (!_channels.ContainsKey(kv.Key))
                    {
                        _bones.Add(kv.Key);
                        _channels[kv.Key] = new[] { new float[n], new float[n], new float[n] };
                    }

            _hipsX = new float[n];
            _hipsZ = new float[n];
            for (int i = 0; i < n; i++)
            {
                var pose = _poses[i];
                for (int b = 0; b < _bones.Count; b++)
                {
                    var v = pose.Get(_bones[b]);     // 키에 없는 본은 0 — 원래 SampleScalar와 같다
                    var ch = _channels[_bones[b]];
                    ch[0][i] = v.x;
                    ch[1][i] = v.y;
                    ch[2][i] = v.z;
                }
                _hipsX[i] = pose.HipsOffset.x;
                _hipsZ[i] = pose.HipsOffset.z;
            }
        }
    }
}

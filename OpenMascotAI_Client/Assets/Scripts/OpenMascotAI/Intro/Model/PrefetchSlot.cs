// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/PrefetchSlot.cs
// 먼저 띄운 비동기 검사의 결과를 세대 토큰으로 받아 두는 한 칸짜리 슬롯(순수 로직, 단일 스레드 전제).
// IntroFlowController가 서버 헬스체크를 업데이트 확인과 병렬로 띄울 때 쓴다(_healthPrefetch).
// EN: One-value slot with generation tokens so a late result from a superseded check is ignored; used by
//     IntroFlowController to run the server health check in parallel with the update check. Main-thread only.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Intro
{
    /// <summary>
    /// 먼저 띄워 둔 검사의 결과를 한 칸에 받아 두는 슬롯(인트로 병렬화용 순수 로직).
    /// Begin()이 세대 토큰을 돌려주고, Complete(token, value)는 같은 세대일 때만 받는다 —
    /// 재시도로 검사를 다시 띄우면 이전 검사의 늦은 완료는 무시된다. TryTake는 값을 한 번만 꺼낸다(소비 후 비움).
    /// </summary>
    public sealed class PrefetchSlot<T>
    {
        int _generation;            // Begin/Discard마다 증가 — Complete의 token과 비교
        bool _pending, _hasValue;   // 검사 진행 중 / 꺼내지 않은 결과 있음
        T _value;

        /// <summary>검사가 띄워졌고 아직 결과가 오지 않았다.</summary>
        public bool IsPending => _pending;
        /// <summary>결과가 도착해 TryTake로 꺼낼 수 있다.</summary>
        public bool HasValue => _hasValue;

        /// <summary>새 검사 시작 — 이전 결과·대기는 버리고 새 세대 토큰을 돌려준다.</summary>
        public int Begin()
        {
            _generation++;
            _pending = true;
            _hasValue = false;
            _value = default;
            return _generation;
        }

        /// <summary>현재 검사를 버린다 — 세대를 올려 늦게 오는 이전 세대 완료를 거부하고, 대기·값도 비운다.
        /// 호출자가 대기 만료로 폴백(직접 검사)하기 직전에 불러, 늦은 결과가 다음 재시도의 TryTake로 소비되지 않게 한다.</summary>
        public void Discard()
        {
            _generation++;
            _pending = false;
            _hasValue = false;
            _value = default;
        }

        /// <summary>검사 완료 보고. 현재 세대의 대기 중인 검사일 때만 받아들인다(아니면 false).</summary>
        public bool Complete(int token, T value)
        {
            if (!_pending || token != _generation) return false;
            _pending = false;
            _hasValue = true;
            _value = value;
            return true;
        }

        /// <summary>도착한 결과를 꺼낸다(꺼내면 비운다). 없으면 false.</summary>
        public bool TryTake(out T value)
        {
            value = _value;
            if (!_hasValue) return false;
            _hasValue = false;
            _value = default;
            return true;
        }
    }
}

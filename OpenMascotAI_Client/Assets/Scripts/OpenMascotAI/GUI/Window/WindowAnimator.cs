// ──────────────────────────────────────────────────────────────────────────────
// GUI/Window/WindowAnimator.cs
// 창/패널의 등장·퇴장 애니메이션(페이드 + 팝 스케일). OnEnable이 Show를 자동 재생하므로 SetActive(true)만 부르는 기존 열기
// 경로와 호환되고, Hide(onHidden)는 WindowChrome ✕·잠금 해제(LockController)·설정창 닫기(SettingController)가 부른다.
// UiRuntimeBootstrap이 설정/로그 창과 잠금 패널에, ThinkBalloonView가 생각 말풍선 카드에 붙인다.
// 투명 창(DWM)에서 알파 0 프레임이 흰색으로 번쩍이는 실측 때문에 MinRenderedAlpha 하한과 프레임 진행 상한(WindowAnimMath)을 둔다.
// 퇴장 완료 콜백은 비활성화가 끝난 뒤에 부른다(Layout/HideCallbackSlot) — 비활성화 도중 부르면 콜백 안의 SetActive가 오류를 낸다(D33).
// 창 배율(C15): 팝 스케일은 BaseScale(DraggableWindow가 SetBaseScale로 정한다, 기본 1)에 곱한다 — 덮어쓰면 열 때마다 100%로 튀었다가 돌아간다.
// EN: Show/hide animator (fade + 0.96→1 pop) for windows and panels. Auto-plays on OnEnable; Hide() animates out and
//     runs the completion callback after SetActive(false) returns; an external SetActive(false) still flushes it via OnDisable.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using OpenMascotAI.Layout;
using UnityEngine;

namespace OpenMascotAI.GUI.Window
{
    /// <summary>창/패널 등장·퇴장: 페이드 + 스케일 팝(0.96→1).
    /// OnEnable에서 자동 등장 재생(Show 위임) — SetActive(true)만 부르는 기존 열기 경로와 호환.
    /// 등장은 여는 프레임을 건너뛰고, 프레임당 진행에 상한을 둔다 — 창을 여는 프레임이
    /// 내용 구성으로 길어서, 그대로 두면 등장이 한 걸음에 끝나 보이지 않는다(실측 증상).
    /// Show()는 활성 상태에서도 등장을 처음부터 재시작한다 — Hide 진행 중 재열기 경합 해소.
    /// 퇴장은 Hide() 호출자(크롬 ✕ 등)만 애니메이션 — 기존 SetActive(false) 경로는 즉시 닫힘(허용).
    /// 주의: 말풍선(SatelliteLayoutEngine이 관리하는 위성)에 붙이면 스케일 트랙이 무력화된다 —
    /// SatelliteLayoutEngine.ApplyScale이 입력 변화 시·ForceInterval(≤0.5s)마다 transform.localScale=uiScale로 덮어써서
    /// 팝 스케일 효과는 보이지 않는다(엔진이 localScale 전체를 덮음(z=1 포함) — 값 충돌은 없다.
    /// 허용, 페이드만 동작). 엔진 관리 밖의 설정/로그 창 등에서는 스케일+페이드 모두 정상 동작한다.</summary>
    public class WindowAnimator : MonoBehaviour
    {
        /// <summary>등장 시간(초) — 기본은 UiTheme 토큰.</summary>
        public float ShowDuration = UiTheme.WindowShowDuration;
        /// <summary>퇴장 시간(초) — 기본은 UiTheme 토큰.</summary>
        public float HideDuration = UiTheme.WindowHideDuration;

        /// <summary>팝 스케일(0.96→1) 사용 여부 — 전체 화면 패널(잠금 등)은 가장자리가
        /// 순간 드러나므로 끄고 페이드만 쓴다.</summary>
        public bool UsePopScale = true;

        /// <summary>렌더되는 프레임의 알파 하한(2026-08-22 빌드 실측): 투명 창(DWM 합성)에서 CanvasGroup 알파가 <b>정확히 0</b>인
        /// 프레임이 그려지면 창 영역이 흰색으로 한 프레임 번쩍인다(0.5·1에서는 정상). 등장 첫 프레임(레이아웃용 건너뛰기)과
        /// 퇴장 중 알파는 이 값 아래로 내리지 않고, 퇴장의 최종 alpha 0은 SetActive(false)와 같은 프레임에 넣어 렌더하지 않는다.</summary>
        public const float MinRenderedAlpha = 0.02f;

        /// <summary>진단 플래그(명령행 <c>-uianimdebug</c>, 2026-08-22): 투명 창에서 창 페이드 중 흰색 번쩍임의 시점을 눈으로 확정하기 위해
        /// 시작 프레임·중간(≈0.5)·끝 프레임을 각각 2초씩 붙잡는다. 평시에는 꺼져 있고 비용 0.</summary>
        static readonly bool DebugHold = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-uianimdebug") >= 0;
        /// <summary>진단 모드에서 각 멈춤 지점을 붙잡는 시간(실시간 2초).</summary>
        static readonly WaitForSecondsRealtime DebugHoldWait = new WaitForSecondsRealtime(2f);

        /// <summary>진단: 멈춤 프레임의 백버퍼를 RGBA(알파 포함)로 읽어 persistentDataPath에 PNG로 남긴다 — 투명 창 합성 문제의
        /// 원인(프리멀티플라이 여부·알파 값·색 반전)을 실제 출력값으로 판정하기 위해. 창 rect(화면 좌표)도 로그에 적는다.</summary>
        IEnumerator DebugDump(string tag)
        {
            yield return new WaitForEndOfFrame();
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            tex.Apply();
            var path = System.IO.Path.Combine(Application.persistentDataPath, $"uianim_{name}_{tag}_{Time.frameCount}.png");
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Destroy(tex);
            var c = new Vector3[4]; ((RectTransform)transform).GetWorldCorners(c);
            Debug.Log($"[WindowAnimator:{name}] dump {tag} alpha={_cg.alpha:0.00} rect=({c[0].x:0},{c[0].y:0})-({c[2].x:0},{c[2].y:0}) screen={Screen.width}x{Screen.height} → {path}");
        }

        CanvasGroup _cg;
        Coroutine _running;    // 진행 중인 CoPlay(등장이든 퇴장이든 하나) — null이면 애니메이션 없음
        float _baseScale = 1f; // 창 배율(C15) — 팝 스케일을 여기에 곱한다. 비직렬화(창마다 런타임에 정한다)
        bool _hiding;          // Hide가 시작돼 아직 꺼지지 않았다(퇴장 중) — Show·OnDisable이 내린다

        /// <summary>퇴장 애니메이션 중인가(Hide 뒤 SetActive(false) 전) — 창 배율 적용이 닫히는 창을 다시 키우지 않게 본다(C15).</summary>
        public bool IsHiding => _hiding;

        /// <summary>
        /// 퇴장 애니메이션 도중 다시 열렸다(OnEnable 없이 Show) — 닫히는 동안 미뤄 둔 창 배율을 DraggableWindow가 여기서 적용한다(C15).
        /// 등장 재생을 시작한 뒤에 부른다(기준 스케일을 바꾸면 다음 프레임부터 새 배율로 이어진다).
        /// </summary>
        public event Action ReopenedWhileHiding;

        /// <summary>창 배율(C15) — 등장·퇴장 팝 스케일과 꺼질 때 원복하는 스케일의 기준. 기본 1(예전 동작).</summary>
        public float BaseScale => _baseScale;

        /// <summary>
        /// 창 배율을 정한다(DraggableWindow.ApplyUiScale이 부른다). 애니메이션 중이면 다음 프레임부터 새 배율로 진행하고, 아니면 곧바로 localScale을 맞춘다.
        /// 잘못된 값(NaN·0 이하)은 1.
        /// </summary>
        public void SetBaseScale(float scale)
        {
            _baseScale = float.IsNaN(scale) || float.IsInfinity(scale) || scale <= 0f ? 1f : scale;
            if (_running == null) transform.localScale = new Vector3(_baseScale, _baseScale, 1f);
        }
        // Hide 완료 콜백 — 정상 퇴장은 비활성화가 끝난 뒤 CoPlay가, 외부 SetActive(false)로 코루틴이 죽으면 OnDisable이 정확히 1회 부른다
        readonly HideCallbackSlot _hidden = new HideCallbackSlot();

        /// <summary>
        /// OnDisable이 보류 콜백을 부르는 중인가 — 외부 SetActive(false)(자신·조상)로 닫혀 **비활성화가 아직 진행 중**이라는 뜻.
        /// 이때 콜백이 부모 등 다른 오브젝트의 SetActive를 부르면 "GameObject is already being activated or deactivated." 오류가
        /// 난다(2026-09-29 실측: 자식 비활성화 도중 부모 SetActive(false)). 콜백은 이 값을 보고 SetActive를 건너뛴다(ThinkBalloonView).
        /// </summary>
        public bool FlushingOnDisable { get; private set; }

        /// <summary>CanvasGroup 확보.</summary>
        void Awake() => EnsureGroup();

        /// <summary>켜질 때마다 등장 재생 — SetActive(true)만 부르는 열기 경로가 이걸로 애니메이션을 얻는다.</summary>
        void OnEnable() => Show();

        /// <summary>등장 재생 — Hide 진행 중 재열기 경합 해소. 진행 중 애니메이션이 있으면
        /// 현재 알파에서 이어서 등장(스냅 없음), 새 등장은 0부터. 재열기는 닫힘이 아니므로
        /// 보류 중인 Hide 콜백은 폐기한다. 비활성이면 SetActive(true)로 OnEnable→Show 재진입
        /// (부모가 비활성이면 no-op).</summary>
        public void Show()
        {
            EnsureGroup();
            _hidden.Cancel();
            bool reopened = _hiding && gameObject.activeInHierarchy;   // 퇴장 도중 다시 열기 — OnEnable이 다시 오지 않는다
            _hiding = false;
            _cg.blocksRaycasts = true; // Hide가 꺼둔 값 원복
            if (!gameObject.activeInHierarchy)
            {
                gameObject.SetActive(true); // OnEnable → Show 재진입이 재생을 담당
                return;
            }
            // Hide(또는 이전 Show)가 달리는 중이면 현재 알파에서 이어감 — 0으로 튀지 않게.
            // 새 등장(OnEnable 직후 등)은 _running이 null이라 0부터 페이드 인.
            float from = _running != null ? _cg.alpha : 0f;
            if (_running != null) StopCoroutine(_running);
            _running = StartCoroutine(CoPlay(show: true, from, null));
            if (reopened) ReopenedWhileHiding?.Invoke();
        }

        /// <summary>퇴장 재생 뒤 SetActive(false). onHidden은 정확히 1회 — 정상 퇴장이면 SetActive(false)가 **끝난 뒤**,
        /// 외부 SetActive(false)로 먼저 닫히면 OnDisable에서(이미 비활성이면 즉시 호출).
        /// 퇴장 중엔 blocksRaycasts를 꺼 유령 클릭을 막고, 진행 중 Show가 오면 현재 알파에서 이어 등장하며 콜백은 폐기된다.</summary>
        public void Hide(Action onHidden = null)
        {
            if (!gameObject.activeInHierarchy)
            {
                onHidden?.Invoke();
                return;
            }
            EnsureGroup();
            if (_running != null) StopCoroutine(_running);
            _hiding = true;
            _hidden.Arm(onHidden);
            _cg.blocksRaycasts = false; // 퇴장 중 유령 클릭 방지 (Show/OnDisable에서 원복)
            // 현재 알파에서 이어서 퇴장 — Show 진행 중 Hide여도 스냅 없음 (평시엔 1).
            // 끝 프레임: 콜백을 먼저 꺼내 두고 SetActive(false) → 비활성화가 다 끝난 다음 콜백(D33).
            // 전에는 SetActive(false) 안에서 불리는 OnDisable이 콜백을 실행해, 감정 카드(Card의 콜백이 부모 ThinkPanel을 끈다)가
            // "GameObject is already being activated or deactivated." 오류를 냈다. SetActive(false)로 이 코루틴이 멈춰도
            // 지금 실행 중인 단계는 끝까지 돌므로 콜백은 빠지지 않는다.
            _running = StartCoroutine(CoPlay(show: false, _cg.alpha, () => _hidden.Complete(() => gameObject.SetActive(false))));
        }

        /// <summary>등장/퇴장 공용 코루틴 — from에서 목표 알파(1 또는 0)까지 진행하며 ApplyFrame을 부른다.
        /// 등장은 여는 프레임을 건너뛰고, 진행은 WindowAnimMath로 프레임당 상한을 두며, 렌더 알파는 MinRenderedAlpha 아래로 내리지 않는다.
        /// 끝 프레임(ApplyFrame(to))은 루프 밖에서 한 번만 — 퇴장의 alpha 0이 onDone→SetActive(false)와 같은 프레임에 묻히도록.</summary>
        IEnumerator CoPlay(bool show, float from, Action onDone)
        {
            float dur = show ? ShowDuration : HideDuration;
            float to = show ? 1f : 0f;

            // 시작 상태를 먼저 그린다 — 첫 프레임이 이전 상태(대개 알파 1)로 한 번
            // 번쩍이지 않게. 단 알파 0은 렌더하지 않는다(MinRenderedAlpha — 흰색 번쩍임).
            ApplyFrame(Mathf.Max(from, MinRenderedAlpha));
            if (DebugHold) { yield return DebugDump("start"); yield return DebugHoldWait; }

            // 등장은 여는 프레임을 통째로 건너뛴다. 창을 여는 쪽은 SetActive 직후
            // 설정 로드·탭 전환·레이아웃 재계산을 같은 프레임에서 마치기 때문에 그
            // 프레임이 유독 길다 — 그 시간을 세면 등장이 시작하자마자 끝나 버린다.
            if (show) yield return null;

            float t = 0f; bool midHeld = false;
            while (true)
            {
                // 흘러간 시간을 그대로 더하지 않는다(WindowAnimMath) — 긴 프레임 하나가
                // 애니메이션을 통째로 삼키면 '애니메이션이 없다'로 보인다.
                t = WindowAnimMath.Advance(t, Time.unscaledDeltaTime);
                if (t >= dur) break;   // 끝 프레임은 루프 밖에서 — 퇴장의 alpha 0을 렌더하지 않기 위해(아래)
                float p = WindowAnimMath.Progress(t, dur);
                ApplyFrame(Mathf.Max(Mathf.Lerp(from, to, p), MinRenderedAlpha));
                if (DebugHold && !midHeld && p >= 0.5f) { midHeld = true; yield return DebugDump("mid"); yield return DebugHoldWait; }
                yield return null;
            }
            // 등장: 알파 1로 마감. 퇴장: 알파 0은 같은 프레임의 onDone→SetActive(false)에 묻혀 렌더되지 않는다
            // (진단 플래그일 때만 일부러 2초 보여 준다 — 흰색 번쩍임 재현용).
            ApplyFrame(to);
            if (DebugHold) { yield return DebugDump("end"); yield return DebugHoldWait; }
            _running = null;
            onDone?.Invoke();
        }

        /// <summary>진행도 k(0=숨김, 1=표시)에 맞춰 알파와 팝 스케일을 함께 적용 — 스케일은 창 배율(BaseScale)에 곱한다(C15).</summary>
        void ApplyFrame(float k)
        {
            _cg.alpha = k;
            if (!UsePopScale) return;
            float s = WindowScaleRule.PopScale(k, UiTheme.WindowPopScale, _baseScale);
            transform.localScale = new Vector3(s, s, 1f);
        }

        /// <summary>꺼질 때 상태 원복(알파 1·raycast·스케일 = 창 배율). 퇴장 도중 외부 SetActive(false)(자신·조상)로 먼저 닫혔으면
        /// 보류 중인 Hide 콜백을 여기서 정확히 1회 부른다 — 정상 퇴장 완료는 콜백을 미리 꺼내 가므로 여기서는 비어 있다.</summary>
        void OnDisable()
        {
            // 외부 SetActive(false)로 즉시 닫힌 경우 상태 원복 (다음 열기 대비) — 비활성 상태라 알파 1이 그려지지 않는다
            _cg.alpha = 1f;
            _cg.blocksRaycasts = true;
            transform.localScale = new Vector3(_baseScale, _baseScale, 1f);   // 창 배율(C15) — 기본 1이면 예전과 같은 Vector3.one
            _running = null;
            _hiding = false;
            // Hide 진행 중 코루틴이 외부 비활성화로 죽어도 닫힘 콜백은 유실 없이 여기서 부른다.
            // 이때는 비활성화가 아직 진행 중이다 — 콜백은 FlushingOnDisable을 보고 SetActive를 건너뛴다.
            var pending = _hidden.TakeOnDisable();
            if (pending == null) return;
            FlushingOnDisable = true;
            try { pending(); }
            finally { FlushingOnDisable = false; }
        }

        /// <summary>CanvasGroup을 찾고 없으면 추가한다(멱등).</summary>
        void EnsureGroup()
        {
            if (_cg != null) return;
            _cg = GetComponent<CanvasGroup>();
            if (_cg == null) _cg = gameObject.AddComponent<CanvasGroup>();
        }
    }
}

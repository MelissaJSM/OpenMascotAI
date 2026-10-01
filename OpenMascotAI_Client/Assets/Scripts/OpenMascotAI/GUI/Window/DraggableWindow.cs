// ──────────────────────────────────────────────────────────────────────────────
// GUI/Window/DraggableWindow.cs
// 설정/로그/매핑 창의 드래그 이동·화면 안 클램프·위치/크기 저장 복원. 씬에 베이크된 컴포넌트(CharacterUiBaker)로,
// UiRuntimeBootstrap.Windows가 TopBoundary(Dimmers)를 지정하고 PrefsKeyPrefix 주입 뒤 RestoreSavedPosition을 다시 부른다.
// 크기 변경은 WindowResizeGrip이 맡고 저장(SaveSize)·재클램프(ClampNowToScreen)만 여기로 위임한다.
// 창 배율(C15): WindowScaleApplier가 ApplyUiScale로 요청 배율을 주면 화면에 들어가는 배율(UiScale)로 루트 스케일을 정하고(WindowAnimator.SetBaseScale),
// 크기·위치를 다시 맞춘다. 저장 크기는 배율 1 기준 로컬 단위 그대로 두고 화면 상한만 배율로 나눈다(배율을 되돌리면 원래 크기로 돌아온다).
// 순수 계산은 Layout/WindowStackMath·WindowResizeMath·WindowScaleRule.
// EN: Draggable window behaviour for the settings/log/mapping panels — title-strip drag, on-screen clamp,
//     position/size persistence in SettingsService, and z-order raise below the popup boundary.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OpenMascotAI.GUI.Window
{
    /// <summary>
    /// 독립 드래그 창 (설정/로그). 상단 스트립을 잡고 드래그, 화면 안 클램프,
    /// 위치·크기는 SettingsService.Current.Window(PrefsKeyPrefix)(Windows 섹션)에 저장.
    /// 오버레이 캔버스 + pivot 무관 동작(position 기반).
    /// 이벤트 수신 경로: 패널 루트의 배경 Image(raycastTarget)가 히트되거나,
    /// 핸들러 없는 자식 Graphic에서 계층 상향 탐색으로 도달 — 버튼(Selectable)은
    /// 자체가 IPointerDownHandler라 탐색을 끊으므로 스트립 위 버튼이 우선한다.
    /// </summary>
    public class DraggableWindow : MonoBehaviour,
        IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        /// <summary>SettingsService.Current.Window(...)의 키 — 비어 있으면 저장·복원 모두 no-op.</summary>
        public string PrefsKeyPrefix; // 예: "Win_Setting", "Win_Log"
        /// <summary>창 상단에서 이 높이(px) 안을 잡았을 때만 드래그로 인정한다.</summary>
        public float TitleStripHeight = 48f;
        /// <summary>저장 크기 복원 시 클램프 하한(px).</summary>
        public Vector2 MinSize = new(720f, 450f); // 크기 복원 클램프 하한 (WindowResizeGrip과 별개 보관)

        /// <summary>창 올리기 상한 경계(이 Transform 바로 아래까지만) — 4차 F3에서 팝업
        /// 컨테이너(Dimmers)·잠금(LockPanel)이 TotalCanvas 말단으로 독립하면서,
        /// 무제한 SetAsLastSibling이 창을 팝업/잠금 위로 올리는 문제의 수리.
        /// 설치기(InstallIndependentPopups)가 Dimmers를 지정 — LockPanel은 Dimmers보다
        /// 위이므로 경계 하나로 둘 다 보호된다. null이면 기존 동작(최상단).</summary>
        public static Transform TopBoundary;

        RectTransform _rt;
        bool _draggingWindow;   // 스트립 드래그 진행 중 — OnBeginDrag에서만 세우고 EndDrag/OnDisable에서 내린다
        float _requestedScale = 1f;   // 창 배율 요청(C15, WindowScaleApplier) — 비직렬화, 기본 1(예전 그대로)
        float _appliedRequest = 1f;   // 마지막으로 루트 스케일에 반영한 요청 — 닫히는 동안 미뤄 둔 요청이 있는지 본다(ReopenedWhileHiding)
        Vector2? _sceneSize;          // 씬 기본 크기(배율 1 기준 로컬) — 저장 크기가 없을 때 배율을 바꿔도 이 값에서 다시 맞춘다

        /// <summary>
        /// 지금 쓰는 창 배율 — 요청 배율을 화면에 들어가게 줄인 값(WindowScaleRule.Fit, 1 아래로는 안 줄인다). 창 rect의 화면 크기 = rect × UiScale.
        /// WindowResizeGrip이 드래그 델타·클램프·좌상단 고정에 쓴다. 기본 1.
        /// </summary>
        public float UiScale { get; private set; } = 1f;
        Vector2 _grabOffset;    // 창 position − 누른 지점(스크린 px): 드래그 중 창이 손에서 미끄러지지 않게

        /// <summary>RectTransform 캐시.</summary>
        void Awake()
        {
            _rt = (RectTransform)transform;
            // 닫히는 도중(퇴장 애니메이션) 다시 열면 OnEnable이 오지 않는다 — 그 사이 미뤄 둔 창 배율을 여기서 적용한다(C15, K10 검토).
            var anim = GetComponent<WindowAnimator>();
            if (anim != null) anim.ReopenedWhileHiding += OnReopenedWhileHiding;
        }

        /// <summary>퇴장 도중 다시 열림 — 닫히는 동안 받은 배율 요청이 아직 반영되지 않았으면 지금 적용한다(크기·위치도 새 배율로 다시 맞춘다).</summary>
        void OnReopenedWhileHiding()
        {
            if (!Mathf.Approximately(_appliedRequest, _requestedScale)) ApplyUiScale(_requestedScale);
        }

        /// <summary>창이 켜질 때 저장 위치/크기 복원 후 팝업 경계 아래 맨 위로 올린다.</summary>
        void OnEnable()
        {
            // GameManager는 [DefaultExecutionOrder(-1000)]이지만, 같은 씬 로드 안에서
            // 이 창의 OnEnable이 그보다 먼저 지나갈 가능성을 배제할 수 없다 —
            // EnsureInitialized는 멱등이라 방어적으로 호출해 둔다.
            OpenMascotAI.Settings.SettingsService.EnsureInitialized();
            RestoreSavedPosition();
            // 창을 열면 맨 위로 — 씬 형제 순서상 말풍선(TalkingPanel)이 설정·로그 창보다
            // 뒤에 있어서, 올려주지 않으면 방금 연 창을 말풍선이 가린다(실측). 지금까지는
            // 창을 한 번 클릭해야 올라왔다.
            RaiseWithinBoundary(fallbackToTop: false);
        }

        /// <summary>
        /// 저장 위치 복원(클램프 경유 — 해상도 변경 대비). 설치 시점에 패널이 이미
        /// 활성이면 OnEnable이 PrefsKeyPrefix 주입보다 먼저 지나가므로 설치기가
        /// 주입 직후 한 번 더 호출한다.
        /// </summary>
        public void RestoreSavedPosition()
        {
            if (_rt == null) _rt = (RectTransform)transform; // 비활성 패널: Awake 미실행 대비
            RefreshUiScale();   // 창 배율(C15) — 지금 화면 크기로 다시 맞춘다(열 때마다: 해상도·모니터가 바뀌었을 수 있다)
            if (string.IsNullOrEmpty(PrefsKeyPrefix)) return;
            RestoreSavedSize(); // 크기 먼저 — 위치 클램프가 rect 크기에 의존하므로 순서 중요
            var rect = OpenMascotAI.Settings.SettingsService.Current.FindWindow(PrefsKeyPrefix);   // 읽기: 항목 생성 없음
            if (rect != null && rect.hasPos)
            {
                var x = rect.x;
                var y = rect.y;
                // NaN 손상값 가드 (스펙 4절) — Clamp(NaN)=NaN이라 통과해 버리므로
                // 손상 저장값은 무시하고 아래 첫 실행 경로(현재 위치 클램프)로.
                if (!float.IsNaN(x) && !float.IsNaN(y))
                {
                    SetPosition(ClampToScreen(new Vector2(x, y)));
                    return;
                }
            }
            // 첫 실행(저장값 없음/손상) — 씬 직렬화 기본 위치가 해상도에 따라 화면
            // 밖일 수 있어 현재 위치를 클램프로 보정. 스펙 3-1 "최초 표시 위치 =
            // 캐릭터 옆 빈 공간"은 씬 기본 위치(우상단)가 이미 합리적이므로
            // 이 클램프 보장으로 대체한다(최종 리뷰 결정).
            SetPosition(ClampToScreen(_rt.position));
        }

        /// <summary>
        /// 창 배율(C15) 적용 — WindowScaleApplier가 설치 때와 설정 확인 때 부른다. 화면에 들어가는 배율로 루트 스케일을 정하고, 크기(저장값 또는 씬 기본,
        /// 배율 1 기준)를 새 배율의 화면 안으로 맞춘 뒤 위치를 화면 안으로 다시 클램프한다. 저장값은 바꾸지 않는다(배율을 되돌리면 원래 크기로).
        /// 닫혀 있거나 닫히는 중인(퇴장 애니메이션 — 설정창은 확인을 누르면 닫히면서 커밋된다) 창은 값만 받아 두고, 다음에 열 때
        /// (OnEnable → RestoreSavedPosition, 퇴장 도중 다시 열면 WindowAnimator.ReopenedWhileHiding) 같은 계산을 한다 — 닫히는 창이 퇴장 도중 새 크기로 튀지 않게.
        /// </summary>
        public void ApplyUiScale(float requested)
        {
            _requestedScale = float.IsNaN(requested) || float.IsInfinity(requested) || requested <= 0f ? 1f : requested;
            if (_rt == null) _rt = (RectTransform)transform;
            var anim = GetComponent<WindowAnimator>();
            if (!gameObject.activeInHierarchy || (anim != null && anim.IsHiding)) return;
            RefreshUiScale();
            if (string.IsNullOrEmpty(PrefsKeyPrefix)) { ClampNowToScreen(); return; }
            RestoreSavedSize();
            SetPosition(ClampToScreen(_rt.position));
        }

        /// <summary>요청 배율 → 화면에 들어가는 배율(UiScale) → 루트 스케일(WindowAnimator가 있으면 그쪽 기준 스케일로 — 팝 애니메이션이 곱한다).</summary>
        void RefreshUiScale()
        {
            _appliedRequest = _requestedScale;
            UiScale = WindowScaleRule.Fit(_requestedScale, MinSize, new Vector2(Screen.width, Screen.height), WindowResizeMath.ScreenEdgeMargin);
            var anim = GetComponent<WindowAnimator>();
            if (anim != null) anim.SetBaseScale(UiScale);
            else transform.localScale = new Vector3(UiScale, UiScale, 1f);
        }

        /// <summary>이미 열린 창을 맨 앞으로 — 팝업·잠금 경계 아래까지만(열 때와 같은 규칙). 자비스 "설정/로그 열어줘"가 열린 창에 부른다(D32).</summary>
        public void BringToFront() => RaiseWithinBoundary(fallbackToTop: false);

        /// <summary>창 어디든 누르면 z-order를 올린다(드래그 판정은 하지 않는다).</summary>
        public void OnPointerDown(PointerEventData e)
        {
            // 창 위 어디든 누르면 올리기 (드래그 판정은 OnBeginDrag에서 —
            // 여기서 세팅하면 클릭만 하고 뗀 뒤에도 플래그가 남는 스테일 상태 발생).
            RaiseWithinBoundary(fallbackToTop: true);
        }

        /// <summary>
        /// 창을 경계(팝업 딤·잠금) 바로 아래까지 올린다. 창끼리의 상대 순서는 유지되므로
        /// 나중에 연·누른 창이 위에 온다.
        ///
        /// fallbackToTop: 경계가 아직 없을 때 무조건 최상단으로 올릴지. 클릭 경로는 그렇게
        /// 하지만, 창이 열리는 경로에서는 하지 않는다 — 부팅 중 설치기가 경계를 지정하기
        /// 전에 OnEnable이 지나갈 수 있고, 그때 최상단으로 올리면 창이 팝업·잠금 위에
        /// 얹힌다. 그 경우엔 씬 순서 그대로 두고 첫 클릭에서 제자리를 찾게 한다.
        /// </summary>
        void RaiseWithinBoundary(bool fallbackToTop)
        {
            if (_rt == null) _rt = (RectTransform)transform; // 비활성 상태에서 켜지는 경우 대비
            if (TopBoundary != null && TopBoundary.parent == _rt.parent)
            {
                _rt.SetSiblingIndex(WindowStackMath.IndexBelowBoundary(
                    _rt.GetSiblingIndex(), TopBoundary.GetSiblingIndex()));
            }
            else if (fallbackToTop)
            {
                _rt.SetAsLastSibling();
            }
        }

        /// <summary>왼쪽 버튼으로, 패널 루트가 핸들러 소유자이고, 누른 지점이 상단 스트립 안일 때만 창 드래그를 시작한다.</summary>
        public void OnBeginDrag(PointerEventData e)
        {
            _draggingWindow = false;
            if (e.button != PointerEventData.InputButton.Left) return;
            // press가 자체 IPointerDownHandler 소유 오브젝트(버튼/Selectable 등)에서
            // 시작됐으면 그쪽 우선 — 패널 루트가 핸들러 소유자일 때만 드래그.
            var pressGo = e.pointerPressRaycast.gameObject;
            if (pressGo == null) return;
            if (ExecuteEvents.GetEventHandler<IPointerDownHandler>(pressGo) != gameObject) return;
            // 드래그 시작점(pressPosition) 기준 상단 스트립 판정
            var local = _rt.InverseTransformPoint(e.pressPosition);
            var rect = _rt.rect;
            _draggingWindow = local.y >= rect.yMax - TitleStripHeight;
            if (_draggingWindow)
                _grabOffset = (Vector2)_rt.position - e.pressPosition;
        }

        /// <summary>드래그 중 — 포인터 + 잡은 오프셋 위치로 옮기되 화면 안으로 클램프.</summary>
        public void OnDrag(PointerEventData e)
        {
            if (!_draggingWindow) return;
            SetPosition(ClampToScreen(e.position + _grabOffset));
        }

        /// <summary>드래그 종료 — 위치 저장.</summary>
        public void OnEndDrag(PointerEventData e)
        {
            if (!_draggingWindow) return;
            _draggingWindow = false;
            SavePosition();
        }

        /// <summary>드래그 도중 창이 닫히는 경우의 정리(위치 저장·플래그 해제).</summary>
        void OnDisable()
        {
            // 드래그 도중 창이 닫히면 EndDrag가 안 온다 — 위치 유실+플래그 잔류 방지
            if (!_draggingWindow) return;
            _draggingWindow = false;
            SavePosition();
        }

        /// <summary>현재 position(스크린 px)을 설정의 Window(prefix) 항목에 쓰고 저장한다(prefix 없으면 no-op).
        /// 자동 기록(SettingsService.RecordWindowPosition → SaveAuto) — 못 읽은 세션이면 실파일을 덮지 않는다(D22).</summary>
        void SavePosition()
        {
            if (string.IsNullOrEmpty(PrefsKeyPrefix)) return;
            OpenMascotAI.Settings.SettingsService.RecordWindowPosition(PrefsKeyPrefix, _rt.position.x, _rt.position.y);
        }

        /// <summary>현재 창 크기(sizeDelta)를 저장 (prefix 없으면 no-op). WindowResizeGrip이
        /// 드래그 종료 시 호출한다. 자동 기록(SettingsService.RecordWindowSize → SaveAuto, D22).</summary>
        public void SaveSize()
        {
            if (string.IsNullOrEmpty(PrefsKeyPrefix)) return;
            if (_rt == null) _rt = (RectTransform)transform;
            OpenMascotAI.Settings.SettingsService.RecordWindowSize(PrefsKeyPrefix, _rt.sizeDelta.x, _rt.sizeDelta.y);
        }

        /// <summary>저장된 크기 복원(클램프 경유). 축별 독립 검사 — 한 축이 손상(NaN)이어도
        /// 다른 축은 저장값대로 복원하고, 손상 축만 씬 기본 크기를 쓴다.
        /// 창 배율(C15): 저장값·씬 기본 크기는 배율 1 기준 로컬 단위 — 화면 상한만 배율로 나눈다(WindowScaleRule.ClampLocalSize, 배율 1이면 예전 클램프와 같다).
        /// 배율 1에서 저장값이 없으면 예전처럼 씬 기본 크기를 그대로 둔다(클램프하지 않는다).</summary>
        void RestoreSavedSize()
        {
            if (_sceneSize == null) _sceneSize = _rt.sizeDelta;   // 처음 한 번 — 이 뒤로 sizeDelta는 그립(저장)·이 메서드만 바꾼다
            var size = _sceneSize.Value;
            var restored = false;
            var savedRect = OpenMascotAI.Settings.SettingsService.Current.FindWindow(PrefsKeyPrefix);   // 읽기: 항목 생성 없음
            if (savedRect != null && savedRect.hasSize)
            {
                var w = savedRect.w;
                if (!float.IsNaN(w)) { size.x = w; restored = true; }
                var h = savedRect.h;
                if (!float.IsNaN(h)) { size.y = h; restored = true; }
            }
            if (!restored && Mathf.Approximately(UiScale, 1f))
            {
                _rt.sizeDelta = _sceneSize.Value;   // 저장값 전무/양축 손상 — 씬 기본 크기 유지(배율을 1로 되돌린 경우 줄였던 크기도 원래대로)
                return;
            }
            _rt.sizeDelta = WindowScaleRule.ClampLocalSize(size, MinSize,
                new Vector2(Screen.width, Screen.height), WindowResizeMath.ScreenEdgeMargin, UiScale);
        }

        /// <summary>현재 위치를 화면 안으로 재클램프 — WindowResizeGrip.OnResized 훅 등
        /// 외부 소비용 (리사이즈로 rect가 커져 화면 밖으로 밀려나는 것 보정).</summary>
        public void ClampNowToScreen()
        {
            if (_rt == null) _rt = (RectTransform)transform; // 비활성 패널: Awake 미실행 대비
            SetPosition(ClampToScreen(_rt.position));
        }

        /// <summary>z는 유지한 채 x/y만 대입(오버레이 캔버스 — position 단위 = 스크린 픽셀).</summary>
        void SetPosition(Vector2 pos)
        {
            _rt.position = new Vector3(pos.x, pos.y, _rt.position.z);
        }

        /// <summary>
        /// pivot 지점(pos)이 어디에 있든 창 rect 전체가 화면 안에 들어오도록 클램프(WindowScaleRule.ClampPivotToScreen).
        /// 좌하단 변: pos - size*pivot ≥ 0, 우상단 변: pos + size*(1-pivot) ≤ Screen. 임의 pivot(설정/로그 패널은 (1,1))에서 성립. 화면이 창보다 작으면 min 우선.
        /// 크기 = rect × (창 배율 UiScale × 부모 스케일) — 예전에는 lossyScale(등장 팝 0.96~1이 섞인 값)이었다. 창 배율로 고정해 열리는 순간에도
        /// 다 펼쳐진 크기로 클램프한다(C15). 오버레이 캔버스 scaleFactor 1이라 부모 스케일은 1.
        /// </summary>
        Vector2 ClampToScreen(Vector2 pos)
        {
            float parent = _rt.parent != null ? _rt.parent.lossyScale.x : 1f;
            return WindowScaleRule.ClampPivotToScreen(pos, _rt.rect.size, _rt.pivot, UiScale * parent, new Vector2(Screen.width, Screen.height));
        }
    }
}

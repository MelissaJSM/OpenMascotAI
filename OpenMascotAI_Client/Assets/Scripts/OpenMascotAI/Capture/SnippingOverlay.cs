// ──────────────────────────────────────────────────────────────────────────────
// Capture/SnippingOverlay.cs
// 핫키 캡처 UI — GlobalHotkey 플래그를 매 프레임 읽어 Pause면 드래그 영역 선택(어두운 오버레이 + 선택 사각형), Shift+Pause면
// 전체 화면을 DesktopCapture로 찍어 CaptureGalleryManager에 넣는다. 잠금 화면 중엔 핫키를 소비만 하고 무시한다. 캡처할 수 없는 동안
// (서버 미연결·이미지를 못 보는 모델) 눌린 것도 소비하고 이유를 한 번 안내한다 — 뒤늦은 발동 방지(D28, Layout.CaptureHotkeyRules).
// Unity 스크린 좌표(좌하단 원점) → 대상 모니터의 Windows 좌표(좌상단 원점, DPI 배율)로 변환하는 계산이 여기 있다.
// EN: Snipping overlay driven by GlobalHotkey flags — drag-to-select region capture or full-screen capture via
//     DesktopCapture, results go to CaptureGalleryManager. Converts Unity screen coords to the target monitor's
//     Windows coords (origin flip + DPI scale). Ignored while the lock panel is up.
// ──────────────────────────────────────────────────────────────────────────────
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System.Collections;
using UnityEngine;
using System.Runtime.InteropServices; // 이 줄을 추가!
using OpenMascotAI.GUI;
using OpenMascotAI.Settings;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;

namespace OpenMascotAI.Capture
{
    /// <summary>
    /// 화면 캡처를 위한 오버레이 UI 및 캡처 로직을 제어하는 클래스입니다.
    /// 마우스 드래그를 통한 영역 선택 캡처 및 전체 화면 캡처 기능을 제공합니다.
    /// </summary>
    public class SnippingOverlay : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        /// <summary>선택 모드 동안 화면을 덮는 반투명 패널(선택 사각형의 부모).</summary>
        [Header("UI Overlay Settings (UI 오버레이 설정)")]
        [Tooltip("캡처 모드 시 전체 화면을 어둡게 덮는 패널 오브젝트")]
        public GameObject overlayRoot;

        /// <summary>드래그 중인 선택 영역 사각형 — localPosition/sizeDelta를 UpdateSelectionRect가 매 프레임 맞춘다.</summary>
        [Tooltip("드래그하여 선택된 영역을 표시할 RectTransform (Image 컴포넌트 포함)")]
        public RectTransform selectionRect;

        /// <summary>캡처 결과를 받을 갤러리.</summary>
        [Header("Manager References (매니저 참조)")]
        [Tooltip("캡처된 이미지를 저장하고 관리할 갤러리 매니저")]
        public CaptureGalleryManager galleryManager;

        #endregion

        #region Private Fields (비공개 필드)

        /// <summary>
        /// 현재 영역 선택 모드인지 여부
        /// </summary>
        private bool _isSelecting;

        /// <summary>영역 선택 중인가 — 선택 중의 Esc는 여기서 취소로 쓰므로 Esc 라우터(GUI/Widgets/EscapeKeyRouter, C13)가 창·말풍선을 닫지 않게 본다.</summary>
        public bool IsSelecting => _isSelecting;

        /// <summary>
        /// 드래그 시작 지점 (스크린 좌표)
        /// </summary>
        private Vector2 _dragStart;

        /// <summary>
        /// 현재 드래그 위치 (스크린 좌표)
        /// </summary>
        private Vector2 _dragCurrent;

        /// <summary>
        /// 부모 캔버스 참조 (좌표 변환용 캐싱)
        /// </summary>
        private Canvas _canvas;

        /// <summary>
        /// 선택 영역 UI의 부모 RectTransform (좌표 변환용 캐싱)
        /// </summary>
        private RectTransform _parentRect;
        
        /// <summary>키의 현재 눌림 상태(포커스 무관) — 투명 창이 포커스를 잃어도 ESC로 취소할 수 있게 Unity Input을 보완한다.</summary>
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);
        private const int VK_ESCAPE = 0x1B; // ESC 키의 가상 키 코드

        /// <summary>마지막으로 "캡처할 수 없어요" 안내를 띄운 시각(unscaledTime) — 연타해도 말풍선이 쌓이지 않게(CaptureHotkeyRules.ShouldNotice).</summary>
        private float _lastBlockedNoticeAt = float.NegativeInfinity;

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>오버레이를 끄고 좌표 변환용 캔버스·부모 RectTransform을 캐시한다. 이 씬이 뜨기 전에 눌린 핫키는 버린다
        /// (플래그는 정적이라 소프트 재시작의 인트로 동안 눌린 것이 메인 씬에서 뒤늦게 발동했다, D28).</summary>
        private void Awake()
        {
            GlobalHotkey.ShiftPausePressed = false;
            GlobalHotkey.PausePressed = false;

            // 시작 시 오버레이가 켜져있다면 강제로 끄기
            if (overlayRoot != null)
                overlayRoot.SetActive(false);

            // 선택 영역 크기 초기화 및 컴포넌트 캐싱
            if (selectionRect != null)
            {
                _canvas = selectionRect.GetComponentInParent<Canvas>();
                _parentRect = selectionRect.parent as RectTransform;
                selectionRect.sizeDelta = Vector2.zero;
            }
        }

        /// <summary>핫키 플래그 소비(판정과 무관하게 소비) → 판정(CaptureHotkeyRules): 캡처(전체 캡처 코루틴 / 선택 모드 시작)·잠금 중 조용히 버림·
        /// 이유 안내 후 버림 → 잠금이 아니고 선택 모드면 드래그·ESC 입력 처리.</summary>
        void Update()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            // 잠금 화면(LockPanel) 중에는 캡처 핫키를 무시한다 — 잠긴 채로 화면을 찍어
            // 갤러리(→채팅 첨부)에 넣는 우회 통로가 되면 안 된다.
            bool locked = IsLocked();
            if (locked && _isSelecting) CancelSelectionForLock();

            // 글로벌 핫키 플래그 확인 (GlobalHotkey 스크립트 연동) — 조건이 안 맞아도 눌림은 소비한다. 전에는 캡처할 수 없는 동안
            // 플래그가 남아, 서버가 꺼진 동안 누른 Pause가 재연결 순간 뒤늦게 선택 오버레이를 띄웠다(D28). Shift+Pause가 먼저.
            bool shift = GlobalHotkey.ShiftPausePressed;
            bool pause = !shift && GlobalHotkey.PausePressed;
            if (shift || pause)
            {
                if (shift) GlobalHotkey.ShiftPausePressed = false;   // 플래그 소비
                else GlobalHotkey.PausePressed = false;
                var server = GameManager.Instance != null ? GameManager.Instance.ServerClient : null;
                var verdict = OpenMascotAI.Layout.CaptureHotkeyRules.Judge(locked, RuntimeState.CanPressedPicture,
                                                                             server != null && server.ServerReady);
                if (verdict == OpenMascotAI.Layout.CaptureHotkeyVerdict.Capture)
                {
                    if (shift) StartCoroutine(CaptureFullDisplayCoroutine());
                    else StartSelectionMode();
                }
                else if (verdict != OpenMascotAI.Layout.CaptureHotkeyVerdict.DropSilently)
                {
                    NoticeBlocked(verdict);
                }
            }
            if (locked) return;
#else
            // (에디터/기타 플랫폼 예비 코드) - Legacy Input 사용
            if (Input.GetKeyDown(KeyCode.Pause))
            {
                bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                if (shift) StartCoroutine(CaptureFullDisplayCoroutine());
                else       StartSelectionMode();
            }
#endif

            // 선택 모드일 때 입력 처리
            if (_isSelecting)
                HandleSelectionInput();
        }

        #endregion

        #region Lock Gate (잠금 게이트)

        /// <summary>잠금 화면이 떠 있는가 — 판정 원천은 다른 게이트와 같은 LockPanel.activeSelf.</summary>
        static bool IsLocked()
        {
            var gm = GameManager.Instance;
            return gm != null && gm.ActionManager != null && gm.ActionManager.IsLockedPanelActive();
        }

        /// <summary>영역 선택 도중 잠금이 켜지면 오버레이를 걷고 선택을 버린다(캡처 없음).</summary>
        void CancelSelectionForLock()
        {
            _isSelecting = false;
            if (selectionRect != null) selectionRect.sizeDelta = Vector2.zero;
            if (overlayRoot != null) overlayRoot.SetActive(false);
        }

        /// <summary>
        /// 캡처할 수 없어 눌림을 버렸을 때 이유를 짧은 시스템 안내로 한 번 띄운다(연타는 CaptureHotkeyRules.NoticeCooldownSec 동안 한 번).
        /// 발화·대기 중이라 안내가 생략되면 다음 눌림에서 다시 시도한다.
        /// </summary>
        void NoticeBlocked(OpenMascotAI.Layout.CaptureHotkeyVerdict verdict)
        {
            DebugLog.Verbose("[Capture] 캡처 핫키 무시 — " + verdict);
            float now = Time.unscaledTime;
            if (!OpenMascotAI.Layout.CaptureHotkeyRules.ShouldNotice(now, _lastBlockedNoticeAt)) return;
            var am = GameManager.Instance != null ? GameManager.Instance.ActionManager : null;
            if (am != null && am.AnnounceText(OpenMascotAI.Layout.CaptureHotkeyRules.NoticeText(verdict)))
                _lastBlockedNoticeAt = now;
        }

        #endregion

        #region Selection Mode Logic (선택 모드 로직)

        /// <summary>
        /// 영역 선택 모드를 시작합니다. 오버레이를 활성화하고 초기 좌표를 설정합니다.
        /// </summary>
        void StartSelectionMode()
        {
            _isSelecting = true;
            
            // 현재 마우스 위치를 시작점으로 설정
            _dragStart = Input.mousePosition;
            _dragCurrent = _dragStart;

            if (overlayRoot != null)
                overlayRoot.SetActive(true);

            UpdateSelectionRect();
        }

        /// <summary>
        /// 영역 선택을 완료하고 캡처를 수행합니다.
        /// </summary>
        void FinishSelection()
        {
            _isSelecting = false;

            if (overlayRoot != null)
                overlayRoot.SetActive(false);
            
            Rect selection = GetSelectionRect(_dragStart, _dragCurrent);

            // 너무 작은 영역(2x2 미만)은 무시
            if (selection.width < 2f || selection.height < 2f)
                return;

            StartCoroutine(CaptureSelectionCoroutine(selection));
        }

        /// <summary>
        /// 영역 선택을 취소합니다. (ESC 키 등)
        /// </summary>
        void CancelSelection()
        {
            _isSelecting = false;

            if (overlayRoot != null)
                overlayRoot.SetActive(false);
            
            if (selectionRect != null)
            {
                selectionRect.sizeDelta = Vector2.zero;
            }
        }

        #endregion

        #region Input Handling (입력 처리)

        /// <summary>
        /// 선택 모드 중 마우스 및 키보드 입력을 처리합니다.
        /// </summary>
        void HandleSelectionInput()
        {
            // 좌클릭 시작 (Down) - 드래그 시작점 재설정
            if (Input.GetMouseButtonDown(0))
            {
                _dragStart = Input.mousePosition;
                _dragCurrent = _dragStart;
                UpdateSelectionRect();
            }

            // 좌클릭 유지 (Press) - 드래그 중
            if (Input.GetMouseButton(0))
            {
                _dragCurrent = Input.mousePosition;
                UpdateSelectionRect();
            }

            // 좌클릭 뗌 (Up) - 선택 완료
            if (Input.GetMouseButtonUp(0))
            {
                _dragCurrent = Input.mousePosition;
                FinishSelection();
            }

            // ESC 키 - 취소 (Unity 포커스 + 백그라운드 글로벌 감지 모두 적용)
            // GetAsyncKeyState(VK_ESCAPE) & 0x8000 은 키가 현재 눌려있는지를 확인합니다.
            if (Input.GetKeyDown(KeyCode.Escape) || (GetAsyncKeyState(VK_ESCAPE) & 0x8000) != 0)
            {
                CancelSelection();
            }
        }

        #endregion

        #region UI Update & Calculation (UI 업데이트 및 계산)

        /// <summary>
        /// 두 점(시작점, 끝점)을 기준으로 Rect 영역을 계산합니다.
        /// </summary>
        static Rect GetSelectionRect(Vector2 a, Vector2 b)
        {
            float xMin = Mathf.Min(a.x, b.x);
            float yMin = Mathf.Min(a.y, b.y);
            float width = Mathf.Abs(a.x - b.x);
            float height = Mathf.Abs(a.y - b.y);
            return new Rect(xMin, yMin, width, height);
        }

        /// <summary>
        /// 선택 영역 UI(RectTransform)의 위치와 크기를 업데이트합니다.
        /// </summary>
        void UpdateSelectionRect()
        {
            if (selectionRect == null || _parentRect == null)
                return;

            if (_canvas == null)
                _canvas = selectionRect.GetComponentInParent<Canvas>();

            Camera cam = null;
            // Screen Space - Overlay가 아닌 경우 카메라 필요
            if (_canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                cam = _canvas.worldCamera;

            // 스크린 좌표(마우스)를 부모 RectTransform의 로컬 좌표로 변환
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_parentRect, _dragStart, cam, out var localStart);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_parentRect, _dragCurrent, cam, out var localCurrent);

            Rect r = GetSelectionRect(localStart, localCurrent);

            // Pivot에 따른 위치 보정
            // r.position은 Rect의 좌하단(min) 좌표.
            // selectionRect.localPosition은 Pivot 위치 기준이므로 보정 필요.
            selectionRect.localPosition = r.position + Vector2.Scale(selectionRect.pivot, r.size);
            selectionRect.sizeDelta = r.size;
        }

        #endregion

        #region Capture Coroutines (캡처 코루틴)

        /// <summary>
        /// 선택된 영역을 캡처하는 코루틴입니다.
        /// Unity 좌표계를 Windows 스크린 좌표계로 변환하여 캡처를 수행합니다.
        /// </summary>
        /// <param name="selection">선택된 영역 (Unity Screen 좌표계)</param>
        IEnumerator CaptureSelectionCoroutine(Rect selection)
        {
            // UI 갱신 대기 (한 프레임)
            yield return null;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            // Unity 게임 뷰 해상도
            int unityW = Screen.width;
            int unityH = Screen.height;

            // 실제 창이 덮는 모니터의 해상도·가상 데스크톱 원점 (미지정 시 주 모니터 = 종전 동작)
            int originX = 0, originY = 0, sysW, sysH;
            if (DesktopCapture.TryGetTargetMonitorRect(out int monLeft, out int monTop, out int monW, out int monH))
            {
                originX = monLeft; originY = monTop; sysW = monW; sysH = monH;
            }
            else
            {
                sysW = DesktopCapture.PrimaryWidth;
                sysH = DesktopCapture.PrimaryHeight;
            }

            // 해상도 비율 보정 (DPI 스케일링 대응 등)
            float scaleX = (float)sysW / unityW;
            float scaleY = (float)sysH / unityH;

            // Unity 좌표계 (좌하단 원점)
            float xMinU = selection.xMin;
            float yMinU = selection.yMin;
            float xMaxU = selection.xMax;
            float yMaxU = selection.yMax;

            // 윈도우 좌표계 (좌상단 원점)로 변환
            int screenX      = originX + Mathf.RoundToInt(xMinU * scaleX);
            int captureWidth = Mathf.RoundToInt((xMaxU - xMinU) * scaleX);

            // Unity의 위쪽 경계(yMaxU)가 윈도우에서의 시작 Y가 됨 (Y축 반전)
            int screenY       = originY + Mathf.RoundToInt(sysH - (yMaxU * scaleY));
            int captureHeight = Mathf.RoundToInt((yMaxU - yMinU) * scaleY);

            if (captureWidth <= 0 || captureHeight <= 0)
                yield break;

            // 실제 화면 캡처 수행 — 보관·전송본은 긴 변 GalleryMaxLongSide 이하(P31)
            Texture2D tex = DesktopCapture.CaptureRegion(
                screenX,
                screenY,
                captureWidth,
                captureHeight,
                DesktopCapture.GalleryMaxLongSide
            );

            if (tex != null)
            {
                // 갤러리에 캡처 이미지 추가
                if (galleryManager != null)
                {
                    galleryManager.AddCapture(tex);
                }
                
                DebugLog.Verbose(
                    $"Capture selection: UnityRect={selection} → " +
                    $"Screen({screenX},{screenY},{captureWidth},{captureHeight})"
                );
            }
#else
            yield break;
#endif
        }

        /// <summary>
        /// 전체 화면을 캡처하는 코루틴입니다.
        /// </summary>
        IEnumerator CaptureFullDisplayCoroutine()
        {
            yield return null;

            Texture2D tex = DesktopCapture.CaptureFullPrimaryDisplay(DesktopCapture.GalleryMaxLongSide);   // 보관·전송본 긴 변 상한(P31)
            if (tex != null)
            {
                if (galleryManager != null)
                    galleryManager.AddCapture(tex);
            }
        }

        #endregion
    }
}
#endif

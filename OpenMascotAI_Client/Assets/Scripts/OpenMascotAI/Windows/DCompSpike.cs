using System;
using System.Collections;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace OpenMascotAI.Windows
{
    /// <summary>
    /// DirectComposition 투명 창 스파이크(2026-09-10) — 실행 인자 <c>-dcompspike</c>로만 켜진다(UiRuntimeBootstrap).
    /// 메인 카메라를 알파 포함 RenderTexture로 돌리고, OmaDComp 플러그인이 그 텍스처를 별도 최상위 창의
    /// 플립 모델 컴포지션 스왑체인(premultiplied)으로 매 프레임 복사·Present한다. Unity 창은 숨긴다(백버퍼엔 아무것도 안 그려져
    /// 검은 창이 되므로). 입력은 범위 밖 — 스파이크 창은 전부 클릭 투과.
    /// 5초마다 통계(Present 횟수·Unity 렌더 프레임·오류)를 Player.log에 남긴다.
    /// </summary>
    public class DCompSpike : MonoBehaviour
    {
        [DllImport("OmaDComp")] static extern int OmaDComp_Create(int x, int y, int w, int h);
        [DllImport("OmaDComp")] static extern void OmaDComp_SetSource(IntPtr d3d11Texture2D);
        [DllImport("OmaDComp")] static extern IntPtr OmaDComp_GetRenderEventFunc();
        [DllImport("OmaDComp")] static extern void OmaDComp_Destroy();
        [DllImport("OmaDComp")] static extern void OmaDComp_GetStats(out int presented, out int lastHr, out int mismatch);
        [DllImport("OmaDComp")] static extern int OmaDComp_GetLastError(StringBuilder buf, int size);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        const int SwHide = 0, SwShowNoActivate = 4;

        public static bool Requested => Array.IndexOf(Environment.GetCommandLineArgs(), "-dcompspike") >= 0;

        RenderTexture _rt, _flip; Camera _cam; IntPtr _evt; IntPtr _unityHwnd;
        bool _running; int _lastPresented, _lastRendered; float _nextLog;

        IEnumerator Start()
        {
            yield return new WaitForSeconds(3f);   // 캐릭터 로드·창 스타일 적용 뒤
            _cam = Camera.main;
            if (_cam == null) { Debug.LogError("[DCompSpike] Camera.main 없음"); yield break; }
            _unityHwnd = TransparentApp.MainWindowHandle;
            if (_unityHwnd == IntPtr.Zero) { Debug.LogError("[DCompSpike] 창 핸들 없음(에디터?)"); yield break; }
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Direct3D11)
            { Debug.LogError("[DCompSpike] D3D11 아님: " + SystemInfo.graphicsDeviceType); yield break; }

            int w = Screen.width, h = Screen.height;
            int x = 0, y = 0;
            if (MonitorInterop.TryGetMonitorRects(_unityHwnd, out var mon, out _)) { x = mon.Left; y = mon.Top; }

            _rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "DCompSpikeRT", antiAliasing = 1 };
            _rt.Create();
            // Unity는 D3D11에서 RT를 위아래 뒤집힌 규약으로 그린다(백버퍼와 반대) — 스왑체인에 그대로 복사하면 캐릭터가 거꾸로 선다
            // (2026-09-10 1차 실측). 넘기기 전에 세로 뒤집기 블릿 한 번(전체 화면 1회, 저렴).
            _flip = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { name = "DCompSpikeFlip", antiAliasing = 1 };
            _flip.Create();
            _cam.targetTexture = _rt;
            yield return new WaitForEndOfFrame();   // RT가 실제로 만들어진 뒤 네이티브 포인터를 읽는다

            int hr = OmaDComp_Create(x, y, w, h);
            if (hr != 0)
            {
                var sb = new StringBuilder(256); OmaDComp_GetLastError(sb, sb.Capacity);
                Debug.LogError($"[DCompSpike] Create 실패 hr=0x{hr:X8}: {sb}");
                _cam.targetTexture = null; yield break;
            }
            OmaDComp_SetSource(_flip.GetNativeTexturePtr());
            _evt = OmaDComp_GetRenderEventFunc();
            ShowWindow(_unityHwnd, SwHide);
            _running = true;
            Debug.Log($"[DCompSpike] 시작 — 창 ({x},{y}) {w}x{h}, RT {_rt.graphicsFormat}, Unity 창 숨김. 색공간 {QualitySettings.activeColorSpace}");
            _nextLog = Time.unscaledTime + 5f; _lastRendered = Time.renderedFrameCount;

            while (true)
            {
                yield return new WaitForEndOfFrame();
                Graphics.Blit(_rt, _flip, new Vector2(1f, -1f), new Vector2(0f, 1f));   // 세로 뒤집기
                GL.IssuePluginEvent(_evt, 1);
                if (Time.unscaledTime >= _nextLog)
                {
                    OmaDComp_GetStats(out int presented, out int lastHr, out int mismatch);
                    int dp = presented - _lastPresented, dr = Time.renderedFrameCount - _lastRendered;
                    Debug.Log($"[DCompSpike] 5s: present {dp}회({dp / 5f:0.#}/s) unity 렌더 {dr}f({dr / 5f:0.#}/s) lastHr=0x{lastHr:X8} mismatch={mismatch} fps={1f / Time.unscaledDeltaTime:0.#}");
                    _lastPresented = presented; _lastRendered = Time.renderedFrameCount; _nextLog += 5f;
                }
            }
        }

        void OnDestroy()
        {
            if (!_running) return;
            _running = false;
            OmaDComp_Destroy();
            if (_cam != null) _cam.targetTexture = null;
            if (_unityHwnd != IntPtr.Zero) ShowWindow(_unityHwnd, SwShowNoActivate);
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
            if (_flip != null) { _flip.Release(); Destroy(_flip); }
        }
    }
}

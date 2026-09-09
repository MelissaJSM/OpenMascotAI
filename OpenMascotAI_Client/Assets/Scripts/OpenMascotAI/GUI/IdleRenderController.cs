using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using OpenMascotAI.Windows;
using UnityEngine;

namespace OpenMascotAI.GUI
{
    /// <summary>
    /// 유휴 렌더 절감(2026-09-10 투명화 검토 권장 2): 마우스가 캐릭터·UI 위에 없고(윈도우 집중 모드) 창이 하나도 안 열려 있고
    /// 답변 중도 아니면 프레임 제한을 IdleRenderRules.IdleFps(30)로 낮춘다(vSync 0 + targetFrameRate). 바빠지는 프레임에 즉시
    /// 사용자 값(설정의 vSync·프레임 제한)으로 되돌린다. 판정은 IdleRenderRules(순수)가 한다.
    ///
    /// 사용자 값은 "바쁜 상태에서 보이는 현재 값"을 매 프레임 기억하는 방식으로 잡는다 — 그래픽 설정 변경은 설정창(=바쁨)에서만
    /// 일어나므로 유휴 진입 직전 값이 항상 사용자 값이다. OnDemandRendering을 쓰지 않는 이유는 IdleRenderRules 주석 참고.
    /// </summary>
    public class IdleRenderController : MonoBehaviour
    {
        public TransparentApp App;             // null 허용(에디터) — 그땐 항상 "집중 모드"로 간주해 절감하지 않는다
        public PanelManager Panels;            // null 허용
        public ServerClient Server;            // null 허용

        /// <summary>지금 유휴 절감이 걸려 있는가(디버그 탭 표시용).</summary>
        public bool Throttled { get; private set; }

        /// <summary>디버그 탭 표시용 단일 인스턴스(설치기가 하나만 만든다).</summary>
        public static IdleRenderController Instance { get; private set; }

        /// <summary>실행 인자 -noidlerender: 절감을 끈다(전후 비교 측정용).</summary>
        static readonly bool Disabled = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noidlerender") >= 0;

        int _userVsync = -1, _userTarget = -1;   // 유휴 진입 직전의 사용자 값(-1 = 아직 모름)
        bool _loggedOnce, _probeLogged, _probe2Logged; int _probeFrame; float _probeAt;

        void OnEnable() { Instance = this; if (Disabled) Debug.Log("[IdleRender] -noidlerender — 유휴 렌더 절감 꺼짐"); }
        void OnDisable() { Restore(); if (Instance == this) Instance = null; }

        void Update()
        {
            bool programFocus = App == null || Application.isEditor || App.IsProgramFocus;
            bool anyPanel = Panels != null && AnyPanelOpen(Panels);
            bool answering = Server != null && Server.HasActiveAnswer;
            bool busy = Disabled || IdleRenderRules.IsBusy(programFocus, anyPanel, answering);

            if (!Throttled)
            {
                // 바쁜 동안 보이는 값이 곧 사용자 값 — 매 프레임 갱신(설정창에서 바꾼 값을 그대로 따라간다)
                _userVsync = QualitySettings.vSyncCount; _userTarget = Application.targetFrameRate;
                double refresh = Screen.currentResolution.refreshRateRatio.value;
                double baseFps = IdleRenderRules.BaseFps(_userVsync, refresh, _userTarget);
                if (IdleRenderRules.ShouldThrottle(busy, baseFps))
                {
                    Throttled = true;
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = IdleRenderRules.IdleFps;
                    string line = $"[IdleRender] 유휴 진입 → {IdleRenderRules.IdleFps}fps (사용자 값 vsync {_userVsync}, target {_userTarget}, base {baseFps:0.#}fps)";
                    if (!_loggedOnce) { _loggedOnce = true; Debug.Log(line); }   // Player.log엔 최초 1회만(마우스 왕복 스팸 방지)
                    else OpenMascotAI.Diagnostics.DebugLog.Verbose(line);
                }
            }
            else if (busy)
            {
                Restore();
                OpenMascotAI.Diagnostics.DebugLog.Verbose("[IdleRender] 복귀 (" + (programFocus ? "집중" : anyPanel ? "창" : "답변") + ")");
            }
            else if (QualitySettings.vSyncCount != 0 || Application.targetFrameRate != IdleRenderRules.IdleFps)
            {
                // 유휴 중에 누군가(설정 적용 등) 프레임 제한을 바꿨다 — 그 값을 새 사용자 값으로 삼고 절감을 다시 건다
                Throttled = false;
            }

            if (Time.unscaledTime > 20f && !_probeLogged)   // 기동 진단: 20초 뒤 판정 근거 1회(Player.log)
            {
                _probeLogged = true; _probeFrame = Time.frameCount; _probeAt = Time.unscaledTime;
                Debug.Log($"[IdleRender] probe focus={programFocus} panels={OpenPanels()} answering={answering} throttled={Throttled} vsync={QualitySettings.vSyncCount} target={Application.targetFrameRate}");
            }
            else if (_probeLogged && !_probe2Logged && Time.unscaledTime > _probeAt + 10f)   // 실제 루프 fps(10초 평균) 1회
            {
                _probe2Logged = true;
                Debug.Log($"[IdleRender] 10s 실측 {(Time.frameCount - _probeFrame) / (Time.unscaledTime - _probeAt):0.#}fps throttled={Throttled}");
            }
        }

        void Restore()
        {
            if (!Throttled) return;
            Throttled = false;
            if (_userVsync >= 0) QualitySettings.vSyncCount = _userVsync;
            Application.targetFrameRate = _userTarget;
        }

        /// <summary>창이 열려 있는가 — 상태 패널(StatusPanel)은 항상 켜져 있는 HUD라 제외한다(포함하면 유휴가 영원히 안 온다, 2026-09-10 실측).</summary>
        static bool AnyPanelOpen(PanelManager pm)
        {
            var list = pm.Panels;
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (i == (int)UISettingEnums.PanelsEnum.StatusPanel) continue;
                if (list[i] != null && list[i].activeSelf) return true;
            }
            return false;
        }

        string OpenPanels()
        {
            if (Panels == null || Panels.Panels == null) return "-";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < Panels.Panels.Count; i++)
                if (Panels.Panels[i] != null && Panels.Panels[i].activeSelf) sb.Append(i).Append(':').Append(Panels.Panels[i].name).Append(' ');
            return sb.Length == 0 ? "none" : sb.ToString();
        }
    }
}

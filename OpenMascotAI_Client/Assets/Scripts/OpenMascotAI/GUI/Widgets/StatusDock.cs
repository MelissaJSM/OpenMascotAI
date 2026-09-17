// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/StatusDock.cs
// 상태등 4개를 작업표시줄 위 좌/우 하단에 가로로 도킹하는 배치 컴포넌트. 좌/우 설정·해상도·작업 영역(WorkAreaProvider)
// 변화를 LateUpdate에서 감지해 재배치하고, 좌표는 Layout/StatusDockMath(순수)가 푼다. 색은 StatusLights가 맡는다.
// UiRuntimeBootstrap.Core가 Host에 붙이고 Lights를 배선한 뒤 Apply로 첫 배치를 즉시 요청한다.
// EN: Docks the four status lights above the taskbar at the bottom-left/right. Re-solves on side/resolution/
//     work-area changes (math in StatusDockMath); colors are StatusLights' job. Installed by UiRuntimeBootstrap.Core.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using OpenMascotAI.Windows;
using UnityEngine;
using S = OpenMascotAI.Settings.SettingsService;

using OpenMascotAI.Windows.Display;
namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>
    /// 상태등을 화면 좌/우 하단에 상시 도킹. misc.statusDockLeft 변경(트레이
    /// 토글) 및 해상도 변경을 감지해 즉시 재배치한다. 좌표 계산은 StatusDockMath(순수).
    /// 전제: 설치기가 상태등 4개를 NormalizeRect(pivot/anchor (0,0))로 정규화 후 Lights 배선.
    /// </summary>
    public class StatusDock : MonoBehaviour
    {
        /// <summary>작업 영역 재조회 간격(초) — 작업표시줄 위치·자동 숨김은 언제든 바뀐다.</summary>
        const float WorkAreaPollSeconds = 1f;

        /// <summary>배치할 상태등 RectTransform들(StatusPanel 자식, pivot/anchor (0,0) 정규화 전제). 첫 항목의 rect 크기를 셀 크기로 쓴다.</summary>
        public RectTransform[] Lights; // 상태등 4개 (StatusPanel 자식들)
        bool _lastLeft;
        int _lastW, _lastH;
        Rect _lastArea;
        float _nextAreaPoll;          // 다음 작업 영역 재조회 시각(unscaledTime)

        /// <summary>좌/우·해상도가 바뀌었거나 폴링 주기가 돌아왔을 때만 작업 영역을 조회하고, 실제로 달라졌을 때만 재배치한다.</summary>
        void LateUpdate()
        {
            bool left = S.Current.misc.statusDockLeft;
            bool moved = left != _lastLeft || Screen.width != _lastW || Screen.height != _lastH;

            // 작업표시줄이 숨겨지거나 자리를 옮기면 도킹 위치도 따라가야 한다. 매 프레임
            // 물어볼 일은 아니라 주기적으로만 확인한다.
            if (!moved && Time.unscaledTime < _nextAreaPoll) return;
            _nextAreaPoll = Time.unscaledTime + WorkAreaPollSeconds;

            var area = WorkAreaProvider.Get(Screen.width, Screen.height);
            if (!moved && area == _lastArea) return;

            _lastLeft = left; _lastW = Screen.width; _lastH = Screen.height;
            ApplyInternal(left, area);   // 위에서 이미 조회한 area를 재사용 — 한 프레임에 WorkAreaProvider.Get을 두 번 부르지 않는다(A10)
        }

        /// <summary>외부(부팅 초기화)에서 첫 배치를 즉시 1회 요청할 때만 자체 조회한다.</summary>
        public void Apply(bool left) => ApplyInternal(left, WorkAreaProvider.Get(Screen.width, Screen.height));

        /// <summary>주어진 작업 영역 기준으로 StatusDockMath가 푼 위치를 각 상태등의 스크린 position에 찍는다(스케일은 1로 고정).</summary>
        void ApplyInternal(bool left, Rect area)
        {
            if (Lights == null || Lights.Length == 0) return;
            var cell = Lights[0].rect.size;
            // 4차 공사(R9): 세로 스택 → 작업표시줄 위 가로 나열로 변경.
            // 기준은 화면이 아니라 작업 영역 — 창이 화면 전체를 덮어서, 화면 바닥에 붙이면
            // 상태등이 작업표시줄 위에 겹쳐 그려진다(실측).
            _lastArea = area;
            var rects = StatusDockMath.SolveHorizontal(Lights.Length, cell,
                _lastArea, left, UiTheme.DockMargin, UiTheme.DockSpacing);
            for (int i = 0; i < Lights.Length && i < rects.Length; i++)
            {
                Lights[i].localScale = Vector3.one;
                Lights[i].position = new Vector3(rects[i].x, rects[i].y, 0f); // pivot(0,0) 전제 — 설치기가 정규화
            }
        }
    }
}

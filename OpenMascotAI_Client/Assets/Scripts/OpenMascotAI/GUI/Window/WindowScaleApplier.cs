// ──────────────────────────────────────────────────────────────────────────────
// GUI/Window/WindowScaleApplier.cs
// 창 배율(보고서 C15) 적용 지점 — 설정 기타 탭 "창 배율 100/125/150%"(misc.windowScalePercent)를 설정·로그·매핑 창과 컨텍스트 메뉴의 루트 스케일에만
// 곱한다(캐릭터·말풍선·상태등·캡처 오버레이·팝업 딤은 그대로). UiRuntimeBootstrap.Windows가 창 셋을 Register하고 부팅 때·설정 확인(SettingsCommitted)
// 때 ApplyFromSettings를 부른다 — 열린 창은 그 자리에서 다시 배치되고(화면 밖으로 안 나가게 클램프), 닫힌 창은 다음에 열 때 같은 계산을 한다.
// 배율 계산(화면에 들어가는 배율·크기·위치)은 DraggableWindow·WindowResizeGrip·WindowAnimator가 Layout/WindowScaleRule로 한다.
// EN: Applies the window-scale setting (C15) to the root scale of the settings/log/mapping windows and the context menu only.
//     Windows are registered by UiRuntimeBootstrap.Windows; ApplyFromSettings runs at boot and after settings are confirmed.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.GUI.Window
{
    /// <summary>창 배율 적용(정적) — 등록한 창과 컨텍스트 메뉴에 같은 요청 배율을 준다.</summary>
    public static class WindowScaleApplier
    {
        /// <summary>등록한 창(설정·로그·매핑). 씬 재로드(소프트 재시작)로 파괴된 창은 다음 적용 때 걸러진다(Unity null).</summary>
        static readonly List<DraggableWindow> s_windows = new List<DraggableWindow>();

        /// <summary>지금 요청 배율(1·1.25·1.5) — 창마다 화면에 들어가게 줄여 쓸 수 있다(DraggableWindow.UiScale).</summary>
        public static float Requested { get; private set; } = 1f;

        /// <summary>창을 등록하고 지금 배율을 곧바로 준다(같은 창을 두 번 등록하지 않는다).</summary>
        public static void Register(DraggableWindow window)
        {
            if (window == null) return;
            s_windows.RemoveAll(w => w == null);
            if (!s_windows.Contains(window)) s_windows.Add(window);
            window.ApplyUiScale(Requested);
        }

        /// <summary>저장된 설정(Current)의 창 배율로 적용한다 — 부팅·설정 확인 뒤. 설정이 없으면 100%.</summary>
        public static void ApplyFromSettings()
        {
            var s = SettingsService.Current;
            Apply(WindowScaleModel.Factor(s != null && s.misc != null ? s.misc.windowScalePercent : WindowScaleModel.DefaultPercent));
        }

        /// <summary>요청 배율을 바꾸고 등록한 창 전부와 컨텍스트 메뉴(다음에 여는 메뉴부터)에 준다. 바뀐 경우에만 로그 한 줄.</summary>
        public static void Apply(float factor)
        {
            if (float.IsNaN(factor) || factor <= 0f) factor = 1f;
            bool changed = !Mathf.Approximately(factor, Requested);
            Requested = factor;
            OpenMascotAI.GUI.Widgets.ContextMenu.UiScale = factor;
            s_windows.RemoveAll(w => w == null);
            foreach (var w in s_windows) w.ApplyUiScale(factor);
            if (changed) Debug.Log($"[WindowScale] 창 배율 {Mathf.RoundToInt(factor * 100f)}% 적용 — 창 {s_windows.Count}개");   // loc-ignore 진단 로그
        }
    }
}

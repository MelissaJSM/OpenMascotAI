// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/NavRailSelection.cs
// 설정창 NavRail의 "선택됨" 마커 동기화(씬 직렬화 컴포넌트). UiRuntimeBootstrap.Tabs가 탭 버튼 onClick에
// Select(index)를 걸고, 창이 다시 켜질 때는 OnEnable이 0번(Live2D)으로 되돌린다. Markers는 탭 베이커들이 채운다.
// EN: Keeps the NavRail "selected" marker in sync with the active settings tab. Select is wired by
//     UiRuntimeBootstrap.Tabs; OnEnable resets to tab 0. Markers are filled by the tab bakers.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>
    /// NavRail 선택 표시 동기화. OnTab* 코드 배선(onClick)에서 Select가 갱신하고,
    /// 창이 다시 열릴 때는 OnEnable이 Live2D(0)로 리셋 — SettingController.OnSettings가
    /// 열 때마다 TabUpdate(Live2D)로 초기화하는 기존 동작과 일치시킨다.
    /// (씬 직렬화 대상 — 전용 파일 필수 (5차 T3).)
    /// </summary>
    public class NavRailSelection : MonoBehaviour
    {
        // 베이크 가능하도록 직렬화 배열로 전환 (5차 T3) — List는 SerializeField라도
        // Unity가 인스펙터 확장 없인 다루기 까다롭고, 여기선 빌더가 채운 뒤 고정 크기라
        // 배열이 자연스럽다.
        /// <summary>탭 순서대로 놓인 "Selected" 마커 오브젝트. 길이는 SettingTabOrderBaker.TabCount와 같아야 한다(베이커 SelfCheck).</summary>
        public GameObject[] Markers = new GameObject[0];

        /// <summary>창이 켜질 때마다 첫 탭(Live2D) 마커로 리셋 — SettingController.OnSettings의 TabUpdate(Live2D)와 짝.</summary>
        void OnEnable()
        {
            Select(0);
        }

        /// <summary>index번 마커만 켜고 나머지는 끈다. 범위 밖 index면 전부 꺼진다.</summary>
        public void Select(int index)
        {
            for (int i = 0; i < Markers.Length; i++)
                if (Markers[i] != null) Markers[i].SetActive(i == index);
        }
    }
}

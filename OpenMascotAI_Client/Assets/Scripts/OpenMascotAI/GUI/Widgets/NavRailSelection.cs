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
        public GameObject[] Markers = new GameObject[0];

        void OnEnable()
        {
            Select(0);
        }

        public void Select(int index)
        {
            for (int i = 0; i < Markers.Length; i++)
                if (Markers[i] != null) Markers[i].SetActive(i == index);
        }
    }
}

using UnityEngine;

namespace OpenMascotAI.GUI.Bootstrap
{
    /// <summary>UiRuntimeBootstrap의 공용 탐색 헬퍼 — 자식 rect/이름/폰트 찾기와 PanelManager 슬롯 조회 부분(partial).</summary>
    public static partial class UiRuntimeBootstrap
    {
        static RectTransform FindRect(RectTransform root, string childName)
        {
            var t = root.Find(childName);
            if (t == null)
            {
                Debug.LogError($"[UiBootstrap] '{childName}'를 TotalCanvas에서 찾지 못함");
                return null;
            }
            return (RectTransform)t;
        }

        /// <summary>비활성 자식까지 이름으로 찾는다 — 직계 Find는 카드 안쪽을 못 본다.</summary>
        static Transform FindByName(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        /// <summary>런타임 TMP 기본 폰트엔 한글이 없다 — 창 안의 기존 라벨에서 차용.</summary>
        static TMPro.TMP_FontAsset FindFontIn(Transform root)
        {
            foreach (var t in root.GetComponentsInChildren<TMPro.TMP_Text>(true))
                if (t.font != null) return t.font;
            return null;
        }

        static GameObject PanelGo(PanelManager pm, int panelIndex)
        {
            if (pm.Panels == null || panelIndex < 0 || panelIndex >= pm.Panels.Count) return null;
            return pm.Panels[panelIndex];
        }
    }
}

// ──────────────────────────────────────────────────────────────────────────────
// GUI/Bootstrap/UiRuntimeBootstrap.Utils.cs
// UiRuntimeBootstrap의 탐색 헬퍼 조각 — 캔버스 직계 rect 찾기(FindRect), 비활성 포함 이름 탐색(FindByName),
// 한글 폰트 차용(FindFontIn), PanelManager 슬롯 조회(PanelGo). 다른 조각들이 공용으로 쓴다.
// EN: Lookup helpers shared by the other bootstrap slices — child rect by name, deep name search including
//     inactive objects, Korean-capable font borrowing, and PanelManager slot access.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.GUI.Bootstrap
{
    /// <summary>UiRuntimeBootstrap의 공용 탐색 헬퍼 — 자식 rect/이름/폰트 찾기와 PanelManager 슬롯 조회 부분(partial).</summary>
    public static partial class UiRuntimeBootstrap
    {
        /// <summary>root 직계 자식을 이름으로 찾아 RectTransform으로 돌려준다. 없으면 오류 로그 후 null(위성 UI 필수 참조라 무성 실패 금지).</summary>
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

        /// <summary>PanelManager.Panels[panelIndex]를 범위 가드와 함께 돌려준다(범위 밖·미배선이면 null).</summary>
        static GameObject PanelGo(PanelManager pm, int panelIndex)
        {
            if (pm.Panels == null || panelIndex < 0 || panelIndex >= pm.Panels.Count) return null;
            return pm.Panels[panelIndex];
        }
    }
}

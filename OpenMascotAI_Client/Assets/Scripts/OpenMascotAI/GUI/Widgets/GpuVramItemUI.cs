using OpenMascotAI.Layout;
using OpenMascotAI.Server;
using TMPro;
using UnityEngine;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>서버 그래픽카드 카드의 GPU 한 행(Vram.prefab, ServerGpuCardBaker가 굽는다 — 스펙 2026-09-09 §4-3).
    /// 1줄: "GPU 0 · 이름" / "44.8 / 47.4 GB · 부하 37%", 2줄: 용도 태그. 색은 프리팹 토큰 고정 —
    /// 옛 80% 경고색 규칙은 LLM 서버가 모델을 올려 두는 정상 상태를 늘 붉게 만들어 삭제했다.
    /// 옛 ApplyDarkSkin(민무늬 배경 교체)도 삭제 — 새 프리팹엔 배경 Image가 없다(카드 배경 위 글자만).</summary>
    public class GpuVramItemUI : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI usageText;
        [SerializeField] private TextMeshProUGUI rolesText;

        public void UpdateView(GpuInfo info)
        {
            if (info == null) return;
            if (titleText != null) titleText.text = GpuCardFormat.Title(info.gpu_id, info.gpu_name);
            if (usageText != null) usageText.text = GpuCardFormat.Usage(info.gpu_used, info.gpu_total, info.gpu_load);
            if (rolesText != null) rolesText.text = GpuCardFormat.Roles(info.gpu_roles);
        }
    }
}

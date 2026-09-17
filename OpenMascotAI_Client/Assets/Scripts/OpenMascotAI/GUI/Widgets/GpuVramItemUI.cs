// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/GpuVramItemUI.cs
// 서버 그래픽카드 카드의 GPU 한 행(Vram.prefab)에 붙는 뷰. SaveController의 GPU 카드 갱신이 서버 gpu_info의
// GpuInfo를 UpdateView로 넘기면 문구(GpuCardFormat)를 세 TMP에 쓴다. 프리팹·필드 배선은 ServerGpuCardBaker.
// EN: View for one GPU row in the server GPU card. SaveController pushes a GpuInfo via UpdateView;
//     text formatting is delegated to GpuCardFormat, prefab wiring to ServerGpuCardBaker.
// ──────────────────────────────────────────────────────────────────────────────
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
        /// <summary>1줄 왼쪽 — "GPU n · 이름".</summary>
        [SerializeField] private TextMeshProUGUI titleText;
        /// <summary>1줄 오른쪽 — "사용 / 전체 GB · 부하 %".</summary>
        [SerializeField] private TextMeshProUGUI usageText;
        /// <summary>2줄 — 용도 태그(LLM·TTS·ASR 등, gpu_roles).</summary>
        [SerializeField] private TextMeshProUGUI rolesText;

        /// <summary>서버가 보낸 GPU 정보 하나로 세 줄을 다시 쓴다. null이면 아무것도 바꾸지 않는다(미배선 TMP는 건너뜀).</summary>
        public void UpdateView(GpuInfo info)
        {
            if (info == null) return;
            if (titleText != null) titleText.text = GpuCardFormat.Title(info.gpu_id, info.gpu_name);
            if (usageText != null) usageText.text = GpuCardFormat.Usage(info.gpu_used, info.gpu_total, info.gpu_load);
            if (rolesText != null) rolesText.text = GpuCardFormat.Roles(info.gpu_roles);
        }
    }
}

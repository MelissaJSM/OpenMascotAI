using OpenMascotAI.Layout;
using OpenMascotAI.Status;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI
{
    /// <summary>
    /// 개별 GPU의 VRAM 사용량 및 정보를 UI에 표시하는 클래스입니다.
    /// 프리팹에 부착되어 리스트 형태로 생성될 때 사용됩니다.
    /// </summary>
    public class GpuVramItemUI : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        [Tooltip("GPU ID를 표시할 텍스트 (예: GPU 0)")]
        [SerializeField] private TextMeshProUGUI vramText;

        [Tooltip("VRAM 사용량을 표시할 텍스트 (예: 2048 / 8192MB)")]
        [SerializeField] private TextMeshProUGUI vramValueText;

        [Tooltip("GPU 모델명을 표시할 텍스트")]
        [SerializeField] private TextMeshProUGUI gpuNameText;

        #endregion

        #region Public Methods (공개 메서드)

        /// <summary>
        /// 런타임 생성 행에 다크 스킨 적용 (5차 T9 — RuntimeReskinner.ApplyPanelLight에서 이관).
        ///
        /// 왜 이관했나: 다른 UI는 T6에서 씬에 다크로 베이크됐지만 이 행은 Vram.prefab을
        /// 런타임 Instantiate하는 유일 경로라 베이크가 닿지 않는다. 구 범용 리스키너가
        /// 이 프리팹에서 실제로 하던 일은 실측상 한 갈래뿐이었다:
        ///  - Selectable 0개 → 컨트롤 팔레트 처리는 no-op,
        ///  - TMP 3종의 색은 바로 아래 UpdateView가 매 갱신마다 토큰으로 덮음,
        ///  - 남는 것은 "민무늬 배경 Image → 라운드 컨트롤 + Surface" 뿐.
        /// 그래서 그 갈래만 여기로 옮기고 범용 리스키너는 폐기했다.
        ///
        /// 멱등 — 적용 후에는 스프라이트가 절차 생성물(민무늬 목록에 없음)이라 재적용 시 통과.
        /// </summary>
        public void ApplyDarkSkin()
        {
            var control = UiSprites.RoundedControl;
            if (control == null) return; // 방어적 관례 (실제 null 경로 없음)
            foreach (var img in GetComponentsInChildren<Image>(true))
            {
                if (img.transform == transform) continue; // 루트는 히트/레이아웃 전용
                if (img.color.a < 0.1f) continue;         // 투명 = 히트 전용이라 보존
                if (!IsPlainBackdrop(img.sprite)) continue; // 그림 아이콘은 보존
                img.sprite = control;
                img.type = Image.Type.Sliced;
                img.color = UiTheme.Surface;
            }
        }

        /// <summary>민무늬 배경 스프라이트만 true (구 RuntimeReskinner.BackdropKind의 Card 집합).
        /// null 스프라이트는 대상 아님 — 단색 Image는 의도된 색일 수 있어 보존한다.</summary>
        static bool IsPlainBackdrop(Sprite s)
        {
            if (s == null) return false;
            switch (s.name)
            {
                case "UISprite":       // 빌트인 민무늬 (Vram.prefab 실측)
                case "Background":     // 빌트인 민무늬
                case "screen":
                case "screen_normal":
                case "in_panel":
                case "in_panel2":
                case "object_panel":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// GPU 정보를 받아 UI를 갱신합니다.
        /// 사용량이 80% 이상일 경우 텍스트 색상을 빨간색으로 변경하여 경고합니다.
        /// </summary>
        /// <param name="info">표시할 GPU 정보 객체</param>
        public void UpdateView(GpuInfo info)
        {
            // VRAM 사용률 계산
            float usagePercent = info.gpu_total > 0
                ? (float)info.gpu_used / info.gpu_total * 100f
                : 0f;

            // 80% 이상 사용 시 경고색 — 평시는 다크 스킨 본문 토큰 (P4: 검정은 다크 배경에서 비가독)
            var color = usagePercent >= 80f
                ? OpenMascotAI.Layout.UiTheme.Danger
                : OpenMascotAI.Layout.UiTheme.TextPrimary;

            // UI 텍스트 업데이트
            if (vramText != null)
            {
                vramText.text = $"GPU {info.gpu_id}";
                vramText.color = color;
            }

            if (vramValueText != null)
            {
                vramValueText.text = $"{info.gpu_used} / {info.gpu_total}MB";
                vramValueText.color = color;
            }

            if (gpuNameText != null)
            {
                gpuNameText.text = info.gpu_name;
                gpuNameText.color = color;
            }
        }

        #endregion
    }
}

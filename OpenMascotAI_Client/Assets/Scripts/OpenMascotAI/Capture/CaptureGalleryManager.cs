// ──────────────────────────────────────────────────────────────────────────────
// Capture/CaptureGalleryManager.cs
// 핫키로 찍은 캡처 텍스처들을 채팅창 위 갤러리(썸네일 목록·큰 미리보기)로 관리한다. SnippingOverlay가 AddCapture로 넣고,
// ServerClient가 메시지 전송 때 GetAllTextures로 가져간 뒤 ClearAll로 비운다(텍스처 소유권은 업로드 쪽으로 이동).
// EN: Gallery of captured screenshots attached to the next chat message — thumbnails, big preview, panel visibility.
//     Fed by SnippingOverlay; drained by ServerClient on send.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;

namespace OpenMascotAI.Capture
{
    /// <summary>
    /// 캡처된 이미지들을 갤러리 형태로 관리하고 표시하는 매니저 클래스입니다.
    /// 캡처 아이템 생성, 삭제, 미리보기 확대 등의 기능을 제공합니다.
    /// </summary>
    public class CaptureGalleryManager : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        /// <summary>썸네일 한 칸의 프리팹(CaptureItem 포함).</summary>
        [Header("Prefab & Parent Settings (프리팹 및 부모 설정)")]
        [Tooltip("갤러리에 추가될 개별 캡처 아이템의 프리팹 (CaptureItem 컴포넌트 포함)")]
        public GameObject captureItemPrefab;

        /// <summary>썸네일이 생성되는 부모(= CapturePanel). 항목이 0개면 이 GO 자체를 끈다.</summary>
        [Tooltip("캡처 아이템들이 생성될 부모 Transform (보통 ScrollView의 Content)")]
        public Transform itemsParent;

        /// <summary>큰 미리보기 루트 — 썸네일 좌클릭에 켜고 닫기 버튼에 끈다.</summary>
        [Header("Big Preview UI Settings (큰 미리보기 UI 설정)")]
        [Tooltip("이미지 확대 미리보기 UI의 최상위 루트 오브젝트")]
        public GameObject bigPreviewRoot;

        /// <summary>큰 미리보기 이미지(AspectRatioFitter로 원본 비율 유지).</summary>
        [Tooltip("확대된 이미지를 표시할 RawImage 컴포넌트")]
        public RawImage bigPreviewImage;

        /// <summary>큰 미리보기 닫기 버튼.</summary>
        [Tooltip("미리보기 창을 닫을 닫기 버튼")]
        public Button bigPreviewCloseButton;

        #endregion

        #region Private Fields (비공개 필드)

        /// <summary>
        /// 현재 관리 중인 캡처 아이템 리스트
        /// </summary>
        private readonly List<CaptureItem> _items = new List<CaptureItem>();

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>미리보기 숨김·빈 갤러리 패널 숨김·닫기 버튼 연결.</summary>
        private void Awake()
        {
            // 초기화 시 미리보기 창 숨김
            if (bigPreviewRoot != null)
                bigPreviewRoot.SetActive(false);

            // 갤러리 패널(itemsParent=CapturePanel)은 항목이 있을 때만 켠다 — 배경 띠가 빈 채로 데스크톱 위에 떠 보이지 않게,
            // 또 클릭스루 등록 rect(UiRuntimeBootstrap)가 빈 영역의 클릭을 삼키지 않게(비활성 rect는 히트 테스트에서 제외).
            RefreshPanelVisibility();

            // 닫기 버튼 이벤트 연결
            if (bigPreviewCloseButton != null)
            {
                bigPreviewCloseButton.onClick.RemoveAllListeners();
                bigPreviewCloseButton.onClick.AddListener(HideBigPreview);
            }
        }

        #endregion

        #region Gallery Management (갤러리 관리)

        /// <summary>
        /// 새로운 캡처 이미지를 갤러리에 추가합니다.
        /// </summary>
        /// <param name="tex">추가할 텍스처 이미지</param>
        public void AddCapture(Texture2D tex)
        {
            if (captureItemPrefab == null || itemsParent == null || tex == null)
            {
                DebugLog.Verbose("CaptureGalleryManager: 설정 또는 텍스처가 비어있어 아이템을 추가할 수 없습니다.");
                return;
            }

            // 아이템 생성 및 초기화 — 부모를 먼저 켜서 생성물의 Awake/OnEnable 순서가 평소와 같게 한다.
            if (!itemsParent.gameObject.activeSelf) itemsParent.gameObject.SetActive(true);
            var go = Instantiate(captureItemPrefab, itemsParent);
            var item = go.GetComponent<CaptureItem>();
            if (item == null)
            {
                DebugLog.Verbose("CaptureGalleryManager: 프리팹에 CaptureItem 컴포넌트가 없습니다.");
                Destroy(go);
                RefreshPanelVisibility();
                return;
            }

            item.Init(tex, this);
            _items.Add(item);
        }

        /// <summary>
        /// 특정 캡처 아이템을 갤러리에서 제거합니다.
        /// </summary>
        /// <param name="item">제거할 CaptureItem 객체</param>
        public void RemoveItem(CaptureItem item)
        {
            if (item == null) return;

            _items.Remove(item);
            Destroy(item.gameObject);
            RefreshPanelVisibility();
        }

        /// <summary>
        /// 갤러리의 모든 캡처 아이템을 제거합니다.
        /// </summary>
        public void ClearAll()
        {
            HideBigPreview();          // 큰 미리보기가 파괴될 텍스처를 가리키지 않게 (전송 시점에 텍스처 소유권이 업로드로 넘어간다)
            foreach (var item in _items)
            {
                if (item != null)
                    Destroy(item.gameObject);
            }
            _items.Clear();
            RefreshPanelVisibility();
        }

        /// <summary>
        /// 갤러리 패널(itemsParent)을 항목 유무에 맞춰 켜고 끈다(항목 0개 → 숨김).
        /// </summary>
        private void RefreshPanelVisibility()
        {
            if (itemsParent != null)
                itemsParent.gameObject.SetActive(_items.Count > 0);
        }

        #endregion

        #region Data Access (데이터 접근)

        /// <summary>
        /// 현재 갤러리에 있는 모든 캡처 이미지의 텍스처 리스트를 반환합니다.
        /// </summary>
        /// <returns>Texture2D 리스트</returns>
        public List<Texture2D> GetAllTextures()
        {
            var result = new List<Texture2D>();

            foreach (var item in _items)
            {
                if (item == null) continue;
                var tex = item.GetTexture();
                if (tex != null)
                    result.Add(tex);
            }

            return result;
        }

        /// <summary>
        /// 특정 인덱스의 캡처 이미지 텍스처를 반환합니다.
        /// </summary>
        /// <param name="index">가져올 이미지의 인덱스</param>
        /// <returns>해당 인덱스의 Texture2D (유효하지 않으면 null)</returns>
        public Texture2D GetTextureAt(int index)
        {
            if (index < 0 || index >= _items.Count)
                return null;

            var item = _items[index];
            return item != null ? item.GetTexture() : null;
        }

        #endregion

        #region Preview UI (미리보기 UI)

        /// <summary>
        /// 선택한 이미지를 큰 미리보기 창에 표시합니다.
        /// </summary>
        /// <param name="tex">표시할 텍스처</param>
        public void ShowBigPreview(Texture2D tex)
        {
            if (bigPreviewRoot == null || bigPreviewImage == null || tex == null)
                return;

            bigPreviewImage.texture = tex;
            ApplyAspect(bigPreviewImage, tex);

            bigPreviewRoot.SetActive(true);
        }

        /// <summary>
        /// 텍스처의 가로/세로 비를 AspectRatioFitter에 실어 원본 비율을 지킨다.
        ///
        /// 전에는 텍스처만 대입하고 사각형은 고정이라 세로로 긴 캡처는 눌리고 가로로 긴
        /// 캡처는 늘어졌다. Fitter(FitInParent)는 부모 안에 들어가는 최대 크기로 맞춰 주므로
        /// 남는 쪽에 여백이 생기고 잘리는 곳은 없다.
        ///
        /// Fitter가 없으면(베이크 누락) 조용히 넘어간다 — 비율이 예전처럼 어긋날 뿐,
        /// 캡처를 못 보는 것보다 낫다.
        /// </summary>
        public static void ApplyAspect(RawImage image, Texture2D tex)
        {
            if (image == null || tex == null) return;
            var fitter = image.GetComponent<AspectRatioFitter>();
            if (fitter == null) return;
            fitter.aspectRatio = Sampling.ImageAspect.Of(tex.width, tex.height);
        }

        /// <summary>
        /// 큰 미리보기 창을 닫습니다.
        /// </summary>
        private void HideBigPreview()
        {
            if (bigPreviewRoot != null)
                bigPreviewRoot.SetActive(false);
            if (bigPreviewImage != null)
                bigPreviewImage.texture = null;    // 파괴될 수 있는 텍스처 참조를 남기지 않는다
        }

        #endregion
    }
}

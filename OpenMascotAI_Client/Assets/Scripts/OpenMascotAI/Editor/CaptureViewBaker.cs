// ──────────────────────────────────────────────────────────────────────────────
// Editor/CaptureViewBaker.cs
// 캡처 갤러리 썸네일 프리팹(Assets/Prefabs/Capture/CapturePrefab)과 MainScene의 CaptureBigView(크게보기)를 굽는 에디터 베이커 —
// AspectRatioFitter로 비율 유지(Frame 틀 도입)·닫기 칩을 밝은 테두리+어두운 속면으로 대비 개선. 실제 비율은 런타임 CaptureGalleryManager.ApplyAspect가 넣는다.
// 실행: 메뉴 Tools/OpenMascotAI/Bake Capture View 또는 -executeMethod OpenMascotAI.EditorTools.CaptureViewBaker.Bake. 멱등(있으면 재사용, 없으면 생성).
// EN: Editor baker for the capture gallery: adds AspectRatioFitter + a Frame container to the big view and thumbnail prefab,
//     and restyles the close chip (light border, dark fill) for contrast. Menu item or -executeMethod ...CaptureViewBaker.Bake;
//     idempotent, verifies the prefab from disk before saving the scene.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 캡처 갤러리·크게보기 베이크(멱등).
    ///
    /// 두 가지를 고친다(2026-08-26 제보).
    ///
    /// ① **찌그러짐** — 썸네일(100×100 고정)과 크게보기(화면에서 계산된 고정 직사각형)에
    ///    텍스처를 그대로 늘려 넣고 있었다. 어떤 비율로 찍든 눌리거나 늘어졌다.
    ///    AspectRatioFitter(FitInParent)를 붙여 부모 안에 들어가는 최대 크기로 맞춘다 —
    ///    비율이 유지되고 남는 쪽에만 여백이 생긴다. 실제 비율은 표시 시점에
    ///    CaptureGalleryManager.ApplyAspect가 텍스처에서 읽어 넣는다.
    ///
    ///    크게보기는 Fitter가 **부모** 기준으로 맞추므로, 지금의 여백(가로 1000·세로 500을
    ///    뺀 영역)을 유지하려면 그 크기를 가진 틀이 필요하다 — Frame을 만들어 그 안에 넣는다.
    ///
    /// ② **닫기 X가 안 보임** — 칩 배경이 앱의 어두운 컨트롤 색(#262939)이라 어두운
    ///    스크린샷이나 딤(#0000008C) 위에서 배경에 묻혔다. 밝은 테두리 + 어두운 속면으로
    ///    바꿔 밝은 화면에서는 속면이, 어두운 화면에서는 테두리가 보이게 한다.
    ///    호버는 팝업 ✕와 같은 빨강.
    /// </summary>
    public static class CaptureViewBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string PrefabPath = "Assets/Prefabs/Capture/CapturePrefab.prefab";
        const string BigViewName = "CaptureBigView";
        /// <summary>크게보기 안쪽 틀(Frame)과 닫기 칩 속면(Fill)의 오브젝트 이름 — 재실행 시 이 이름으로 찾아 재사용한다(멱등).</summary>
        public const string FrameName = "Frame", FillName = "Fill";

        /// <summary>크게보기 틀의 좌우·상하 여백(px). 바꾸기 전 Image 인셋(-1000/-500)과 같다.</summary>
        const float FrameInsetX = 500f, FrameInsetY = 250f;
        /// <summary>닫기 칩의 테두리 두께(px).</summary>
        const float BorderThickness = 3f;

        /// <summary>칩 속면 — 거의 검정에 가깝게, 살짝 비쳐 이미지 위에 얹힌 느낌.</summary>
        static readonly Color FillColor = new Color(0.07f, 0.08f, 0.10f, 0.85f);

        /// <summary>테두리(=버튼 틴트 대상)의 상태별 색. 호버는 팝업 ✕와 같은 빨강.</summary>
        static ColorBlock BorderColors => new ColorBlock
        {
            normalColor      = new Color(0.910f, 0.918f, 0.949f, 1.00f),   // UiTheme.TextPrimary
            highlightedColor = new Color(1.000f, 0.370f, 0.340f, 1.00f),
            pressedColor     = new Color(0.800f, 0.300f, 0.270f, 1.00f),
            selectedColor    = new Color(0.910f, 0.918f, 0.949f, 1.00f),
            disabledColor    = new Color(0.780f, 0.780f, 0.780f, 0.50f),
            colorMultiplier  = 1f,
            fadeDuration     = 0.1f,
        };

        /// <summary>
        /// 진입점. 크게보기에 Frame 틀을 만들고 이미지·닫기 버튼을 그 안으로 옮긴 뒤 Fitter·칩 스타일을 적용하고,
        /// 썸네일 프리팹도 같은 규칙으로 굽는다(BakePrefab). SelfCheck 통과 시 씬 저장. 실패 시 예외로 중단(프리팹은 이미 저장됐을 수 있다).
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Capture View")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var big = FindInScene(scene, BigViewName) ?? throw new Exception(BigViewName + " 없음");
            var image = big.Find(FrameName + "/Image") ?? big.Find("Image")
                        ?? throw new Exception(BigViewName + "/Image 없음");
            var exit = FindByName(big, "BigViewExitButton") ?? throw new Exception("BigViewExitButton 없음");

            var frame = EnsureFrame(big);
            PlaceInFrame(frame, (RectTransform)image, (RectTransform)exit);
            EnsureFitter((RectTransform)image);
            StyleCloseChip((RectTransform)exit);

            BakePrefab();

            SelfCheck(big, frame, (RectTransform)image, (RectTransform)exit);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[CaptureViewBaker] OK — 크게보기 틀·비율 맞춤 + 닫기 칩 대비 개선 (썸네일 프리팹 포함)");
        }

        // ── 조립 ────────────────────────────────────────────────────────────────
        /// <summary>크게보기 안쪽 틀 — Fitter가 이 크기 안에 이미지를 맞춘다(여백 유지).</summary>
        static RectTransform EnsureFrame(Transform big)
        {
            var frame = big.Find(FrameName) as RectTransform;
            if (frame == null)
            {
                var go = new GameObject(FrameName, typeof(RectTransform));
                go.transform.SetParent(big, false);
                frame = (RectTransform)go.transform;
            }
            frame.anchorMin = Vector2.zero;
            frame.anchorMax = Vector2.one;
            frame.pivot = new Vector2(0.5f, 0.5f);
            frame.offsetMin = new Vector2(FrameInsetX, FrameInsetY);
            frame.offsetMax = new Vector2(-FrameInsetX, -FrameInsetY);
            MarkChanged(frame);
            return frame;
        }

        /// <summary>이미지와 닫기 버튼을 틀 안으로. 버튼은 이미지가 아니라 **틀**의 모서리에 둔다 —
        /// 비율에 따라 이미지가 줄어들어도 닫기 자리가 움직이지 않는다.</summary>
        static void PlaceInFrame(RectTransform frame, RectTransform image, RectTransform exit)
        {
            if (image.parent != frame) image.SetParent(frame, false);
            if (exit.parent != frame) exit.SetParent(frame, false);

            // Fitter는 스트레치 앵커에서 오작동한다 — 가운데 앵커로 두고 크기는 Fitter가 정한다.
            image.anchorMin = image.anchorMax = new Vector2(0.5f, 0.5f);
            image.pivot = new Vector2(0.5f, 0.5f);
            image.anchoredPosition = Vector2.zero;
            image.SetAsFirstSibling();   // 닫기 버튼이 이미지 위에 그려지도록
            MarkChanged(image);

            exit.anchorMin = exit.anchorMax = new Vector2(1f, 1f);
            exit.pivot = new Vector2(1f, 1f);
            exit.anchoredPosition = Vector2.zero;
            MarkChanged(exit);
        }

        /// <summary>이미지에 AspectRatioFitter(FitInParent)를 붙이거나 모드를 맞춘다. 비율은 0 이하일 때만 1로 채운다(NaN 레이아웃 방지).</summary>
        static void EnsureFitter(RectTransform image)
        {
            var fitter = image.GetComponent<AspectRatioFitter>();
            if (fitter == null) fitter = image.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            if (fitter.aspectRatio <= 0f) fitter.aspectRatio = 1f;   // 실제 값은 표시 시점에 들어온다
            MarkChanged(fitter);
        }

        /// <summary>닫기 칩: 바깥(버튼 자신)이 테두리, 안쪽 Fill이 속면. 글자는 밝게.</summary>
        static void StyleCloseChip(RectTransform chip)
        {
            var border = chip.GetComponent<Image>() ?? throw new Exception(chip.name + "에 Image가 없다");
            border.color = Color.white;    // 실제 색은 버튼 틴트(BorderColors)가 준다
            MarkChanged(border);

            var button = chip.GetComponent<Button>() ?? throw new Exception(chip.name + "에 Button이 없다");
            button.transition = Selectable.Transition.ColorTint;
            button.colors = BorderColors;
            MarkChanged(button);

            var fill = chip.Find(FillName) as RectTransform;
            if (fill == null)
            {
                var go = new GameObject(FillName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(chip, false);
                fill = (RectTransform)go.transform;
            }
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.pivot = new Vector2(0.5f, 0.5f);
            fill.offsetMin = new Vector2(BorderThickness, BorderThickness);
            fill.offsetMax = new Vector2(-BorderThickness, -BorderThickness);
            fill.SetAsFirstSibling();      // 글자(X)보다 아래
            var fillImg = fill.GetComponent<Image>();
            fillImg.sprite = border.sprite;   // 같은 라운드 스프라이트 — 모서리가 어긋나지 않게
            fillImg.type = border.type;
            fillImg.color = FillColor;
            fillImg.raycastTarget = false;    // 클릭은 버튼(테두리)이 받는다
            MarkChanged(fill);
            MarkChanged(fillImg);

            foreach (var t in chip.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.color == UiTextColor) continue;
                t.color = UiTextColor;
                MarkChanged(t);
            }
        }

        /// <summary>닫기 칩 글자색 — UiTheme.TextPrimary와 같은 값(BorderColors.normalColor와 동일).</summary>
        static readonly Color UiTextColor = new Color(0.910f, 0.918f, 0.949f, 1f);

        /// <summary>
        /// 썸네일 프리팹 — 이미지에 Fitter, 닫기 버튼에 같은 칩 스타일.
        ///
        /// 프리팹 **에셋**의 구조 변경은 LoadPrefabContents로 사본을 열어 고친 뒤 저장해야
        /// 한다. LoadAssetAtPath로 얻은 루트에 GameObject를 붙이면 조용히 반영되지 않는다
        /// (SelfCheck가 잡았다).
        /// </summary>
        static void BakePrefab()
        {
            var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var raw = contents.transform.Find("RawImage") as RectTransform
                          ?? throw new Exception("CapturePrefab/RawImage 없음");
                EnsureFitter(raw);
                var close = contents.transform.Find("Button") as RectTransform
                            ?? throw new Exception("CapturePrefab/Button 없음");
                StyleCloseChip(close);
                PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // ── 검증 ────────────────────────────────────────────────────────────────
        /// <summary>
        /// 크게보기(씬)와 썸네일(디스크에서 되읽은 프리팹) 양쪽을 검증 — Frame 소속·인셋·가운데 앵커·그리기 순서·
        /// Fitter 모드/비율·닫기 테두리 밝기·속면 어둡기·속면 레이캐스트 차단·글자 휘도. 실패 시 예외.
        /// </summary>
        static void SelfCheck(Transform big, RectTransform frame, RectTransform image, RectTransform exit)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }

            // 프리팹은 **디스크에 저장된 결과**를 다시 읽어 확인한다 — 메모리 사본만 보면
            // 저장이 안 된 경우를 놓친다.
            AssetDatabase.Refresh();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)
                         ?? throw new Exception(PrefabPath + " 없음");

            Must(image.parent == frame && exit.parent == frame, "이미지·닫기 버튼이 Frame 안에 있지 않다");
            Must(Mathf.Approximately(frame.offsetMin.x, FrameInsetX)
                 && Mathf.Approximately(frame.offsetMax.x, -FrameInsetX),
                "Frame 여백이 바뀌기 전 인셋과 다르다");
            Must(image.anchorMin == image.anchorMax && Mathf.Approximately(image.anchorMin.x, 0.5f),
                "이미지가 가운데 앵커가 아니다 — 스트레치 앵커에서는 Fitter가 오작동한다");
            Must(image.GetSiblingIndex() < exit.GetSiblingIndex(), "닫기 버튼이 이미지 아래에 깔린다");

            foreach (var (label, rt) in new[] { ("크게보기", image), ("썸네일", (RectTransform)prefab.transform.Find("RawImage")) })
            {
                var f = rt.GetComponent<AspectRatioFitter>();
                Must(f != null, $"{label} 이미지에 AspectRatioFitter가 없다 — 비율이 다시 찌그러진다");
                Must(f.aspectMode == AspectRatioFitter.AspectMode.FitInParent,
                    $"{label} Fitter 모드가 FitInParent가 아니다 (현재 {f.aspectMode}) — 잘리거나 넘친다");
                Must(f.aspectRatio > 0f, $"{label} Fitter 비율이 0 이하다 — 레이아웃이 NaN으로 번진다");
            }

            foreach (var (label, chip) in new[] { ("크게보기", exit), ("썸네일", (RectTransform)prefab.transform.Find("Button")) })
            {
                var btn = chip.GetComponent<Button>();
                Must(btn != null && Luminance(btn.colors.normalColor) >= 0.5f,
                    $"{label} 닫기 테두리가 어둡다 — 어두운 스크린샷 위에서 묻힌다");
                var fill = chip.Find(FillName)?.GetComponent<Image>();
                Must(fill != null, $"{label} 닫기 칩에 {FillName}(속면)이 없다");
                Must(Luminance(fill.color) < 0.3f, $"{label} 닫기 속면이 밝다 — 밝은 화면에서 X가 묻힌다");
                Must(!fill.raycastTarget, $"{label} 닫기 속면이 클릭을 가로챈다");
                foreach (var t in chip.GetComponentsInChildren<TMP_Text>(true))
                    Must(Luminance(t.color) >= 0.5f, $"{label} 닫기 글자가 어두운 속면 위에서 너무 어둡다");
            }
        }

        /// <summary>sRGB 상대 휘도(Rec.709 가중치). 0.5 기준으로 밝음/어두움을 판정한다.</summary>
        static float Luminance(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        // ── 유틸 ────────────────────────────────────────────────────────────────
        /// <summary>씬의 모든 루트 아래(비활성 포함)에서 이름이 일치하는 첫 Transform. 없으면 null.</summary>
        static Transform FindInScene(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var hit = FindByName(root.transform, name);
                if (hit != null) return hit;
            }
            return null;
        }

        /// <summary>root 서브트리(자기 자신 포함, 비활성 포함)에서 이름이 일치하는 첫 Transform. 없으면 null.</summary>
        static Transform FindByName(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        /// <summary>SetDirty + 프리팹 인스턴스면 오버라이드 기록(Record 없이는 씬에 저장되지 않는다). 프리팹 사본 안의 오브젝트는 SetDirty만 된다.</summary>
        static void MarkChanged(Object o)
        {
            EditorUtility.SetDirty(o);
            if (o is Component c && PrefabUtility.IsPartOfPrefabInstance(c))
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }
    }
}

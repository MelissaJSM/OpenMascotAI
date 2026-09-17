// ──────────────────────────────────────────────────────────────────────────────
// Editor/IntroSceneBaker.cs
// IntroScene을 통째로 다시 굽는 에디터 베이커 — Main Camera·EventSystem만 남기고 지운 뒤 Canvas/IntroRoot(브랜드 타이틀·진행 바·
// 다운로드 메타·상태 줄·재시도/그래도 시작 버튼)와 IntroSystem(TransparentApp·IntroView·IntroFlowController)을 새로 만들고 직렬화 참조를 배선한다.
// 실행: 메뉴 Tools/OpenMascotAI/Bake Intro Scene 또는 -executeMethod OpenMascotAI.EditorTools.IntroSceneBaker.Bake. 파괴적 재생성이라 결과는 항상 같다(멱등).
// 버튼 onClick은 굽지 않는다 — IntroFlowController.Awake가 배선.
// EN: Editor baker that rebuilds IntroScene from scratch (keeps only camera + EventSystem): canvas, brand title, progress bar,
//     download meta, status line, retry/continue buttons, and the IntroSystem components with serialized wiring.
//     Menu item or -executeMethod ...IntroSceneBaker.Bake; destructive rebuild, so re-running yields the same scene.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.Intro;
using OpenMascotAI.Layout;
using OpenMascotAI.Windows;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

using OpenMascotAI.Windows.Display;
namespace OpenMascotAI.EditorTools
{
    /// <summary>IntroScene 1회 베이크 — 구식(비디오·캐릭터·Loding) 전부 삭제 후
    /// A안 미니멀 레이아웃을 새로 굽는다. "에디터 씬 = 실제 앱" (5차 공사 원칙).
    /// 버튼 onClick은 굽지 않는다 — IntroFlowController.Awake가 배선.</summary>
    public static class IntroSceneBaker
    {
        const string ScenePath = "Assets/Scenes/IntroScene.unity";
        const string ControlSpritePath = "Assets/UI/Baked/RoundedControl.png";
        const string FallbackFontPath = "Assets/Fonts/Galmuri11-Bold SDF.asset";

        /// <summary>
        /// 진입점. 폰트 캡처 → 구식 루트 삭제 → 카메라 투명 클리어 → Canvas·IntroRoot·위젯 생성 → IntroSystem 컴포넌트 부착·배선 →
        /// SelfCheck(구식 잔존·결선 누락) 통과 시 씬 저장. 실패 시 예외로 중단(저장 안 함). 에디터 메인스레드 전용.
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Intro Scene")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // 0) 삭제 전에 폰트 캡처 (기존 인트로 텍스트와 동일 폰트 유지)
            var font = UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(t => t.font).FirstOrDefault(f => f != null);
            if (font == null)
                font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FallbackFontPath);
            if (font == null) throw new Exception($"폰트를 찾을 수 없음 (씬 캡처 실패, 폴백 {FallbackFontPath} 없음)");

            var controlSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ControlSpritePath);
            if (controlSprite == null) throw new Exception($"베이크 스프라이트 없음: {ControlSpritePath}");

            // 1) 구식 루트 전부 삭제 (화이트리스트 외) — 전수 탐색, 직계 Find 금지
            var keep = new HashSet<string> { "Main Camera", "EventSystem" };
            foreach (var root in scene.GetRootGameObjects())
                if (!keep.Contains(root.name))
                    UnityEngine.Object.DestroyImmediate(root);

            // 카메라 배경을 UiTheme.Background 단색으로 (비디오 잔상 방지)
            var cam = UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                var camBg = UiTheme.Background; camBg.a = 0f; // 반투명 인트로: 카메라는 투명 클리어, 어둡기는 IntroRoot가 담당
                cam.backgroundColor = camBg;
            }

            // 2) 새 Canvas (Overlay, 1920×1080 스케일)
            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // 3) IntroRoot — 전체 화면 배경 + CanvasGroup(페이드)
            var root2 = NewUi("IntroRoot", canvasGo.transform);
            Stretch(root2);
            var rootImage = root2.gameObject.AddComponent<Image>();
            var rootBg = UiTheme.Background; rootBg.a = 0.82f; // 사용자 확정(2026-08-14): 바탕화면이 18% 비치는 반투명
            rootImage.color = rootBg;
            var rootGroup = root2.gameObject.AddComponent<CanvasGroup>();
            rootGroup.alpha = 1f; // 에디터에서 보이게. 페이드인 시작값은 IntroView.FadeIn이 설정

            // 4) 타이틀 (A안: brand-title "OpenMascotAI"; brand-sub는 개명 후 공석)
            var brandSub = NewText("BrandSub", root2, font, "", 26f, UiTheme.TextSecondary);
            brandSub.rectTransform.anchoredPosition = new Vector2(0f, 150f);
            brandSub.characterSpacing = 18f;
            var brandTitle = NewText("BrandTitle", root2, font, "OpenMascotAI", 64f, UiTheme.TextPrimary);
            brandTitle.fontStyle = FontStyles.Bold;
            brandTitle.rectTransform.anchoredPosition = new Vector2(0f, 92f);

            // 5) 프로그레스 바 (640×8, track+fill)
            var track = NewUi("BarTrack", root2);
            track.sizeDelta = new Vector2(640f, 8f);
            track.anchoredPosition = new Vector2(0f, 0f);
            var trackImage = track.gameObject.AddComponent<Image>();
            trackImage.sprite = controlSprite;
            trackImage.type = Image.Type.Sliced;
            trackImage.color = UiTheme.SurfaceBorder;
            track.gameObject.AddComponent<RectMask2D>(); // 불확정 슬라이드가 밖으로 안 새게

            var fill = NewUi("BarFill", track);
            fill.anchorMin = new Vector2(0f, 0.5f);
            fill.anchorMax = new Vector2(0f, 0.5f);
            fill.pivot = new Vector2(0f, 0.5f);
            fill.sizeDelta = new Vector2(0f, 8f);
            fill.anchoredPosition = Vector2.zero;
            var fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.sprite = controlSprite;
            fillImage.type = Image.Type.Sliced;
            fillImage.color = UiTheme.Accent;

            // 6) 다운로드 메타 (바 위쪽 좌/우 — 평소 비활성)
            var dlLabel = NewText("DownloadLabel", root2, font, "VAD 모델 내려받는 중", 22f, UiTheme.TextSecondary);
            dlLabel.alignment = TextAlignmentOptions.MidlineLeft;
            dlLabel.rectTransform.sizeDelta = new Vector2(640f, 30f);
            dlLabel.rectTransform.anchoredPosition = new Vector2(0f, 28f);
            dlLabel.gameObject.SetActive(false);
            var dlMeta = NewText("DownloadMeta", root2, font, "", 22f, UiTheme.TextSecondary);
            dlMeta.alignment = TextAlignmentOptions.MidlineRight;
            dlMeta.rectTransform.sizeDelta = new Vector2(640f, 30f);
            dlMeta.rectTransform.anchoredPosition = new Vector2(0f, 28f);
            dlMeta.gameObject.SetActive(false);

            // 7) 상태 한 줄
            var status = NewText("StatusText", root2, font, "", 28f, UiTheme.TextSecondary);
            status.rectTransform.sizeDelta = new Vector2(1200f, 40f);
            status.rectTransform.anchoredPosition = new Vector2(0f, -52f);

            // 8) 버튼 행 (평소 비활성) — [재시도(primary)] [그래도 시작(ghost)]
            var buttonRow = NewUi("ButtonRow", root2);
            buttonRow.sizeDelta = new Vector2(640f, 64f);
            buttonRow.anchoredPosition = new Vector2(0f, -130f);
            var layout = buttonRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 24f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var (retryBtn, _) = NewButton("RetryButton", buttonRow, font, controlSprite,
                "재시도", UiTheme.Accent, Color.white, ghost: false);
            var (continueBtn, continueLabel) = NewButton("ContinueButton", buttonRow, font, controlSprite,
                "그래도 시작", Color.clear, UiTheme.TextSecondary, ghost: true);
            buttonRow.gameObject.SetActive(false);

            // 9) IntroSystem — 컴포넌트 + 결선
            var system = new GameObject("IntroSystem");
            var transparent = system.AddComponent<TransparentApp>();
            var viewComp = system.AddComponent<IntroView>();
            var flow = system.AddComponent<IntroFlowController>();

            WireSerialized(viewComp, new Dictionary<string, UnityEngine.Object>
            {
                ["rootGroup"] = rootGroup,
                ["statusText"] = status,
                ["barTrack"] = track,
                ["barFill"] = fill,
                ["barFillImage"] = fillImage,
                ["downloadLabel"] = dlLabel,
                ["downloadMeta"] = dlMeta,
                ["buttonRow"] = buttonRow.gameObject,
                ["retryButton"] = retryBtn,
                ["continueButton"] = continueBtn,
                ["continueButtonLabel"] = continueLabel,
            });
            WireSerialized(flow, new Dictionary<string, UnityEngine.Object>
            {
                ["view"] = viewComp,
                ["transparentApp"] = transparent,
            });

            // 10) self-check — 실패 시 저장하지 않음
            SelfCheck(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            Debug.Log("[IntroSceneBaker] SUCCESS — IntroScene 베이크 완료");
        }

        // ── 헬퍼 ──

        /// <summary>RectTransform만 가진 빈 UI 오브젝트(중앙 앵커·피벗). 다른 베이커의 NewUi 관례의 원형.</summary>
        static RectTransform NewUi(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            return rt;
        }

        /// <summary>부모 가득 스트레치(인셋 0).</summary>
        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        /// <summary>가운데 정렬 TextMeshProUGUI. 기본 rect는 800 × (size×1.6) — 호출부가 필요에 따라 덮어쓴다.</summary>
        static TMP_Text NewText(string name, Transform parent, TMP_FontAsset font,
            string text, float size, Color color)
        {
            var rt = NewUi(name, parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            rt.sizeDelta = new Vector2(800f, size * 1.6f);
            return tmp;
        }

        /// <summary>라운드 배경 + 라벨 버튼. ghost면 Surface 배경·넓은 폭(420, 긴 실패 라벨 대비), 아니면 bg 색·180 폭. (Button, 라벨 TMP) 반환 — 라벨은 IntroView가 문구를 바꾼다.</summary>
        static (Button, TMP_Text) NewButton(string name, Transform parent, TMP_FontAsset font,
            Sprite sprite, string label, Color bg, Color fg, bool ghost)
        {
            var rt = NewUi(name, parent);
            // ghost(계속 버튼)는 실패 시 라벨이 "그래도 시작 (음성 인식 꺼짐)"으로 길어지므로 420px 확보
            rt.sizeDelta = new Vector2(ghost ? 420f : 180f, 56f);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.color = ghost ? UiTheme.Surface : bg;
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var text = NewText("Label", rt, font, label, 26f, fg);
            Stretch(text.rectTransform);
            return (button, text);
        }

        /// <summary>[SerializeField] private 필드를 SerializedObject로 결선 — 에디터 확정 직렬화.</summary>
        static void WireSerialized(Component target, Dictionary<string, UnityEngine.Object> fields)
        {
            var so = new SerializedObject(target);
            foreach (var (fieldName, value) in fields)
            {
                var prop = so.FindProperty(fieldName);
                if (prop == null) throw new Exception($"{target.GetType().Name}.{fieldName} 프로퍼티 없음");
                prop.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>구식 오브젝트(Video Player·Character·Loding·Dropdown) 잔존과 IntroView/IntroFlowController의 ObjectReference 결선 누락을 모아 한 번에 예외로 보고한다.</summary>
        static void SelfCheck(UnityEngine.SceneManagement.Scene scene)
        {
            var errors = new List<string>();

            // 구식 잔존 확인 (전수 탐색)
            var forbidden = new[] { "Video Player", "Character", "Loding", "Dropdown" };
            foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (forbidden.Contains(t.name))
                    errors.Add($"구식 오브젝트 잔존: {t.name}");

            // 결선 null 확인
            var view = UnityEngine.Object.FindFirstObjectByType<IntroView>(FindObjectsInactive.Include);
            var flow = UnityEngine.Object.FindFirstObjectByType<IntroFlowController>(FindObjectsInactive.Include);
            if (view == null) errors.Add("IntroView 없음");
            if (flow == null) errors.Add("IntroFlowController 없음");
            foreach (var comp in new Component[] { view, flow })
            {
                if (comp == null) continue;
                var so = new SerializedObject(comp);
                var it = so.GetIterator();
                while (it.NextVisible(true))
                    if (it.propertyType == SerializedPropertyType.ObjectReference &&
                        it.name != "m_Script" && it.objectReferenceValue == null)
                        errors.Add($"{comp.GetType().Name}.{it.name} 결선 누락");
            }

            if (errors.Count > 0)
                throw new Exception("[IntroSceneBaker] self-check 실패:\n" + string.Join("\n", errors));
        }
    }
}

// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/ServerGpuCardBaker.cs
// MainScene 설정창 서버 탭에 "서버 그래픽카드" 카드(GpuCard/GpuList/AutoNote)를 굽고 Vram.prefab 행 프리팹을 다시 만들어
// SettingController(vramStatus/gpuInfoParent/gpuAutoNote)에 배선하는 베이커.
// 메뉴 Tools/OpenMascotAI/Bake Server GPU Card 또는 -executeMethod ...ServerGpuCardBaker.Bake. 멱등(기존 카드 삭제 후 재생성, 프리팹 덮어쓰기).
// 런타임에 행을 채우는 쪽은 SettingController(GPU 카드 갱신)·GpuVramItemUI, 문구는 GpuCardFormat.
// EN: Scene baker for the Server tab's GPU card. Clones the "server status" card as a height-controlled
//     container, rebuilds Assets/Prefabs/Vram.prefab as a two-line row wired to GpuVramItemUI, and wires
//     SettingController's serialized references. Idempotent; runtime fills rows from gpu_info.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.GUI;
using OpenMascotAI.Layout;
using OpenMascotAI.Server;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using OpenMascotAI.GUI.SettingsUi;

using OpenMascotAI.GUI.Widgets;
namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 설정 → 서버 탭 "서버 그래픽카드" 카드 베이커(스펙 2026-09-09 서버 그래픽카드 §4-3). 멱등.
    ///  - "서버 상태 확인" 카드 바로 아래에 GpuCard(높이 제어형: 카드 VLG childControlHeight=true, CSF 없음 — 매핑 창 카드와 같은 규약.
    ///    설정 탭 카드는 childControlHeight=false라 LayoutElement 없는 고정 rect 행을 쓰는데, 이 카드는 런타임 행이 들어오므로 높이 제어형이어야 한다).
    ///    안에 GpuList(VLG, 런타임이 Vram.prefab 행을 채움)와 AutoNote(TMP, 기본 "서버 연결 후 표시됩니다").
    ///  - Vram.prefab을 두 줄 높이 제어형 행으로 다시 굽고 GpuVramItemUI 필드 3개를 배선.
    ///  - SettingController.vramStatus/gpuInfoParent/gpuAutoNote 배선.
    /// 왜 카드가 필요한가: 옛 구조는 프리팹 루트에 LayoutElement가 없어 높이 제어형 Content 안에서 0으로 접혀
    /// 두 줄이 카드 밖 "서버 설정 적용" 행 위로 겹쳤다(2026-09-09 실측).
    /// </summary>
    public static class ServerGpuCardBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string VramPrefabPath = "Assets/Prefabs/Vram.prefab";
        /// <summary>카드·행 목록 컨테이너·안내 줄 오브젝트 이름. 테스트와 런타임이 이 이름으로 찾는다.</summary>
        public const string CardName = "GpuCard", ListName = "GpuList", NoteName = "AutoNote";
        const string HeaderText = "서버 그래픽카드";
        const string StatusCardHeader = "서버 상태 확인";
        const float RowPadV = 4f, RowSpacing = 2f;
        /// <summary>글 한 줄에 필요한 높이 — 폰트 메트릭(faceInfo.lineHeight/pointSize × 글자 크기) 올림 + 여유 2.
        /// 실측(2026-09-09, DNFBitBit SDF): 비율 1.455라 18px 글자는 26.2px가 필요한데 줄을 26·20으로 고정했더니
        /// 말줄임(Ellipsis) 모드가 "세로로 안 들어간다"고 보고 글 전체를 지웠다(visibleChars 0/24). Overflow 모드인 Usage만 보였다.</summary>
        static float LineH(TMP_FontAsset font, float fontSize)
            => Mathf.Ceil(fontSize * font.faceInfo.lineHeight / font.faceInfo.pointSize) + 2f;
        /// <summary>행 프리팹 전체 높이 — 상하 패딩 + 본문 줄(FontBody) + 줄 간격 + 작은 줄(FontSmall).</summary>
        static float RowH(TMP_FontAsset font) => RowPadV * 2 + LineH(font, UiTheme.FontBody) + RowSpacing + LineH(font, UiTheme.FontSmall);

        /// <summary>
        /// MainScene을 열어 카드·목록·안내 줄을 만들고 Vram.prefab을 다시 구운 뒤 SettingController에 배선하고 SelfCheck 후 저장한다.
        /// "서버 상태 확인" 카드(헤더 텍스트로 찾음)가 없으면 예외로 중단.
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Server GPU Card")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var settingPanel = FindInScene("GUI/TotalCanvas/SettingPanel") ?? throw new Exception("SettingPanel 없음");
            var contentArea = settingPanel.Find("ContentArea") ?? throw new Exception("ContentArea 없음");
            var statusCard = FindCardByHeader(contentArea, StatusCardHeader) ?? throw new Exception("'" + StatusCardHeader + "' 카드 없음");
            var content = statusCard.parent;
            var font = statusCard.Find("CardHeader").GetComponent<TMP_Text>().font ?? throw new Exception("폰트 캡처 실패");
            var sc = Object.FindFirstObjectByType<SettingController>(FindObjectsInactive.Include) ?? throw new Exception("SettingController 없음");

            // 멱등
            var old = content.Find(CardName); if (old != null) Object.DestroyImmediate(old.gameObject);

            // 1) 카드 — 서버 상태 확인 카드를 복제해 헤더만 남기고, 높이 제어형으로
            var card = Object.Instantiate(statusCard.gameObject, content).transform;
            if (PrefabUtility.IsAnyPrefabInstanceRoot(card.gameObject)) PrefabUtility.UnpackPrefabInstance(card.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            card.name = CardName;
            foreach (var c in Children(card).ToList()) if (c.name != "CardHeader") Object.DestroyImmediate(c.gameObject);
            card.Find("CardHeader").GetComponent<TMP_Text>().text = HeaderText;
            var cardVlg = card.GetComponent<VerticalLayoutGroup>() ?? throw new Exception("카드에 VerticalLayoutGroup 없음");
            cardVlg.childControlHeight = true; cardVlg.childForceExpandHeight = false;
            var csf = card.GetComponent<ContentSizeFitter>(); if (csf != null) Object.DestroyImmediate(csf);
            card.SetSiblingIndex(statusCard.GetSiblingIndex() + 1);
            card.gameObject.SetActive(true);

            // 2) 목록 컨테이너 + 안내 줄
            var list = NewUi(ListName, card); list.sizeDelta = new Vector2(398f, 0f);
            var lvlg = list.gameObject.AddComponent<VerticalLayoutGroup>();
            lvlg.spacing = 4f; lvlg.childControlWidth = true; lvlg.childForceExpandWidth = true; lvlg.childControlHeight = true; lvlg.childForceExpandHeight = false;
            var note = NewText(NoteName, card, GpuCardFormat.WaitingForServer, font, UiTheme.FontSmall, UiTheme.TextSecondary);
            note.textWrappingMode = TextWrappingModes.Normal; note.alignment = TextAlignmentOptions.MidlineLeft; note.margin = new Vector4(16f, 4f, 16f, 4f);
            note.gameObject.AddComponent<LayoutElement>().minHeight = 28f;

            // 3) 행 프리팹
            BakeRowPrefab(font);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VramPrefabPath) ?? throw new Exception("Vram.prefab 로드 실패");

            // 4) 배선
            WireSerialized(sc, new Dictionary<string, Object> { { "vramStatus", prefab }, { "gpuInfoParent", list }, { "gpuAutoNote", note } });

            SelfCheck(content, statusCard, card, sc, prefab);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[ServerGpuCardBaker] 완료 — GpuCard/GpuList/AutoNote · Vram.prefab · SettingController 배선");
        }

        /// <summary>Vram.prefab: 루트(LayoutElement 60, VLG) → Line1(HLG: Title 신축 / Usage 우측) → Line2(Roles). 배경 없음.</summary>
        static void BakeRowPrefab(TMP_FontAsset font)
        {
            float line1H = LineH(font, UiTheme.FontBody), line2H = LineH(font, UiTheme.FontSmall), rowH = RowH(font);
            var root = NewUi("Vram", null); root.sizeDelta = new Vector2(398f, rowH);
            var rle = root.gameObject.AddComponent<LayoutElement>(); rle.preferredHeight = rowH; rle.minHeight = rowH;
            var vlg = root.gameObject.AddComponent<VerticalLayoutGroup>(); vlg.padding = new RectOffset(16, 16, (int)RowPadV, (int)RowPadV); vlg.spacing = RowSpacing;
            vlg.childControlWidth = true; vlg.childForceExpandWidth = true; vlg.childControlHeight = true; vlg.childForceExpandHeight = false;

            var line1 = NewUi("Line1", root);
            var l1le = line1.gameObject.AddComponent<LayoutElement>(); l1le.preferredHeight = line1H; l1le.flexibleHeight = 0f;   // HLG childForceExpandHeight의 flexible 1 누출 차단(프로브 실측 26→30)
            var hlg = line1.gameObject.AddComponent<HorizontalLayoutGroup>(); hlg.spacing = 8f; hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = true;
            var title = NewText("Title", line1, "GPU 0", font, UiTheme.FontBody, UiTheme.TextPrimary);
            title.alignment = TextAlignmentOptions.MidlineLeft; title.overflowMode = TextOverflowModes.Ellipsis;
            var tle = title.gameObject.AddComponent<LayoutElement>(); tle.flexibleWidth = 1f; tle.minWidth = 80f;
            var usage = NewText("Usage", line1, "? / ? GB", font, UiTheme.FontSmall, UiTheme.TextPrimary);
            usage.alignment = TextAlignmentOptions.MidlineRight;
            var ule = usage.gameObject.AddComponent<LayoutElement>(); ule.flexibleWidth = 0f;   // 폭 = 글자(TMP preferred)

            var line2 = NewUi("Line2", root); line2.gameObject.AddComponent<LayoutElement>().preferredHeight = line2H;
            var roles = NewText("Roles", line2, GpuCardFormat.NoRoles, font, UiTheme.FontSmall, UiTheme.TextSecondary);
            roles.alignment = TextAlignmentOptions.MidlineLeft; roles.overflowMode = TextOverflowModes.Ellipsis;
            Stretch((RectTransform)roles.transform, Vector2.zero, Vector2.zero);

            var ui = root.gameObject.AddComponent<GpuVramItemUI>();
            WireSerialized(ui, new Dictionary<string, Object> { { "titleText", title }, { "usageText", usage }, { "rolesText", roles } });

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(VramPrefabPath));
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, VramPrefabPath, out bool ok);
            Object.DestroyImmediate(root.gameObject);
            if (!ok) throw new Exception("프리팹 저장 실패: " + VramPrefabPath);
        }

        /// <summary>
        /// 저장 전 자가 검증 — 카드 위치·높이 제어형, 목록/안내 존재, SettingController 배선, 프리팹 루트 LayoutElement·행 높이,
        /// 각 줄 높이가 폰트 줄 높이 이상(말줄임이 글을 지우지 않게), GpuVramItemUI 배선, 배경 Image 없음, 옛 Vram 잔재 없음. 어긋나면 예외.
        /// </summary>
        static void SelfCheck(Transform content, Transform statusCard, Transform card, SettingController sc, GameObject prefab)
        {
            if (card.GetSiblingIndex() != statusCard.GetSiblingIndex() + 1) throw new Exception("SelfCheck: GpuCard가 서버 상태 확인 카드 바로 아래가 아님");
            var vlg = card.GetComponent<VerticalLayoutGroup>();
            if (!vlg.childControlHeight || card.GetComponent<ContentSizeFitter>() != null) throw new Exception("SelfCheck: GpuCard가 높이 제어형이 아님");
            var list = card.Find(ListName) ?? throw new Exception("SelfCheck: GpuList 없음");
            var note = card.Find(NoteName)?.GetComponent<TMP_Text>() ?? throw new Exception("SelfCheck: AutoNote 없음");
            if (!list.GetComponent<VerticalLayoutGroup>().childControlHeight) throw new Exception("SelfCheck: GpuList VLG가 자식 높이를 제어하지 않음");
            var so = new SerializedObject(sc);
            if (so.FindProperty("gpuInfoParent").objectReferenceValue != list) throw new Exception("SelfCheck: gpuInfoParent != GpuList");
            if (so.FindProperty("gpuAutoNote").objectReferenceValue != note) throw new Exception("SelfCheck: gpuAutoNote != AutoNote");
            if (so.FindProperty("vramStatus").objectReferenceValue != prefab) throw new Exception("SelfCheck: vramStatus != Vram.prefab");
            var ple = prefab.GetComponent<LayoutElement>() ?? throw new Exception("SelfCheck: Vram.prefab 루트에 LayoutElement 없음 → 높이 제어형 목록에서 0으로 접힌다");
            var fontChk = prefab.GetComponentInChildren<TMP_Text>(true).font;
            if (Math.Abs(ple.preferredHeight - RowH(fontChk)) > 0.01f) throw new Exception("SelfCheck: Vram.prefab preferredHeight != " + RowH(fontChk));
            // 말줄임 줄이 폰트 줄 높이보다 낮으면 TMP가 글 전체를 지운다 — 줄 높이 ≥ 글자 크기 × 폰트 비율
            foreach (var n in new[] { "Line1", "Line2" })
            {
                var le = prefab.transform.Find(n).GetComponent<LayoutElement>();
                var tmp = prefab.transform.Find(n).GetComponentInChildren<TMP_Text>(true);
                float need = tmp.fontSize * fontChk.faceInfo.lineHeight / fontChk.faceInfo.pointSize;
                if (le.preferredHeight < need) throw new Exception("SelfCheck: " + n + " 높이 " + le.preferredHeight + " < 글 줄 높이 " + need + " → 말줄임이 글을 지운다");
            }
            var pso = new SerializedObject(prefab.GetComponent<GpuVramItemUI>() ?? throw new Exception("SelfCheck: GpuVramItemUI 없음"));
            foreach (var f in new[] { "titleText", "usageText", "rolesText" })
                if (pso.FindProperty(f)?.objectReferenceValue == null) throw new Exception("SelfCheck: GpuVramItemUI." + f + " 미배선");
            if (prefab.GetComponentsInChildren<Image>(true).Length != 0) throw new Exception("SelfCheck: Vram.prefab에 배경 Image 잔존(카드 배경 위 글자만이어야 함)");
            // 옛 Content 직속 Vram 잔재가 있으면 안 된다
            foreach (var c in Children(content)) if (c.name.StartsWith("Vram")) throw new Exception("SelfCheck: Content 직속 Vram 잔재: " + c.name);
        }

        // ── 헬퍼 ──
        /// <summary>"루트이름/자식/경로"를 활성 씬 루트부터 따라가 찾는다. 없으면 null.</summary>
        static Transform FindInScene(string path)
        {
            var slash = path.IndexOf('/');
            var rootName = slash < 0 ? path : path.Substring(0, slash);
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name == rootName) return slash < 0 ? root.transform : root.transform.Find(path.Substring(slash + 1));
            return null;
        }
        /// <summary>직계 자식 열거(지연 평가 — 순회 중 삭제하려면 ToList로 먼저 고정한다).</summary>
        static IEnumerable<Transform> Children(Transform t) { for (int i = 0; i < t.childCount; i++) yield return t.GetChild(i); }
        /// <summary>ContentArea/*/Viewport/Content/* 중 CardHeader 텍스트가 일치하는 첫 카드.</summary>
        static Transform FindCardByHeader(Transform contentArea, string header)
        {
            foreach (var tab in Children(contentArea))
            {
                var content = tab.Find("Viewport/Content"); if (content == null) continue;
                foreach (var card in Children(content))
                    if (card.Find("CardHeader")?.GetComponent<TMP_Text>()?.text == header) return card;
            }
            return null;
        }
        /// <summary>가운데 앵커·피벗의 빈 RectTransform 오브젝트를 parent 아래(레이어 상속, parent가 없으면 UI 레이어 5)에 만든다.</summary>
        static RectTransform NewUi(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            if (parent != null) rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            go.layer = parent != null ? parent.gameObject.layer : 5;
            return rt;
        }
        /// <summary>한 줄(NoWrap/Overflow)·클릭 무시 TextMeshProUGUI를 만든다. 말줄임이 필요하면 호출자가 overflowMode를 바꾼다.</summary>
        static TMP_Text NewText(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color)
        {
            var t = NewUi(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font; t.text = text; t.fontSize = size; t.color = color; t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }
        /// <summary>부모 전체에 스트레치 앵커로 붙이고 오프셋을 지정한다.</summary>
        static void Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
        { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = offsetMin; rt.offsetMax = offsetMax; }
        /// <summary>직렬화 필드 이름 → 참조 사전을 SerializedObject로 써 넣는다(private 필드도 가능). 필드가 없으면 예외.</summary>
        static void WireSerialized(Component target, Dictionary<string, Object> fields)
        {
            var so = new SerializedObject(target);
            foreach (var kv in fields)
            {
                var p = so.FindProperty(kv.Key) ?? throw new Exception(target.GetType().Name + "." + kv.Key + " 없음");
                p.objectReferenceValue = kv.Value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}

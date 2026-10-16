// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/ResetTabBaker.cs
// MainScene 설정창 초기화 탭에 인라인 확인 카드(ConfirmCard: Notice + 초기화/취소 버튼)를 굽는 베이커.
// 메뉴 Tools/OpenMascotAI/Bake Reset Tab 또는 -executeMethod ...ResetTabBaker.Bake(저장)·Verify(저장 없이 검사). 멱등(이미 있으면 재사용해 문구만 맞춘다).
// 카드는 잠금 탭 ConfirmCard의 씬 인스턴스를 복제하고, 버튼 배선은 UiRuntimeBootstrap.WireResetTab(런타임)이 맡는다.
// 안내 문구는 지워지는 것·남는 것을 함께 적는 여러 줄이다(C14) — 카드가 글 높이를 따라 자라도록 세로 레이아웃이 자식 높이를 정한다.
// 씬만 저장한다(동적 폰트 아틀라스 — git 제외 사용자 파일 — 를 일부러 저장하지 않으려고 AssetDatabase.SaveAssets는 부르지 않는다).
// EN: Scene baker for the Reset tab's inline confirm card. Clones the Lock tab's ConfirmCard instance
//     (keeps the skinned look), relabels it, strips persistent onClick calls, and self-checks before saving.
//     Idempotent: reuses an existing card so the scene fileIDs stay stable.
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
    /// 설정창 '초기화' 탭의 인라인 확인 카드 베이크(멱등).
    ///
    /// 초기화만 탭 안에서 묻지 않고 팝업(AlartDimmerReset)을 띄우고 있었다(2026-08-26 제보).
    /// 원래 이유는 "팝업의 문구·확인 버튼이 프리팹 내부라 탭으로 옮길 수 없다"였는데,
    /// 잠금 탭은 그 제약을 **옮기는 대신 확인 카드를 새로 만들어** 우회했고 초기화만 남았다.
    /// 같은 해법을 여기에도 적용한다 — 설정창을 벗어나지 않고 한 번 더 묻는다.
    ///
    /// 카드는 잠금 탭의 ConfirmCard를 **씬 인스턴스째 복제**한다. 프리팹에서 새로 만들면
    /// 스킨 베이크를 받지 않은 구 디자인이 되살아난다(ControlSkinBaker.NormalizeTree 주석,
    /// CharacterUiBaker가 같은 이유로 쓰는 방식).
    ///
    /// 팝업 AlartDimmerReset은 씬에 남긴다 — CharacterUiBaker가 복제 원본이자 외관 기준으로
    /// 쓰기 때문이다. 잠금 탭이 AlartDimmerLock을 열지 않은 채 남겨둔 것과 같은 상태가 된다.
    /// 배선(onClick)은 5차 베이크 원칙대로 전부 런타임(UiRuntimeBootstrap.WireResetTab)이다.
    /// </summary>
    public static class ResetTabBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string PanelPath = "GUI/TotalCanvas/SettingPanel";
        const string LockCardPath = "ContentArea/Lock/Viewport/Content/ConfirmCard";
        const string ResetContentPath = "ContentArea/Reset/Viewport/Content";

        /// <summary>확인 카드 오브젝트 이름(초기화 탭 Content 마지막 자식). 런타임 배선이 이 이름으로 찾는다.</summary>
        public const string CardName = "ConfirmCard";
        /// <summary>카드 안 안내 문구(TMP) 오브젝트 이름.</summary>
        public const string NoticeName = "Notice";
        /// <summary>확인(초기화 실행)·취소 버튼 오브젝트 이름.</summary>
        public const string OkName = "ConfirmOk", CancelName = "ConfirmCancel";

        /// <summary>
        /// 확인 카드 안내(번역 키) — 무엇이 지워지고 무엇이 남는지 함께 적는다(C14). 전에는 "처음 상태로 되돌린다"뿐이라 대화 기록·기억까지
        /// 지워지는지, 자비스 "다시 묻지 않기" 목록은 어떻게 되는지 알 수 없었다. 목록은 이제 초기화가 함께 비운다(SaveController.ResetSettings).
        /// </summary>
        public const string NoticeText = "설정을 처음 상태로 되돌립니다. 되돌린 뒤 자동으로 재시작됩니다.\n"
            + "지워지는 것: 이 PC의 클라이언트 설정(서버 주소·그래픽·음성·잠금과 비밀번호·캐릭터 배치·자비스 허용, '다시 묻지 않기' 목록)\n"
            + "남는 것: 서버의 대화 기록·기억·서버 설정, 캐릭터 파일, 자비스 메모·타이머, 표시 언어";
        const string OkLabel = "초기화", CancelLabel = "취소";
        /// <summary>한 줄 안내의 높이(px) — 여러 줄이면 그만큼 자란다(최소 높이로 둔다).</summary>
        const float NoticeMinHeight = 34f;
        /// <summary>버튼 줄 높이(px) — 카드 세로 레이아웃이 자식 높이를 정하게 되면서 LayoutElement로 고정한다.</summary>
        const float ConfirmRowHeight = 50f;

        /// <summary>
        /// MainScene을 열어 잠금 탭 ConfirmCard를 초기화 탭 Content 끝에 복제(또는 기존 카드 재사용)하고
        /// 비활성·영속 콜 제거·문구 교체 뒤 SelfCheck를 거쳐 저장한다. 원본·대상 경로가 없으면 예외로 중단.
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Reset Tab")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var panel = FindInScene(scene, PanelPath) ?? throw new Exception(PanelPath + " 없음");
            var lockCard = panel.Find(LockCardPath) ?? throw new Exception(LockCardPath + " 없음(복제 원본)");
            var content = panel.Find(ResetContentPath) ?? throw new Exception(ResetContentPath + " 없음");

            // 이미 있으면 재사용한다 — 매번 지웠다 새로 만들면 내용이 같은데도 fileID가 바뀌어
            // 씬 diff가 생긴다(구분선에서 같은 문제를 겪었다).
            var card = content.Find(CardName);
            if (card == null)
            {
                var go = Object.Instantiate(lockCard.gameObject, content);
                go.name = CardName;
                UnpackIfInstance(go);
                card = go.transform;
            }
            card.SetAsLastSibling();
            card.gameObject.SetActive(false);   // 버튼을 누르기 전에는 접혀 있다
            ClearPersistentCallsInTree(card);   // 잠금 탭 배선이 딸려오면 엉뚱한 동작을 한다

            SetText(card.Find(NoticeName), NoticeText);
            SetText(FindLabel(card, OkName), OkLabel);
            SetText(FindLabel(card, CancelName), CancelLabel);
            FitNoticeHeight(card);

            SelfCheck(panel, lockCard, content, card);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            Debug.Log("[ResetTabBaker] OK — 초기화 탭 인라인 확인 카드");
        }

        /// <summary>검증만(씬 저장 없음) — 문구·여러 줄 배치·버튼·영속 호출·외관.</summary>
        [MenuItem("Tools/OpenMascotAI/Verify Reset Tab")]
        public static void Verify()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var panel = FindInScene(scene, PanelPath) ?? throw new Exception(PanelPath + " 없음");
            var lockCard = panel.Find(LockCardPath) ?? throw new Exception(LockCardPath + " 없음(복제 원본)");
            var content = panel.Find(ResetContentPath) ?? throw new Exception(ResetContentPath + " 없음");
            var card = content.Find(CardName) ?? throw new Exception(CardName + " 없음");
            SelfCheck(panel, lockCard, content, card);
            Debug.Log("[ResetTabBaker] VERIFY OK");
        }

        /// <summary>
        /// 여러 줄 안내가 들어가게 — 카드 세로 레이아웃이 자식 높이를 정하고(childControlHeight), 안내는 줄바꿈해 글 높이만큼(최소 한 줄 높이),
        /// 머리(28, 기존 LayoutElement)·버튼 줄(50)은 LayoutElement로 고정한다. 전에는 자식 높이를 각자 들고 있어 안내가 한 줄 말줄임이었다.
        /// 이 카드를 복제하는 서버 재부팅 확인 카드(InlineConfirmCard)도 같은 배치를 물려받는다(긴 문구도 잘리지 않는다).
        /// </summary>
        static void FitNoticeHeight(Transform card)
        {
            var vlg = card.GetComponent<VerticalLayoutGroup>() ?? throw new Exception("확인 카드에 VerticalLayoutGroup 없음");
            vlg.childControlHeight = true;
            vlg.childForceExpandHeight = false;
            MarkChanged(vlg);

            var notice = card.Find(NoticeName)?.GetComponent<TMP_Text>() ?? throw new Exception("Notice TMP 없음");
            notice.textWrappingMode = TextWrappingModes.Normal;
            notice.overflowMode = TextOverflowModes.Overflow;
            MarkChanged(notice);
            SetMinHeight(notice.gameObject, NoticeMinHeight, -1f);

            var row = card.Find("ConfirmRow") ?? throw new Exception("ConfirmRow 없음");
            SetMinHeight(row.gameObject, ConfirmRowHeight, ConfirmRowHeight);
        }

        /// <summary>LayoutElement 최소·선호 높이(선호가 음수면 쓰지 않음 — 글 높이를 따른다). 없으면 붙인다.</summary>
        static void SetMinHeight(GameObject go, float minHeight, float preferredHeight)
        {
            var le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.minHeight = minHeight;
            le.preferredHeight = preferredHeight;
            MarkChanged(le);
        }

        // ── 검증 ────────────────────────────────────────────────────────────────
        /// <summary>
        /// 저장 전 자가 검증 — 카드 위치(마지막 자식·비활성), 문구·버튼 존재, 영속 onClick 부재,
        /// 잠금 탭 카드와 같은 외관(스프라이트·색), 초기화 탭 본체(Card/ResetRow) 보존을 확인하고 어긋나면 예외.
        /// </summary>
        static void SelfCheck(Transform panel, Transform lockCard, Transform content, Transform card)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }

            Must(card.parent == content, "확인 카드가 초기화 탭 Content의 자식이 아님");
            Must(card.GetSiblingIndex() == content.childCount - 1, "확인 카드가 Content의 마지막 자식이 아님(설명 카드 아래여야 한다)");
            Must(!card.gameObject.activeSelf, "확인 카드는 기본 비활성이어야 함");

            var notice = card.Find(NoticeName)?.GetComponent<TMP_Text>();
            Must(notice != null && notice.text == NoticeText, "Notice 문구 불일치");
            // 여러 줄 안내(C14) — 줄바꿈하고 카드가 글 높이를 따라 자라야 한다.
            Must(notice.textWrappingMode == TextWrappingModes.Normal, "Notice가 줄바꿈하지 않는다 — 범위 안내가 한 줄로 잘린다");
            var cardVlg = card.GetComponent<VerticalLayoutGroup>();
            Must(cardVlg != null && cardVlg.childControlHeight, "확인 카드가 자식 높이를 정하지 않는다 — 여러 줄 안내가 카드 밖으로 넘친다");
            var noticeLe = notice.GetComponent<LayoutElement>();
            Must(noticeLe != null && Mathf.Approximately(noticeLe.minHeight, NoticeMinHeight), "Notice 최소 높이");
            var rowLe = card.Find("ConfirmRow")?.GetComponent<LayoutElement>();
            Must(rowLe != null && Mathf.Approximately(rowLe.preferredHeight, ConfirmRowHeight), "버튼 줄 높이가 고정되지 않았다 — 버튼 줄이 접힌다");
            var headerLe = card.Find("CardHeader")?.GetComponent<LayoutElement>();
            Must(headerLe != null && headerLe.preferredHeight > 0f, "카드 머리 높이가 고정되지 않았다");
            var ok = card.GetComponentsInChildren<Button>(true);
            Must(FindByName(card, OkName)?.GetComponent<Button>() != null, OkName + " 버튼 없음");
            Must(FindByName(card, CancelName)?.GetComponent<Button>() != null, CancelName + " 버튼 없음");
            Must(TextOf(FindLabel(card, OkName)) == OkLabel, $"{OkName} 라벨이 '{OkLabel}'이 아님");
            Must(TextOf(FindLabel(card, CancelName)) == CancelLabel, $"{CancelName} 라벨이 '{CancelLabel}'이 아님");

            foreach (var b in ok)
                Must(new SerializedObject(b).FindProperty("m_OnClick.m_PersistentCalls.m_Calls").arraySize == 0,
                    "영속 onClick 잔존: " + b.name + " (배선은 런타임 전용)");

            // 잠금 탭 카드와 같은 외관이어야 한다 — 프리팹 원본(구 디자인)이 섞이면 여기서 걸린다.
            foreach (var rel in new[] { "", "ConfirmRow/" + OkName, "ConfirmRow/" + CancelName })
            {
                var a = (rel.Length == 0 ? lockCard : lockCard.Find(rel))?.GetComponent<Image>();
                var b = (rel.Length == 0 ? card : card.Find(rel))?.GetComponent<Image>();
                if (a == null || b == null) continue;
                Must(a.sprite == b.sprite && a.type == b.type
                     && Mathf.Abs(a.color.r - b.color.r) < 0.01f && Mathf.Abs(a.color.g - b.color.g) < 0.01f
                     && Mathf.Abs(a.color.b - b.color.b) < 0.01f && Mathf.Abs(a.color.a - b.color.a) < 0.01f,
                    $"확인 카드/{rel} 외관이 잠금 탭 카드와 다름(구 디자인 잔존)");
            }

            // 초기화 페이지 본체가 훼손되지 않았는지 — 자비스 탭이 이 페이지를 복제 원본으로 쓴다.
            var resetCard = content.Find("Card");
            Must(resetCard != null && resetCard.Find("ResetRow") != null, "초기화 탭 Card/ResetRow가 사라짐");
        }

        // ── 유틸 ────────────────────────────────────────────────────────────────
        /// <summary>카드 안 buttonName 버튼의 라벨(TMP) 트랜스폼. 버튼이나 라벨이 없으면 null.</summary>
        static Transform FindLabel(Transform card, string buttonName)
        {
            var btn = FindByName(card, buttonName);
            var tmp = btn != null ? btn.GetComponentInChildren<TMP_Text>(true) : null;
            return tmp != null ? tmp.transform : null;
        }

        /// <summary>t의 TMP 텍스트. t나 TMP가 없으면 null.</summary>
        static string TextOf(Transform t)
        {
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            return tmp != null ? tmp.text : null;
        }

        /// <summary>t의 TMP 텍스트를 text로 바꾸고 dirty 표시. TMP가 없으면 예외, 이미 같은 값이면 건드리지 않는다(멱등).</summary>
        static void SetText(Transform t, string text)
        {
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            if (tmp == null) throw new Exception("TMP 없음: " + (t != null ? t.name : "(null)"));
            if (tmp.text == text) return;
            tmp.text = text;
            MarkChanged(tmp);
        }

        /// <summary>root 서브트리(비활성 포함)에서 이름이 name인 첫 트랜스폼. 없으면 null.</summary>
        static Transform FindByName(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        /// <summary>서브트리의 Button.onClick 영속 콜 제거 — 배선은 런타임 전용.</summary>
        static void ClearPersistentCallsInTree(Transform root)
        {
            foreach (var b in root.GetComponentsInChildren<Button>(true))
            {
                var so = new SerializedObject(b);
                var calls = so.FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
                if (calls != null && calls.arraySize > 0) { calls.arraySize = 0; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
        }

        /// <summary>복제본이 프리팹 인스턴스 루트면 완전히 언팩한다 — 프리팹 링크가 남으면 이름·문구 변경이 오버라이드로만 기록된다.</summary>
        static void UnpackIfInstance(GameObject go)
        {
            if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }

        /// <summary>"루트이름/자식/경로" 형식의 경로를 씬 루트부터 따라가 찾는다. 없으면 null.</summary>
        static Transform FindInScene(Scene scene, string path)
        {
            int slash = path.IndexOf('/');
            string rootName = slash < 0 ? path : path.Substring(0, slash);
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != rootName) continue;
                return slash < 0 ? root.transform : root.transform.Find(path.Substring(slash + 1));
            }
            return null;
        }

        /// <summary>변경을 dirty로 표시하고, 프리팹 인스턴스 안이면 오버라이드로 기록한다(안 하면 씬 저장에서 사라진다).</summary>
        static void MarkChanged(Object c)
        {
            EditorUtility.SetDirty(c);
            if (PrefabUtility.IsPartOfPrefabInstance(c))
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }
    }
}

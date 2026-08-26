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

        public const string CardName = "ConfirmCard";
        public const string NoticeName = "Notice";
        public const string OkName = "ConfirmOk", CancelName = "ConfirmCancel";

        const string NoticeText = "설정을 처음 상태로 되돌립니다. 되돌린 뒤 자동으로 재시작됩니다.";
        const string OkLabel = "초기화", CancelLabel = "취소";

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

            SelfCheck(panel, lockCard, content, card);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[ResetTabBaker] OK — 초기화 탭 인라인 확인 카드");
        }

        // ── 검증 ────────────────────────────────────────────────────────────────
        static void SelfCheck(Transform panel, Transform lockCard, Transform content, Transform card)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }

            Must(card.parent == content, "확인 카드가 초기화 탭 Content의 자식이 아님");
            Must(card.GetSiblingIndex() == content.childCount - 1, "확인 카드가 Content의 마지막 자식이 아님(설명 카드 아래여야 한다)");
            Must(!card.gameObject.activeSelf, "확인 카드는 기본 비활성이어야 함");

            var notice = card.Find(NoticeName)?.GetComponent<TMP_Text>();
            Must(notice != null && notice.text == NoticeText, "Notice 문구 불일치");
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
        static Transform FindLabel(Transform card, string buttonName)
        {
            var btn = FindByName(card, buttonName);
            var tmp = btn != null ? btn.GetComponentInChildren<TMP_Text>(true) : null;
            return tmp != null ? tmp.transform : null;
        }

        static string TextOf(Transform t)
        {
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            return tmp != null ? tmp.text : null;
        }

        static void SetText(Transform t, string text)
        {
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            if (tmp == null) throw new Exception("TMP 없음: " + (t != null ? t.name : "(null)"));
            if (tmp.text == text) return;
            tmp.text = text;
            MarkChanged(tmp);
        }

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

        static void UnpackIfInstance(GameObject go)
        {
            if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }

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

        static void MarkChanged(Component c)
        {
            EditorUtility.SetDirty(c);
            if (PrefabUtility.IsPartOfPrefabInstance(c))
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }
    }
}

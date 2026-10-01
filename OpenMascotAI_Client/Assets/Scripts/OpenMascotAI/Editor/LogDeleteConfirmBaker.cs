// ──────────────────────────────────────────────────────────────────────────────
// Editor/LogDeleteConfirmBaker.cs
// MainScene 로그창 삭제 확인 카드(LogPanel/AllDeleteAlert — AlartDimmer Variant 프리팹 인스턴스)의 문구·크기를 굽는 증분 베이커(C5).
// 문구는 Layout/LogDeletePrompt.AllMessage(번역 키와 같은 원문 — "이 대화들에서 추출한 기억도 함께 지워지며 되돌릴 수 없습니다")로 바꾸고,
// 세 줄 안내가 들어가게 카드를 넓힌다(300×200 → 460×250, 본문 110 → 160). 이 카드 하위 값만 프리팹 오버라이드로 바꾸고 다른 오브젝트는 건드리지 않는다.
// 한 건 삭제 문구는 런타임(LogController.ShowDeleteConfirm)이 같은 카드에 넣는다. 버튼의 영속 호출(DeleteAllLogs(bool))은 그대로 둔다.
// 메뉴 Tools/OpenMascotAI/Bake Log Delete Confirm 또는 -executeMethod ...LogDeleteConfirmBaker.Bake(저장), Verify(저장 없이 검사). 멱등.
// EN: Incremental scene baker for the log window's delete confirmation card (C5): sets the delete-all copy (LogDeletePrompt.AllMessage,
//     warns about extracted memories) and enlarges the card so three lines fit. Touches only this card's overrides; keeps the
//     buttons' persistent DeleteAllLogs(bool) calls. Bake saves; Verify only checks.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Layout;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>로그창 삭제 확인 카드 베이크(증분·멱등) + 저장 없는 검증.</summary>
    public static class LogDeleteConfirmBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        /// <summary>카드 경로(씬 루트부터).</summary>
        public const string CardPath = "GUI/TotalCanvas/LogPanel/AllDeleteAlert";
        /// <summary>카드 크기 — 세 줄 안내(한국어 20pt·영어 번역)가 줄바꿈돼도 들어가는 폭·높이.</summary>
        public static readonly Vector2 AlertSize = new Vector2(460f, 250f);
        /// <summary>본문(Main) 높이 — 머리 40 + 본문 + 버튼 줄 50 = AlertSize.y.</summary>
        public const float MainHeight = 160f;
        const float HeadHeight = 40f, BottomHeight = 50f;

        /// <summary>카드 문구·크기를 굽고 SelfCheck 뒤 씬을 저장한다. 카드·하위 요소가 없으면 예외.</summary>
        [MenuItem("Tools/OpenMascotAI/Bake Log Delete Confirm")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var card = FindInScene(scene, CardPath) ?? throw new Exception(CardPath + " 없음");
            var alert = card.Find("Alert") as RectTransform ?? throw new Exception("Alert 없음");
            var main = alert.Find("Main") as RectTransform ?? throw new Exception("Alert/Main 없음");
            var text = main.Find("Text (TMP)")?.GetComponent<TMP_Text>() ?? throw new Exception("Alert/Main/Text (TMP) 없음");

            if (alert.sizeDelta != AlertSize) { alert.sizeDelta = AlertSize; MarkChanged(alert); }
            if (!Mathf.Approximately(main.sizeDelta.y, MainHeight))
            {
                main.sizeDelta = new Vector2(main.sizeDelta.x, MainHeight);
                MarkChanged(main);
            }
            if (text.text != LogDeletePrompt.AllMessage) { text.text = LogDeletePrompt.AllMessage; MarkChanged(text); }

            SelfCheck(card);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[LogDeleteConfirmBaker] OK — " + CardPath);
        }

        /// <summary>검증만(씬 저장 없음) — 구운 카드가 규칙(문구·크기·글자 크기 토큰·버튼 영속 호출)과 맞는지. 어긋나면 예외.</summary>
        [MenuItem("Tools/OpenMascotAI/Verify Log Delete Confirm")]
        public static void Verify()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var card = FindInScene(scene, CardPath) ?? throw new Exception(CardPath + " 없음");
            SelfCheck(card);
            Debug.Log("[LogDeleteConfirmBaker] VERIFY OK — " + CardPath);
        }

        /// <summary>
        /// 카드 검사 — 문구 = LogDeletePrompt.AllMessage, 카드·본문 크기, 머리+본문+버튼 줄 = 카드 높이, 본문 글자 크기 = FontDialog(토큰),
        /// [삭제] = DeleteAllLogs(true)·[취소] = DeleteAllLogs(false) 영속 호출, ✕(DialogClose) 존재. 어긋나면 예외.
        /// </summary>
        static void SelfCheck(Transform card)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            var alert = card.Find("Alert") as RectTransform;
            Must(alert != null, "Alert 없음");
            Must(alert.sizeDelta == AlertSize, $"Alert 크기 {alert.sizeDelta} (기대 {AlertSize})");
            var head = alert.Find("Head") as RectTransform;
            var main = alert.Find("Main") as RectTransform;
            var bottom = alert.Find("Bottom") as RectTransform;
            Must(head != null && main != null && bottom != null, "Head/Main/Bottom 없음");
            Must(Mathf.Approximately(main.sizeDelta.y, MainHeight), $"본문 높이 {main.sizeDelta.y} (기대 {MainHeight})");
            Must(Mathf.Approximately(head.sizeDelta.y, HeadHeight) && Mathf.Approximately(bottom.sizeDelta.y, BottomHeight),
                "머리·버튼 줄 높이가 바뀌었다 — 카드 높이 산수가 깨진다");
            Must(Mathf.Approximately(HeadHeight + MainHeight + BottomHeight, AlertSize.y), "머리+본문+버튼 줄 ≠ 카드 높이");

            var text = main.Find("Text (TMP)")?.GetComponent<TMP_Text>();
            Must(text != null, "본문 TMP 없음");
            Must(text.text == LogDeletePrompt.AllMessage, "본문 문구가 LogDeletePrompt.AllMessage가 아니다");
            Must(Mathf.Approximately(text.fontSize, UiTheme.FontDialog), $"본문 글자 크기 {text.fontSize} (기대 FontDialog {UiTheme.FontDialog})");
            Must(text.textWrappingMode != TextWrappingModes.NoWrap, "본문은 줄바꿈해야 한다");

            CheckAnswer(bottom.Find("ok"), true, Must);
            CheckAnswer(bottom.Find("cancel"), false, Must);
            Must(alert.Find("DialogClose")?.GetComponent<Button>() != null, "✕(DialogClose) 없음");
        }

        /// <summary>[삭제]/[취소] 버튼의 영속 호출이 LogController.DeleteAllLogs(expected)인지.</summary>
        static void CheckAnswer(Transform button, bool expected, Action<bool, string> must)
        {
            must(button != null, (expected ? "ok" : "cancel") + " 버튼 없음");
            var b = button.GetComponent<Button>();
            must(b != null, button.name + ": Button 없음");
            var calls = new SerializedObject(b).FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
            must(calls != null && calls.arraySize == 1, button.name + ": 영속 호출이 1건이 아니다");
            var call = calls.GetArrayElementAtIndex(0);
            must(call.FindPropertyRelative("m_MethodName").stringValue == "DeleteAllLogs", button.name + ": DeleteAllLogs가 아니다");
            must(call.FindPropertyRelative("m_Arguments.m_BoolArgument").boolValue == expected,
                button.name + $": 인자가 {expected}가 아니다");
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

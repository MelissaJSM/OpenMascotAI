// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/NewConversationCardBaker.cs
// "새 대화 시작" 확인 카드(Dimmers/NewConversationAlert — ServerFeatureUiBaker가 만들었다)의 본문 문구만 NewConversationRequest.ConfirmBody로 다시 굽는다
// (대화 세션 2026-10-08: "지금 대화는 목록에 남고…"). ServerFeatureUiBaker는 2026-10-07 설정 탭 재정리 뒤 Bake 금지(보관용)라 이 작은 베이커를 둔다.
// 머리·버튼 라벨은 그대로이고 Verify가 네 문구를 모두 대조한다. 실행: 메뉴 Tools/OpenMascotAI/Bake New Conversation Card Text 또는
// -executeMethod OpenMascotAI.EditorTools.NewConversationCardBaker.Bake(저장)·Verify(저장 없이 검사). 멱등. 씬만 저장.
// EN: Re-bakes only the body text of the "start a new conversation" confirm card from NewConversationRequest.ConfirmBody
//     (ServerFeatureUiBaker is retired for Bake); Verify checks title/body/button labels.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Server.Protocol;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OpenMascotAI.EditorTools
{
    /// <summary>새 대화 확인 카드 본문 문구 재베이크 + 검증.</summary>
    public static class NewConversationCardBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string PopupPath = ServerFeatureUiBaker.DimmersPath + "/" + NewConversationPrompt.PopupName;

        /// <summary>본문을 상수로 맞추고 SelfCheck 뒤 씬 저장.</summary>
        [MenuItem("Tools/OpenMascotAI/Bake New Conversation Card Text")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var popup = LogToolbarBaker.FindInScene(scene, PopupPath) ?? throw new Exception(PopupPath + " 없음 — ServerFeatureUiBaker가 먼저 만들었어야 한다");
            var body = TextOf(popup, "Alert/Main/Text (TMP)") ?? throw new Exception("카드 본문 TMP 없음");
            body.text = NewConversationRequest.ConfirmBody;
            LogToolbarBaker.MarkChanged(body);
            SelfCheck(popup);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            Debug.Log("[NewConversationCardBaker] OK — 본문: " + NewConversationRequest.ConfirmBody);
        }

        /// <summary>검증만(씬 저장 없음).</summary>
        [MenuItem("Tools/OpenMascotAI/Verify New Conversation Card Text")]
        public static void Verify()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var popup = LogToolbarBaker.FindInScene(scene, PopupPath) ?? throw new Exception(PopupPath + " 없음");
            SelfCheck(popup);
            Debug.Log("[NewConversationCardBaker] VERIFY OK");
        }

        /// <summary>머리·본문·확인·취소 네 문구가 NewConversationRequest 상수와 같은지, 카드가 기본 꺼짐인지.</summary>
        static void SelfCheck(Transform popup)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            Must(!popup.gameObject.activeSelf, "카드는 기본 꺼짐");
            Must(TextOf(popup, "Alert/Head/Text (TMP)")?.text == NewConversationRequest.ConfirmTitle, "카드 머리 문구");
            Must(TextOf(popup, "Alert/Main/Text (TMP)")?.text == NewConversationRequest.ConfirmBody, "카드 본문 문구");
            Must(popup.Find(NewConversationPrompt.OkPath)?.GetComponentInChildren<TMP_Text>(true)?.text == NewConversationRequest.ConfirmOk, "확인 버튼 라벨");
            Must(popup.Find(NewConversationPrompt.CancelPath)?.GetComponentInChildren<TMP_Text>(true)?.text == NewConversationRequest.ConfirmCancel, "취소 버튼 라벨");
        }

        /// <summary>root 아래 path의 TMP 글자 컴포넌트(경로나 컴포넌트가 없으면 null).</summary>
        static TMP_Text TextOf(Transform root, string path) => root.Find(path)?.GetComponent<TMP_Text>();
    }
}

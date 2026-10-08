// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
//    새로 만들며 합친 행이 사라진다. 꼭 돌렸다면 SettingsLayoutBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것). 보관용.
// Editor/ServerFeatureUiBaker.cs
// MainScene에 클라이언트 기능 1(K8)의 씬 UI를 굽는 증분 베이커 — ① 서버 탭: "서버 상태" 값 칸을 넓혀 외부 전송 꼬리(F5)가 들어가게 하고,
// "서버 연결 설정" 카드의 서버 포트 행 바로 아래에 "접속 토큰" 행(가린 입력칸 + [보기], 보안 S2 2단계)과 안내 줄을 끼운다.
// ② 기타 탭: '마이크·리얼톡 복원' 카드 바로 아래에 "하루 첫 인사" 토글 카드(F22, 기본 켬)를 끼우고 ToggleManager.toggles[17]에 등록한다.
//    Verify는 ②를 보지 않는다 — 2026-10-07 설정 탭 재정리(SettingsLayoutBaker)가 RestoreLastStateCard·DailyGreetingCard를 StartupCard로 합쳐 이 검사는 더 이상 맞지 않고, 기타 탭 배치는 SettingsLayoutBaker와 기동 자가 점검이 지킨다(2026-10-08).
// ③ Dimmers: "새 대화 시작" 확인 카드(F3, AlartDimmerReset 다크 팝업을 복제 — [새 대화 시작]/[취소]/✕)를 만든다.
// 이 요소들 말고는 건드리지 않는다. 배선은 런타임(AccessTokenRow·UiRuntimeBootstrap.Tabs·NewConversationPrompt·SettingsBindingInstaller).
// 메뉴 Tools/OpenMascotAI/Bake Server Feature UI 또는 -executeMethod OpenMascotAI.EditorTools.ServerFeatureUiBaker.Bake(저장)·Verify(저장 없이 검사).
// 멱등(있으면 재사용해 값만 맞춘다). 씬만 저장한다 — 동적 폰트 아틀라스(Assets/Fonts, git 제외 사용자 파일)를 저장하지 않으려고
// AssetDatabase.SaveAssets는 부르지 않는다(SettingsSaveUiBaker와 같은 규칙).
// EN: Incremental scene baker for the K8 client features: widens the server-status value (outbound tail), inserts the access-token
//     row (masked input + show button) and its hint under the server port row, adds the "first greeting of the day" toggle card in
//     the Etc tab (toggles[17]) and creates the "start a new conversation" confirm card under Dimmers. Bake saves the scene only;
//     Verify checks without saving (since 2026-10-08 it skips the Etc-tab card, merged into StartupCard by the settings reorg). Idempotent.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.GUI.SettingsUi;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Layout;
using OpenMascotAI.Server.Protocol;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>K8 씬 UI(서버 탭 상태 값 폭·접속 토큰 행, 기타 탭 하루 첫 인사 카드, 새 대화 확인 카드) 베이크(증분·멱등) + 저장 없는 검증.</summary>
    public static class ServerFeatureUiBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        /// <summary>서버 탭 본문(씬 루트부터).</summary>
        public const string MonitoringContentPath = "GUI/TotalCanvas/SettingPanel/ContentArea/Monitoring/Viewport/Content";
        /// <summary>기타 탭 본문.</summary>
        public const string EtcContentPath = "GUI/TotalCanvas/SettingPanel/ContentArea/Etc/Viewport/Content";
        /// <summary>팝업 컨테이너.</summary>
        public const string DimmersPath = "GUI/TotalCanvas/Dimmers";

        // ── ① 서버 탭 ──
        /// <summary>"서버 상태" 값 칸 폭 — "정상 · API 모드(openai) · 웹 검색 켬"과 버전 안내가 한두 줄에 들어가는 폭(왼쪽 라벨 200px과 겹치지 않는다).</summary>
        public const float StatusValueWidth = 440f;
        /// <summary>접속 토큰 행의 복제 원본(같은 카드의 입력 행).</summary>
        const string PortRowName = "ServerPort", PortLabelName = "ServerPortText", PortInputName = "ServerPortInput";
        /// <summary>[보기] 버튼의 복제 원본(서버 IP 행의 MyIP 버튼 — 같은 카드의 작은 버튼 외관).</summary>
        const string IpRowName = "IP", MyIpButtonName = "MyIPViewButton";
        /// <summary>접속 토큰 입력칸 폭·오른쪽 여백(서버 포트 입력칸과 같다), [보기] 버튼 폭·입력칸과의 간격.</summary>
        const float TokenInputWidth = 280f, TokenInputRightInset = 16f, RevealWidth = 80f, RevealGap = 8f;
        /// <summary>안내 줄 높이 — 두 줄(FontSmall)이 들어간다.</summary>
        const float HintHeight = 40f, HintInset = 16f;

        // ── ② 기타 탭 ──
        /// <summary>하루 첫 인사 카드 이름.</summary>
        public const string GreetingCardName = "DailyGreetingCard";
        /// <summary>카드 안 토글 행 이름 — ToggleManager.toggles[17].</summary>
        public const string GreetingToggleName = "IsDailyGreeting";
        /// <summary>카드 머리(번역 키) — 서버 설명서(memory.md)에 적힌 설정 이름 그대로.</summary>
        public const string GreetingHeader = "하루 첫 인사";   // loc-key
        /// <summary>토글 행 라벨(번역 키).</summary>
        public const string GreetingRowLabel = "그날 처음 연결되면 캐릭터가 먼저 인사하기";   // loc-key
        /// <summary>토글 행 라벨 폭 — 다른 행(290px)보다 넓혀 줄바꿈 없이(영어 포함) 스위치 앞까지 쓴다.</summary>
        const float GreetingLabelWidth = 520f;
        const string RestoreCardName = "RestoreLastStateCard", RestoreToggleName = "IsRestoreLastState";
        const int RestoreToggleIndex = 16;   // UISettingEnums.TogglesEnum.IsRestoreLastState
        const int GreetingToggleIndex = 17;  // UISettingEnums.TogglesEnum.IsDailyGreeting

        // ── ③ 새 대화 확인 카드 ──
        const string AlertSourceName = "AlartDimmerReset";
        /// <summary>카드·본문 크기 — 세 줄 안내(한국어 20pt·영어 번역)가 들어간다(로그 삭제 확인 카드와 같은 크기).</summary>
        static readonly Vector2 AlertSize = new Vector2(460f, 250f);
        const float MainHeight = 160f;
        /// <summary>딤 상자 크기 — 카드(460)보다 넓게.</summary>
        static readonly Vector2 DimSize = new Vector2(520f, 650f);
        /// <summary>버튼 크기·가장자리 여백 — 영어 라벨("Start a new chat")까지 들어가는 폭.</summary>
        const float ButtonWidth = 150f, ButtonHeight = 33f, ButtonInset = 30f;

        /// <summary>요소를 굽고 SelfCheck 뒤 씬을 저장한다. 원본·대상 경로가 없으면 예외(저장하지 않는다).</summary>
        [MenuItem("Tools/OpenMascotAI/Bake Server Feature UI")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var monitoring = FindInScene(scene, MonitoringContentPath) ?? throw new Exception(MonitoringContentPath + " 없음");
            var etc = FindInScene(scene, EtcContentPath) ?? throw new Exception(EtcContentPath + " 없음");
            var dimmers = FindInScene(scene, DimmersPath) ?? throw new Exception(DimmersPath + " 없음");
            var tm = Object.FindFirstObjectByType<ToggleManager>(FindObjectsInactive.Include) ?? throw new Exception("ToggleManager 없음");

            EnsureStatusValueWidth(monitoring);
            EnsureTokenRow(monitoring);
            EnsureGreetingCard(etc, tm);
            EnsurePopup(dimmers);

            SelfCheck(monitoring, etc, dimmers, tm);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            Debug.Log("[ServerFeatureUiBaker] OK — 상태 값 폭·접속 토큰 행·하루 첫 인사 카드·새 대화 확인 카드");
        }

        /// <summary>검증만(씬 저장 없음).</summary>
        [MenuItem("Tools/OpenMascotAI/Verify Server Feature UI")]
        public static void Verify()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var monitoring = FindInScene(scene, MonitoringContentPath) ?? throw new Exception(MonitoringContentPath + " 없음");
            var etc = FindInScene(scene, EtcContentPath) ?? throw new Exception(EtcContentPath + " 없음");
            var dimmers = FindInScene(scene, DimmersPath) ?? throw new Exception(DimmersPath + " 없음");
            var tm = Object.FindFirstObjectByType<ToggleManager>(FindObjectsInactive.Include) ?? throw new Exception("ToggleManager 없음");
            SelfCheck(monitoring, etc, dimmers, tm);
            Debug.Log("[ServerFeatureUiBaker] VERIFY OK");
        }

        // ── ① 서버 탭 ─────────────────────────────────────────────────────────────

        /// <summary>"서버 상태" 값 칸(ServerStatusValue)을 넓히고, 넘치면 말줄임(옆 행과 겹쳐 그려지지 않게). 오른쪽 기준·높이는 그대로.</summary>
        static void EnsureStatusValueWidth(Transform monitoring)
        {
            var value = FindByName(monitoring, "ServerStatusValue") as RectTransform ?? throw new Exception("ServerStatusValue 없음");
            value.sizeDelta = new Vector2(StatusValueWidth, value.sizeDelta.y);
            MarkChanged(value);
            var tmp = value.GetComponent<TMP_Text>() ?? throw new Exception("ServerStatusValue TMP 없음");
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            MarkChanged(tmp);
        }

        /// <summary>
        /// "서버 연결 설정" 카드의 서버 포트 행 바로 아래에 접속 토큰 행(서버 포트 행 복제 — 라벨 "접속 토큰", 가린 입력칸, 왼쪽에 [보기])과
        /// 그 아래 안내 줄을 둔다. 있으면 재사용해 값만 맞춘다. 영속 이벤트는 지운다(배선은 런타임 전용). 카드 높이를 자식 합으로 맞춘다.
        /// </summary>
        static void EnsureTokenRow(Transform monitoring)
        {
            var portRow = FindByName(monitoring, PortRowName) as RectTransform ?? throw new Exception(PortRowName + " 행 없음");
            var card = (RectTransform)portRow.parent;
            var ipRow = card.Find(IpRowName) ?? throw new Exception("서버 연결 설정 카드에 IP 행 없음");

            var row = card.Find(AccessTokenRow.RowName) as RectTransform;
            if (row == null)
            {
                var go = Object.Instantiate(portRow.gameObject, card);
                go.name = AccessTokenRow.RowName;
                TargetMonitorRowBaker.UnpackIfInstance(go);
                row = (RectTransform)go.transform;
                var srcLabel = row.Find(PortLabelName) ?? throw new Exception("복제 행에 " + PortLabelName + " 없음");
                srcLabel.name = AccessTokenRow.LabelName;
                var srcInput = row.Find(PortInputName) ?? throw new Exception("복제 행에 " + PortInputName + " 없음");
                srcInput.name = AccessTokenRow.InputName;
            }
            row.SetSiblingIndex(portRow.GetSiblingIndex() + 1);

            // 라벨
            var label = row.Find(AccessTokenRow.LabelName) ?? throw new Exception(AccessTokenRow.LabelName + " 없음");
            TargetMonitorRowBaker.SetText(label, AccessTokenRow.LabelText);
            MarkChanged(label.GetComponent<TMP_Text>());

            // 입력칸 — 비밀번호처럼 가린다(서버 규칙 최대 128자). 오른쪽 끝·폭은 서버 포트 입력칸과 같다.
            var inputRt = row.Find(AccessTokenRow.InputName) as RectTransform ?? throw new Exception(AccessTokenRow.InputName + " 없음");
            inputRt.anchorMin = inputRt.anchorMax = new Vector2(1f, 1f);
            inputRt.pivot = new Vector2(1f, 1f);
            inputRt.anchoredPosition = new Vector2(-TokenInputRightInset, 0f);
            inputRt.sizeDelta = new Vector2(TokenInputWidth, inputRt.sizeDelta.y);
            MarkChanged(inputRt);
            var input = inputRt.GetComponent<TMP_InputField>() ?? throw new Exception("접속 토큰 입력칸에 TMP_InputField 없음");
            input.contentType = TMP_InputField.ContentType.Password;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.characterLimit = AccessTokenRules.MaxChars;
            input.SetTextWithoutNotify("");
            MarkChanged(input);
            if (input.placeholder is TMP_Text placeholder)
            {
                placeholder.text = AccessTokenRow.PlaceholderText;
                MarkChanged(placeholder);
            }
            ClearPersistentCalls(row);

            // [보기] — 서버 IP 행의 MyIP 버튼 외관을 복제해 입력칸 왼쪽에 둔다.
            var reveal = row.Find(AccessTokenRow.RevealName) as RectTransform;
            if (reveal == null)
            {
                var srcBtn = ipRow.Find(MyIpButtonName) ?? throw new Exception("IP 행에 " + MyIpButtonName + " 없음");
                var go = Object.Instantiate(srcBtn.gameObject, row);
                go.name = AccessTokenRow.RevealName;
                TargetMonitorRowBaker.UnpackIfInstance(go);
                reveal = (RectTransform)go.transform;
            }
            reveal.anchorMin = reveal.anchorMax = new Vector2(1f, 0.5f);
            reveal.pivot = new Vector2(1f, 0.5f);
            reveal.anchoredPosition = new Vector2(-(TokenInputRightInset + TokenInputWidth + RevealGap), 0f);
            reveal.sizeDelta = new Vector2(RevealWidth, inputRt.sizeDelta.y);
            MarkChanged(reveal);
            var revealLabel = reveal.GetComponentInChildren<TMP_Text>(true) ?? throw new Exception("[보기] 라벨 TMP 없음");
            revealLabel.text = AccessTokenRow.ShowLabel;
            MarkChanged(revealLabel);
            ClearPersistentCalls(reveal);   // 복제 원본의 OnClickMyIP가 딸려 오면 누를 때마다 공인 IP 조회가 나간다

            // 안내 줄 — 행 바로 아래 형제(카드 세로 레이아웃이 쌓는다). 문구는 런타임(AccessTokenRow)이 값에 맞춰 바꾼다.
            var hint = card.Find(AccessTokenRow.HintName) as RectTransform;
            if (hint == null)
            {
                var go = new GameObject(AccessTokenRow.HintName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
                hint = (RectTransform)go.transform;
                hint.SetParent(card, false);
            }
            hint.SetSiblingIndex(row.GetSiblingIndex() + 1);
            hint.anchorMin = hint.anchorMax = new Vector2(0f, 1f);
            hint.pivot = new Vector2(0.5f, 1f);
            hint.sizeDelta = new Vector2(row.sizeDelta.x, HintHeight);
            MarkChanged(hint);
            var le = hint.GetComponent<LayoutElement>();
            le.minHeight = HintHeight;
            le.preferredHeight = HintHeight;
            MarkChanged(le);
            var hintTmp = hint.GetComponent<TMP_Text>();
            var bodyFont = label.GetComponent<TMP_Text>();
            hintTmp.font = bodyFont.font;
            hintTmp.fontSharedMaterial = bodyFont.fontSharedMaterial;
            hintTmp.text = AccessTokenRules.DefaultHint;
            hintTmp.fontSize = UiTheme.FontSmall;
            hintTmp.color = UiTheme.TextSecondary;
            hintTmp.alignment = TextAlignmentOptions.MidlineLeft;
            hintTmp.margin = new Vector4(HintInset, 0f, HintInset, 0f);
            hintTmp.textWrappingMode = TextWrappingModes.Normal;
            hintTmp.overflowMode = TextOverflowModes.Ellipsis;
            hintTmp.raycastTarget = false;
            MarkChanged(hintTmp);

            FitCardHeight(card);
        }

        /// <summary>카드 높이 = 위아래 여백 + 켜진 자식 높이 합 + 간격(세로 레이아웃이 자식 높이를 제어하지 않는 카드 — 런타임 레이아웃과 같은 값을 씬에 둔다).</summary>
        static void FitCardHeight(RectTransform card)
        {
            var vlg = card.GetComponent<VerticalLayoutGroup>() ?? throw new Exception(card.name + " 카드에 VerticalLayoutGroup 없음");
            float h = vlg.padding.top + vlg.padding.bottom;
            int n = 0;
            foreach (RectTransform child in card)
            {
                if (!child.gameObject.activeSelf) continue;
                var cle = child.GetComponent<LayoutElement>();
                if (cle != null && cle.ignoreLayout) continue;
                h += cle != null && cle.preferredHeight > 0f ? cle.preferredHeight : child.sizeDelta.y;
                n++;
            }
            if (n > 1) h += vlg.spacing * (n - 1);
            card.sizeDelta = new Vector2(card.sizeDelta.x, h);
            MarkChanged(card);
        }

        // ── ② 기타 탭 ─────────────────────────────────────────────────────────────

        /// <summary>
        /// '마이크·리얼톡 복원' 카드를 통째로 복제해 "하루 첫 인사" 카드로 — 머리·라벨을 바꾸고 기본 켬으로 두고, 원본 바로 아래(형제 순서 — 탭 본문이
        /// 세로 레이아웃이라 그 순서대로 쌓인다)에 끼운 뒤 ToggleManager.toggles[17]에 등록한다. 있으면 재사용해 값만 맞춘다.
        /// </summary>
        static void EnsureGreetingCard(Transform etc, ToggleManager tm)
        {
            var src = etc.Find(RestoreCardName) as RectTransform ?? throw new Exception(RestoreCardName + " 없음 — RestoreLastStateRowBaker 먼저");
            var card = etc.Find(GreetingCardName) as RectTransform;
            if (card == null)
            {
                var go = Object.Instantiate(src.gameObject, etc);
                go.name = GreetingCardName;
                TargetMonitorRowBaker.UnpackIfInstance(go);
                card = (RectTransform)go.transform;
                var srcRow = card.Find(RestoreToggleName) ?? throw new Exception("복제 카드에 " + RestoreToggleName + " 행 없음");
                srcRow.name = GreetingToggleName;
            }
            card.SetSiblingIndex(src.GetSiblingIndex() + 1);
            TargetMonitorRowBaker.SetText(card.Find("CardHeader"), GreetingHeader);
            MarkChanged(card.Find("CardHeader").GetComponent<TMP_Text>());
            var row = card.Find(GreetingToggleName) ?? throw new Exception(GreetingToggleName + " 행 없음");
            var label = row.Find("Text (TMP)") as RectTransform ?? throw new Exception(GreetingToggleName + "/Text (TMP) 없음");
            TargetMonitorRowBaker.SetText(label, GreetingRowLabel);
            label.sizeDelta = new Vector2(GreetingLabelWidth, label.sizeDelta.y);
            MarkChanged(label);
            MarkChanged(label.GetComponent<TMP_Text>());
            var toggle = row.GetComponent<Toggle>() ?? throw new Exception(GreetingToggleName + " 행에 Toggle 없음");
            toggle.SetIsOnWithoutNotify(true);   // 기본 켬(결정 G11) — 런타임 LoadAll이 저장값으로 맞추지만 씬 값도 기본과 같게
            MarkChanged(toggle);
            ClearPersistentCalls(card);
            TargetMonitorRowBaker.SetListElement(tm, "toggles", GreetingToggleIndex, toggle);
        }

        // ── ③ 새 대화 확인 카드 ────────────────────────────────────────────────────

        /// <summary>
        /// Dimmers/NewConversationAlert — 다크 팝업(AlartDimmerReset)을 씬 인스턴스째 복제(스킨 외관 공유)하고 언팩한 뒤 문구·크기·버튼을 맞춘다.
        /// 기본 꺼짐, 영속 onClick은 전부 지운다(원본의 초기화·취소 호출이 딸려 오면 누를 때 설정이 초기화된다 — 배선은 런타임 전용). ✕(DialogClose)는 원본 것.
        /// </summary>
        static void EnsurePopup(Transform dimmers)
        {
            var popup = dimmers.Find(NewConversationPrompt.PopupName) as RectTransform;
            if (popup == null)
            {
                var src = dimmers.Find(AlertSourceName) ?? throw new Exception("Dimmers/" + AlertSourceName + " 없음(복제 원본)");
                var go = Object.Instantiate(src.gameObject, dimmers);
                go.name = NewConversationPrompt.PopupName;
                TargetMonitorRowBaker.UnpackIfInstance(go);
                popup = (RectTransform)go.transform;
                popup.SetAsLastSibling();
            }
            popup.gameObject.SetActive(false);
            popup.sizeDelta = DimSize;
            MarkChanged(popup);

            var alert = popup.Find("Alert") as RectTransform ?? throw new Exception("Alert 없음");
            alert.sizeDelta = AlertSize;
            MarkChanged(alert);
            var main = alert.Find("Main") as RectTransform ?? throw new Exception("Alert/Main 없음");
            main.sizeDelta = new Vector2(main.sizeDelta.x, MainHeight);
            MarkChanged(main);
            TargetMonitorRowBaker.SetText(alert.Find("Head/Text (TMP)"), NewConversationRequest.ConfirmTitle);
            MarkChanged(alert.Find("Head/Text (TMP)").GetComponent<TMP_Text>());
            TargetMonitorRowBaker.SetText(main.Find("Text (TMP)"), NewConversationRequest.ConfirmBody);
            MarkChanged(main.Find("Text (TMP)").GetComponent<TMP_Text>());

            var ok = popup.Find(NewConversationPrompt.OkPath) as RectTransform ?? throw new Exception(NewConversationPrompt.OkPath + " 없음");
            var cancel = popup.Find(NewConversationPrompt.CancelPath) as RectTransform ?? throw new Exception(NewConversationPrompt.CancelPath + " 없음");
            PlaceButton(cancel, new Vector2(0f, 0.5f), new Vector2(ButtonInset, 0f));
            PlaceButton(ok, new Vector2(1f, 0.5f), new Vector2(-ButtonInset, 0f));
            SetButtonLabel(ok, NewConversationRequest.ConfirmOk);
            SetButtonLabel(cancel, NewConversationRequest.ConfirmCancel);
            ok.gameObject.SetActive(true);
            cancel.gameObject.SetActive(true);
            ClearPersistentCalls(popup);
        }

        /// <summary>버튼 자리 — 세로 가운데, 가로는 앵커(왼쪽·오른쪽)에 맞춘 피벗과 여백, 크기는 ButtonWidth×ButtonHeight.</summary>
        static void PlaceButton(RectTransform b, Vector2 anchor, Vector2 pos)
        {
            b.anchorMin = anchor;
            b.anchorMax = anchor;
            b.pivot = anchor;
            b.anchoredPosition = pos;
            b.sizeDelta = new Vector2(ButtonWidth, ButtonHeight);
            MarkChanged(b);
        }

        /// <summary>버튼 라벨(자식 TMP) 문구 — 줄바꿈 없이.</summary>
        static void SetButtonLabel(Transform button, string text)
        {
            var tmp = button.GetComponentInChildren<TMP_Text>(true) ?? throw new Exception(button.name + " 라벨 TMP 없음");
            tmp.text = text;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            MarkChanged(tmp);
        }

        // ── 검증 ──────────────────────────────────────────────────────────────────

        /// <summary>
        /// 구운 결과 검사 — 상태 값 폭·말줄임, 접속 토큰 행(자리·라벨·가린 입력칸·최대 길이·[보기]가 입력칸과 겹치지 않음·영속 호출 없음)과 안내 줄
        /// (자리·글자 크기·클릭 투과), 새 대화 확인 카드(기본 꺼짐·문구·크기·버튼 둘과 ✕·영속 호출 없음), 새 요소의 글자 크기가 UiTheme 토큰인지.
        /// 하루 첫 인사 카드 검사(②)는 2026-10-08부터 하지 않는다(설정 탭 재정리로 맞지 않음 — CheckGreetingCard에 보관). 어긋나면 예외.
        /// </summary>
        static void SelfCheck(Transform monitoring, Transform etc, Transform dimmers, ToggleManager tm)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            var allowed = new HashSet<float> { UiTheme.FontHeading, UiTheme.FontDialog, UiTheme.FontBody, UiTheme.FontTitle, UiTheme.FontMedium, UiTheme.FontSmall };
            void TokensOnly(Transform root)
            {
                foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
                    Must(allowed.Contains(t.fontSize), $"글자 크기 {t.fontSize}가 UiTheme 토큰이 아님: {TargetMonitorRowBaker.PathOf(t.transform)}");
            }
            void NoPersistentCalls(Transform root)
            {
                foreach (var b in root.GetComponentsInChildren<Button>(true))
                    Must(new SerializedObject(b).FindProperty("m_OnClick.m_PersistentCalls.m_Calls").arraySize == 0, "영속 onClick 잔존: " + b.name);
                foreach (var tg in root.GetComponentsInChildren<Toggle>(true))
                    Must(new SerializedObject(tg).FindProperty("onValueChanged.m_PersistentCalls.m_Calls").arraySize == 0, "영속 onValueChanged 잔존: " + tg.name);
                foreach (var f in root.GetComponentsInChildren<TMP_InputField>(true))
                {
                    var so = new SerializedObject(f);
                    foreach (var ev in new[] { "m_OnEndEdit", "m_OnValueChanged", "m_OnSubmit", "m_OnSelect", "m_OnDeselect" })
                    {
                        var calls = so.FindProperty(ev + ".m_PersistentCalls.m_Calls");
                        Must(calls == null || calls.arraySize == 0, $"입력칸 영속 {ev} 잔존: {f.name}");
                    }
                }
            }

            // ① 서버 탭
            var value = FindByName(monitoring, "ServerStatusValue") as RectTransform;
            Must(value != null && Mathf.Approximately(value.sizeDelta.x, StatusValueWidth), "서버 상태 값 칸 폭");
            Must(value.GetComponent<TMP_Text>().overflowMode == TextOverflowModes.Ellipsis, "서버 상태 값 칸은 넘치면 말줄임");
            var statusLabel = FindByName(monitoring, "ServerStatusText") as RectTransform;
            Must(statusLabel != null && statusLabel.anchoredPosition.x + statusLabel.sizeDelta.x
                 <= ((RectTransform)value.parent).sizeDelta.x - StatusValueWidth - 10f, "서버 상태 값 칸이 왼쪽 라벨과 겹친다");

            var portRow = FindByName(monitoring, PortRowName);
            Must(portRow != null, PortRowName + " 행 없음");
            var card = portRow.parent;
            var row = card.Find(AccessTokenRow.RowName) as RectTransform;
            Must(row != null, "접속 토큰 행 없음");
            Must(row.GetSiblingIndex() == portRow.GetSiblingIndex() + 1, "접속 토큰 행이 서버 포트 행 바로 아래가 아님");
            Must(TextOf(row.Find(AccessTokenRow.LabelName)) == AccessTokenRow.LabelText, "접속 토큰 라벨 문구");
            var inputRt = row.Find(AccessTokenRow.InputName) as RectTransform;
            var input = inputRt != null ? inputRt.GetComponent<TMP_InputField>() : null;
            Must(input != null, "접속 토큰 입력칸 없음");
            Must(input.contentType == TMP_InputField.ContentType.Password, "접속 토큰 입력칸이 가려지지 않는다(Password)");
            Must(input.characterLimit == AccessTokenRules.MaxChars, "접속 토큰 입력칸 최대 길이");
            Must(string.IsNullOrEmpty(input.text), "씬에 토큰 값이 구워져 있다");
            Must(input.placeholder is TMP_Text ph && ph.text == AccessTokenRow.PlaceholderText, "접속 토큰 자리표시 문구");
            var reveal = row.Find(AccessTokenRow.RevealName) as RectTransform;
            Must(reveal != null && reveal.GetComponent<Button>() != null, "[보기] 버튼 없음");
            Must(TextOf(reveal.GetComponentInChildren<TMP_Text>(true).transform) == AccessTokenRow.ShowLabel, "[보기] 라벨");
            float revealRight = -reveal.anchoredPosition.x, inputLeft = -inputRt.anchoredPosition.x + inputRt.sizeDelta.x;
            Must(revealRight >= inputLeft, "[보기] 버튼이 입력칸과 겹친다");
            var rowLabel = row.Find(AccessTokenRow.LabelName) as RectTransform;
            Must(rowLabel.anchoredPosition.x + rowLabel.sizeDelta.x <= row.sizeDelta.x - (revealRight + reveal.sizeDelta.x), "[보기] 버튼이 라벨과 겹친다");
            NoPersistentCalls(row);
            var hint = card.Find(AccessTokenRow.HintName) as RectTransform;
            Must(hint != null && hint.GetSiblingIndex() == row.GetSiblingIndex() + 1, "안내 줄이 접속 토큰 행 바로 아래가 아님");
            var hintTmp = hint.GetComponent<TMP_Text>();
            Must(hintTmp != null && !hintTmp.raycastTarget, "안내 줄이 클릭을 받는다");
            Must(Mathf.Approximately(hintTmp.fontSize, UiTheme.FontSmall), "안내 줄 글자 크기가 FontSmall이 아님");
            Must(card.Find("ServerApply") != null && card.Find("ServerApply").GetSiblingIndex() > hint.GetSiblingIndex(), "서버 설정 적용 버튼이 접속 토큰 아래에 있지 않다");
            TokensOnly(row);
            TokensOnly(hint);

            // ② 기타 탭 — 2026-10-07 설정 탭 재정리(SettingsLayoutBaker)가 RestoreLastStateCard·DailyGreetingCard를 StartupCard로 합쳐 이 검사는 더 이상 맞지 않는다.
            // 기타 탭 배치는 SettingsLayoutBaker와 기동 자가 점검이 지키므로 여기서는 ①·③만 본다(2026-10-08).

            // ③ 새 대화 확인 카드
            var popup = dimmers.Find(NewConversationPrompt.PopupName) as RectTransform;
            Must(popup != null, "Dimmers/" + NewConversationPrompt.PopupName + " 없음");
            Must(!popup.gameObject.activeSelf, "새 대화 확인 카드는 기본 꺼짐");
            Must(popup.GetComponent<Image>() != null && popup.GetComponent<Image>().raycastTarget, "딤이 클릭을 막지 않는다(뒤 바탕화면 조작이 새어 나간다)");
            var alert = popup.Find("Alert") as RectTransform;
            Must(alert != null && alert.sizeDelta == AlertSize, "카드 크기");
            Must(popup.sizeDelta.x >= AlertSize.x && popup.sizeDelta.y >= AlertSize.y, "딤 상자가 카드보다 작다");
            Must(TextOf(alert.Find("Head/Text (TMP)")) == NewConversationRequest.ConfirmTitle, "카드 머리 문구");
            Must(TextOf(alert.Find("Main/Text (TMP)")) == NewConversationRequest.ConfirmBody, "카드 본문 문구");
            Must(Mathf.Approximately(((RectTransform)alert.Find("Main")).sizeDelta.y, MainHeight), "본문 높이");
            var okBtn = popup.Find(NewConversationPrompt.OkPath);
            var cancelBtn = popup.Find(NewConversationPrompt.CancelPath);
            Must(okBtn != null && okBtn.gameObject.activeSelf && okBtn.GetComponent<Button>() != null, "확인 버튼");
            Must(cancelBtn != null && cancelBtn.gameObject.activeSelf && cancelBtn.GetComponent<Button>() != null, "취소 버튼");
            Must(TextOf(okBtn.GetComponentInChildren<TMP_Text>(true).transform) == NewConversationRequest.ConfirmOk, "확인 버튼 라벨");
            Must(TextOf(cancelBtn.GetComponentInChildren<TMP_Text>(true).transform) == NewConversationRequest.ConfirmCancel, "취소 버튼 라벨");
            Must(ButtonInset * 2f + ButtonWidth * 2f + 16f <= AlertSize.x, "버튼 둘이 카드 폭에 들어가지 않는다");
            Must(alert.Find("DialogClose")?.GetComponent<Button>() != null, "카드 ✕(DialogClose) 없음");
            NoPersistentCalls(popup);
            TokensOnly(popup);

            // 옛 ② 검사 — 보관용, 호출하지 않는다(위 ② 주석). 재정리 전 구조(RestoreLastStateCard 바로 아래 DailyGreetingCard, toggles[16]·[17])를 전제한다.
#pragma warning disable CS8321   // 보관용 지역 함수 — 일부러 호출하지 않는다
            void CheckGreetingCard(Transform etcContent, ToggleManager toggleManager)
            {
                var src = etcContent.Find(RestoreCardName);
                var gcard = etcContent.Find(GreetingCardName);
                Must(src != null && gcard != null, "하루 첫 인사 카드 또는 원본 카드 없음");
                Must(gcard.GetSiblingIndex() == src.GetSiblingIndex() + 1, "하루 첫 인사 카드가 '마이크·리얼톡 복원' 바로 아래가 아님");
                Must(TextOf(gcard.Find("CardHeader")) == GreetingHeader, "하루 첫 인사 카드 머리 문구");
                var grow = gcard.Find(GreetingToggleName);
                Must(grow != null && TextOf(grow.Find("Text (TMP)")) == GreetingRowLabel, "하루 첫 인사 행 라벨");
                var gtoggle = grow.GetComponent<Toggle>();
                Must(gtoggle != null && gtoggle.isOn, "하루 첫 인사는 기본 켬");
                var list = new SerializedObject(toggleManager).FindProperty("toggles");
                Must(list.arraySize >= GreetingToggleIndex + 1, $"toggles 길이 {list.arraySize}");
                Must(list.GetArrayElementAtIndex(GreetingToggleIndex).objectReferenceValue == gtoggle, $"toggles[{GreetingToggleIndex}]이 하루 첫 인사 토글이 아님");
                var restoreToggle = list.GetArrayElementAtIndex(RestoreToggleIndex).objectReferenceValue as Toggle;
                Must(restoreToggle != null && restoreToggle.transform.parent == src, $"toggles[{RestoreToggleIndex}](마이크·리얼톡 복원)이 사라졌다");
                var tv = grow.GetComponent<ToggleSwitchVisual>();
                Must(tv != null, "하루 첫 인사 행에 ToggleSwitchVisual 없음");
                var tso = new SerializedObject(tv);
                foreach (var f in new[] { "_toggle", "_track", "_knob" })
                {
                    var obj = tso.FindProperty(f)?.objectReferenceValue as Component;
                    Must(obj != null && obj.transform.IsChildOf(grow), "ToggleSwitchVisual." + f + " 참조가 복제 행 밖을 가리킴");
                }
                NoPersistentCalls(gcard);
                TokensOnly(gcard);
            }
#pragma warning restore CS8321
        }

        // ── 유틸 ──────────────────────────────────────────────────────────────────

        /// <summary>t의 TMP 문구(없으면 null).</summary>
        static string TextOf(Transform t)
        {
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            return tmp != null ? tmp.text : null;
        }

        /// <summary>비활성 자식까지 이름으로 찾는다(첫 번째).</summary>
        static Transform FindByName(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        /// <summary>서브트리 Button·Toggle·입력칸의 영속 호출 제거 — 배선은 런타임 전용(복제 원본의 호출이 딸려 오면 엉뚱한 동작을 한다).</summary>
        static void ClearPersistentCalls(Transform root)
        {
            void Clear(Component c, string field)
            {
                var so = new SerializedObject(c);
                var calls = so.FindProperty(field + ".m_PersistentCalls.m_Calls");
                if (calls != null && calls.arraySize > 0) { calls.arraySize = 0; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
            foreach (var b in root.GetComponentsInChildren<Button>(true)) Clear(b, "m_OnClick");
            foreach (var tg in root.GetComponentsInChildren<Toggle>(true)) Clear(tg, "onValueChanged");
            foreach (var f in root.GetComponentsInChildren<TMP_InputField>(true))
                foreach (var ev in new[] { "m_OnEndEdit", "m_OnValueChanged", "m_OnSubmit", "m_OnSelect", "m_OnDeselect" })
                    Clear(f, ev);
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
            if (c == null) return;
            EditorUtility.SetDirty(c);
            if (PrefabUtility.IsPartOfPrefabInstance(c))
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }
    }
}

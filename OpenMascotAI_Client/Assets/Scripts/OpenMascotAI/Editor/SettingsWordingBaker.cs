// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
//    새로 만들며 합친 행이 사라진다. 꼭 돌렸다면 SettingsLayoutBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것). 보관용.
// Editor/SettingsWordingBaker.cs
// MainScene 설정창 표기 통일 증분 베이커(C16) — ① 기타 탭 "실시간 대화 설정" → "리얼톡 설정"과 리얼톡 카드 인접 배치(윈도우 시작 카드를 리얼톡 묶음 뒤로),
// ② 캐릭터 탭 토글 "감정 말풍선" → "감정 카드", ③ 잠금 화면 결과 줄 원문 "암호 결과" → "비밀번호 확인 결과", ④ 슬라이더 행 값 라벨 폭 확대
// (영어 "60 min"·"60.0s"까지 한 줄 — 넓힌 만큼 슬라이더 오른쪽 끝을 당긴다), ⑤ 잠금 탭 '부팅 잠금 설정/해제' 버튼 → 지금 상태가 보이는
// 스위치 행(자비스 탭 토글 템플릿 복제, 배선은 런타임 UiRuntimeBootstrap.WireLockTab). 이 요소들 말고는 건드리지 않는다.
// 메뉴 Tools/OpenMascotAI/Bake Settings Wording 또는 -executeMethod OpenMascotAI.EditorTools.SettingsWordingBaker.Bake(저장)·Verify(저장 없이 검사).
// 멱등. 씬만 저장한다(동적 폰트 아틀라스 — git 제외 사용자 파일 — 를 일부러 저장하지 않으려고 AssetDatabase.SaveAssets는 부르지 않는다).
// EN: Incremental scene baker for C16 wording/layout: RealTalk naming and card adjacency on the Etc tab, "emotion card" toggle label,
//     "password" wording on the lock screen, wider slider value labels (fits "60 min"/"60.0s"), and the boot-lock switch row.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.GUI;
using OpenMascotAI.GUI.Widgets;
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
    /// <summary>설정창 표기 통일(C16) 베이크(증분·멱등) + 저장 없는 검증.</summary>
    public static class SettingsWordingBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string PanelPath = "GUI/TotalCanvas/SettingPanel";
        const string EtcContent = "ContentArea/Etc/Viewport/Content";

        /// <summary>리얼톡 카드 머리 — 트레이·자비스 확인과 같은 이름(구 "실시간 대화 설정").</summary>
        public const string RealTalkHeader = "리얼톡 설정";
        const string OldRealTalkHeader = "실시간 대화 설정";

        /// <summary>
        /// 기타 탭에서 베이커가 만든 카드(씬에 덧붙인 오브젝트)의 순서 — 리얼톡 묶음(발화 적극성·리얼톡 검색)이 위 카드들(리얼톡 설정·화면 캡처 설정)
        /// 바로 뒤에 붙고, 이어서 먼저 말 걸기·알림·단축키(방해 금지·알림 필터·단축키 — K9 QuietHotkeyUiBaker), 그다음 시작 관련(윈도우 시작·마이크·
        /// 리얼톡 복원·하루 첫 인사 — K8 ServerFeatureUiBaker), 그다음 화면 표시(언어, 창 배율 — K10 WindowScaleRowBaker). 앞의 프리팹 카드 넷(알림·감정 인식·
        /// 리얼톡 설정·화면 캡처)은 프리팹 순서 그대로다(인스턴스에서 바꿀 수 없다).
        /// </summary>
        public static readonly string[] EtcAddedOrder =
        {
            "SpeakLevelCard", "RealTalkLookupCard",
            OpenMascotAI.GUI.SettingsUi.QuietCardsBinder.DndCardName, OpenMascotAI.GUI.SettingsUi.QuietCardsBinder.FilterCardName,
            OpenMascotAI.GUI.SettingsUi.HotkeyRowsController.CardName,
            "StartupCard", "RestoreLastStateCard", ServerFeatureUiBaker.GreetingCardName, "LanguageCard", WindowScaleRowBaker.CardName,
        };

        /// <summary>감정 카드 토글 라벨(설명서와 같은 이름, 구 "감정 말풍선").</summary>
        public const string EmotionCardLabel = "감정 카드";
        const string OldEmotionCardLabel = "감정 말풍선";

        /// <summary>잠금 화면 결과 줄의 원문(런타임이 덮어쓰지만 '암호'라는 말을 남기지 않는다).</summary>
        public const string LockResultText = "비밀번호 확인 결과";

        /// <summary>폭을 맞출 값 라벨 — TextManager.Texts 인덱스(스트레치 슬라이더 행: 프레임 제한·사이즈·폰트 크기·대기 모션 셋·전송 간격).</summary>
        static readonly UISettingEnums.TextsEnum[] ValueLabels =
        {
            UISettingEnums.TextsEnum.FrameLimitSidebarText,
            UISettingEnums.TextsEnum.L2dSizeText,
            UISettingEnums.TextsEnum.FontSizeText,
            UISettingEnums.TextsEnum.IdleMotionRandomMax,
            UISettingEnums.TextsEnum.IdleMotionRandomMin,
            UISettingEnums.TextsEnum.IdleMotionFixed,
            UISettingEnums.TextsEnum.MinSendIntervalText,
        };

        /// <summary>
        /// 값 라벨이 담아야 하는 가장 긴 문구들 — 영어 기준(K6 이월: 영어 "60 min"이 42.8px 칸을 넘어 슬라이더 쪽으로 넘쳤다),
        /// 기타 탭 전송 간격 "60.0s"(한국어에서도 "10.0"과 "s"가 두 줄로 갈렸다), 그 밖의 행 값(300fps·100%)까지.
        /// </summary>
        public static readonly string[] ValueSamples = { "60 min", "60분", "60.0s", "300", "100%" };
        /// <summary>실측 폭에 더하는 여유(px) — TMP 실측 오차·글리프 여백.</summary>
        const float ValueSlack = 4f;

        /// <summary>잠금 탭 부팅 잠금 스위치 행 이름 — 런타임 배선(UiRuntimeBootstrap.WireLockTab)과의 계약.</summary>
        public const string BootLockSwitchName = "BootingLockSwitch";
        /// <summary>부팅 잠금 스위치 라벨(설명서의 '부팅 시 잠금').</summary>
        public const string BootLockLabel = "부팅 시 잠금";
        const string LockCardPath = "ContentArea/Lock/Viewport/Content/Card";
        const string ToggleTemplatePath = "ContentArea/Jarvis/Viewport/Content/Card/ToggleTemplate";

        /// <summary>표기·배치를 굽고 SelfCheck 뒤 씬을 저장한다.</summary>
        [MenuItem("Tools/OpenMascotAI/Bake Settings Wording")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var panel = FindInScene(scene, PanelPath) ?? throw new Exception(PanelPath + " 없음");

            BakeRealTalkNaming(panel);
            BakeEtcOrder(panel);
            BakeEmotionCardLabel(panel);
            BakeLockResultText(scene);
            float width = BakeValueLabels();
            BakeBootLockSwitch(panel);

            SelfCheck(scene, panel);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            Debug.Log($"[SettingsWordingBaker] OK — 값 라벨 폭 {width:F1}px, 기타 탭 순서\n" + DumpEtcOrder(panel));
        }

        /// <summary>검증만(씬 저장 없음).</summary>
        [MenuItem("Tools/OpenMascotAI/Verify Settings Wording")]
        public static void Verify()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var panel = FindInScene(scene, PanelPath) ?? throw new Exception(PanelPath + " 없음");
            SelfCheck(scene, panel);
            Debug.Log("[SettingsWordingBaker] VERIFY OK — 기타 탭 순서\n" + DumpEtcOrder(panel));
        }

        // ── ① 리얼톡 ─────────────────────────────────────────────────────────────

        /// <summary>기타 탭의 "실시간 대화 설정" 머리(보이는 카드 머리 + 꺼져 있는 옛 제목 줄)를 "리얼톡 설정"으로.</summary>
        static void BakeRealTalkNaming(Transform panel)
        {
            var content = panel.Find(EtcContent) ?? throw new Exception(EtcContent + " 없음");
            int changed = 0;
            foreach (var t in content.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.text != OldRealTalkHeader) continue;
                t.text = RealTalkHeader;
                MarkChanged(t);
                changed++;
            }
            if (changed == 0 && RealTalkCard(content) == null)
                throw new Exception("기타 탭에서 '" + OldRealTalkHeader + "'/'" + RealTalkHeader + "' 카드를 못 찾음");
        }

        /// <summary>머리가 "리얼톡 설정"인 기타 탭 카드(없으면 null).</summary>
        static Transform RealTalkCard(Transform content)
        {
            foreach (Transform card in content)
                if (TextOf(card.Find("CardHeader")) == RealTalkHeader) return card;
            return null;
        }

        /// <summary>
        /// 리얼톡 카드 인접 배치 — 베이커가 덧붙인 카드들을 EtcAddedOrder 순서로 콘텐츠 끝에 다시 쌓는다(세로 레이아웃이라 형제 순서 = 화면 순서).
        /// 전에는 '윈도우 시작'이 리얼톡 설정·화면 캡처와 발화 적극성·리얼톡 검색 사이에 끼어 있었다.
        /// </summary>
        static void BakeEtcOrder(Transform panel)
        {
            var content = panel.Find(EtcContent) ?? throw new Exception(EtcContent + " 없음");
            foreach (var name in EtcAddedOrder)
            {
                var card = content.Find(name) ?? throw new Exception("기타 탭에 " + name + " 없음");
                card.SetAsLastSibling();
            }
            MarkChanged(content);
        }

        // ── ② 감정 카드 ───────────────────────────────────────────────────────────

        /// <summary>캐릭터 탭 IsThinkBalloon 토글 라벨을 "감정 카드"로(설명서·화면 구성 설명과 같은 이름).</summary>
        static void BakeEmotionCardLabel(Transform panel)
        {
            var label = ThinkBalloonLabel(panel) ?? throw new Exception("IsThinkBalloon 라벨 없음");
            if (label.text == EmotionCardLabel) return;
            if (label.text != OldEmotionCardLabel) throw new Exception("IsThinkBalloon 라벨이 예상과 다름: " + label.text);
            label.text = EmotionCardLabel;
            MarkChanged(label);
        }

        /// <summary>ToggleManager.toggles[IsThinkBalloon] 행의 라벨 TMP.</summary>
        static TMP_Text ThinkBalloonLabel(Transform panel)
        {
            var tm = Object.FindFirstObjectByType<ToggleManager>(FindObjectsInactive.Include);
            int i = (int)UISettingEnums.TogglesEnum.IsThinkBalloon;
            var toggle = tm != null && tm.Toggles.Count > i ? tm.Toggles[i] : null;
            return toggle != null ? toggle.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>() : null;
        }

        // ── ③ 잠금 화면 결과 줄 ───────────────────────────────────────────────────

        /// <summary>잠금 화면 결과 줄(런타임 오류 문구 자리)의 원문 "암호 결과" → "비밀번호 확인 결과".</summary>
        static void BakeLockResultText(Scene scene)
        {
            var t = LockResultLabel(scene) ?? throw new Exception("LockPanel 결과 줄 TMP 없음");
            if (t.text == LockResultText) return;
            t.text = LockResultText;
            MarkChanged(t);
        }

        /// <summary>GUI/TotalCanvas/LockPanel/LockCard/Lock/Bottom/Text (TMP).</summary>
        static TMP_Text LockResultLabel(Scene scene)
            => FindInScene(scene, "GUI/TotalCanvas/LockPanel/LockCard/Lock/Bottom/Text (TMP)")?.GetComponent<TMP_Text>();

        // ── ④ 값 라벨 폭 ─────────────────────────────────────────────────────────

        /// <summary>
        /// 슬라이더 행 값 라벨 폭을 가장 긴 문구(영어 기준)가 한 줄로 들어가게 넓히고, 넓힌 만큼 같은 행 슬라이더의 오른쪽 끝을 당겨 원래 간격을 지킨다.
        /// 폭은 각 라벨의 폰트·크기로 ValueSamples를 재서 가장 긴 것 + 여유 — 모든 행이 같은 폭(값 열이 행마다 들쭉날쭉하지 않게). 줄바꿈은 끈다.
        /// </summary>
        static float BakeValueLabels()
        {
            var labels = ValueLabelTexts();
            float width = 0f;
            foreach (var l in labels)
                foreach (var sample in ValueSamples)
                    width = Mathf.Max(width, l.GetPreferredValues(sample, 10000f, 0f).x);
            width = Mathf.Ceil(width + ValueSlack);

            foreach (var label in labels)
            {
                var rt = label.rectTransform;
                var slider = RowSlider(rt) ?? throw new Exception(label.name + " 행에 슬라이더가 없다");
                float labelRightInset = -rt.anchoredPosition.x;
                float gap = -slider.offsetMax.x - (labelRightInset + rt.sizeDelta.x);
                rt.sizeDelta = new Vector2(width, rt.sizeDelta.y);
                slider.offsetMax = new Vector2(-(labelRightInset + width + gap), slider.offsetMax.y);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Overflow;
                MarkChanged(rt);
                MarkChanged(slider);
                MarkChanged(label);
            }
            return width;
        }

        /// <summary>TextManager.Texts에서 값 라벨 TMP들. 결손이면 예외.</summary>
        static List<TMP_Text> ValueLabelTexts()
        {
            var tm = Object.FindFirstObjectByType<TextManager>(FindObjectsInactive.Include) ?? throw new Exception("TextManager 없음");
            var list = new List<TMP_Text>();
            foreach (var e in ValueLabels)
            {
                int i = (int)e;
                var t = tm.Texts.Count > i ? tm.Texts[i] : null;
                if (t == null) throw new Exception("TextManager.Texts[" + i + "](" + e + ") 없음");
                var rt = t.rectTransform;
                if (!Mathf.Approximately(rt.anchorMin.x, 1f) || !Mathf.Approximately(rt.anchorMax.x, 1f))
                    throw new Exception(e + " 값 라벨이 오른쪽 앵커가 아니다 — 폭 계산 전제가 깨졌다");
                list.Add(t);
            }
            return list;
        }

        /// <summary>값 라벨과 같은 행의 가로 스트레치 슬라이더(RectTransform). 없으면 null.</summary>
        static RectTransform RowSlider(RectTransform label)
        {
            var row = label.parent;
            foreach (Transform c in row)
            {
                if (c.GetComponent<Scrollbar>() == null) continue;
                var srt = (RectTransform)c;
                if (Mathf.Approximately(srt.anchorMin.x, 0f) && Mathf.Approximately(srt.anchorMax.x, 1f)) return srt;
            }
            return null;
        }

        // ── ⑤ 부팅 잠금 스위치 ───────────────────────────────────────────────────

        /// <summary>
        /// 잠금 카드의 '부팅 잠금 설정/해제' 버튼 행을 스위치 행으로 — 자비스 탭 토글 템플릿(라벨 + 스위치, 스킨 외관)을 씬 인스턴스째 복제해
        /// 옛 행 자리에 두고 옛 행은 지운다(프리팹 소유라 못 지우면 끈다). 라벨이 동작("부팅 잠금 해제")이라 지금 켜져 있는지 알 수 없었다.
        /// 영속 이벤트는 비운다 — 값 주입·저장은 런타임(LockController.SetBootLock).
        /// </summary>
        static void BakeBootLockSwitch(Transform panel)
        {
            var card = panel.Find(LockCardPath) ?? throw new Exception(LockCardPath + " 없음");
            var row = card.Find(BootLockSwitchName);
            var oldRow = card.Find("BootingLockRow");
            if (row == null)
            {
                var template = panel.Find(ToggleTemplatePath) ?? throw new Exception(ToggleTemplatePath + " 없음(복제 원본)");
                var go = Object.Instantiate(template.gameObject, card);
                go.name = BootLockSwitchName;
                if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
                    PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                row = go.transform;
            }
            row.gameObject.SetActive(true);
            var lockOn = card.Find("LockOnRow");
            if (oldRow != null) row.SetSiblingIndex(oldRow.GetSiblingIndex());
            else if (lockOn != null) row.SetSiblingIndex(lockOn.GetSiblingIndex() + 1);

            var label = row.Find("Label")?.GetComponent<TMP_Text>() ?? throw new Exception(BootLockSwitchName + "/Label 없음");
            label.text = BootLockLabel;
            MarkChanged(label);
            var toggle = row.GetComponent<Toggle>() ?? throw new Exception(BootLockSwitchName + "에 Toggle 없음");
            toggle.isOn = false;   // 값은 런타임이 설정 파일에서 넣는다
            foreach (var t in row.GetComponentsInChildren<Toggle>(true))
            {
                var so = new SerializedObject(t);
                var calls = so.FindProperty("onValueChanged.m_PersistentCalls.m_Calls");
                if (calls != null && calls.arraySize > 0) { calls.arraySize = 0; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
            MarkChanged(toggle);

            if (oldRow != null)
            {
                if (PrefabUtility.IsPartOfPrefabInstance(oldRow.gameObject)) { oldRow.gameObject.SetActive(false); MarkChanged(oldRow.gameObject); }
                else Object.DestroyImmediate(oldRow.gameObject);
            }
        }

        // ── 검증 ──────────────────────────────────────────────────────────────────

        /// <summary>표기·순서·값 라벨 폭·부팅 잠금 스위치 검사. 어긋나면 예외.</summary>
        static void SelfCheck(Scene scene, Transform panel)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }

            var content = panel.Find(EtcContent);
            Must(content != null, EtcContent + " 없음");
            Must(RealTalkCard(content) != null, "기타 탭에 '" + RealTalkHeader + "' 카드가 없다");
            foreach (var t in content.GetComponentsInChildren<TMP_Text>(true))
                Must(t.text != OldRealTalkHeader, "'" + OldRealTalkHeader + "' 표기가 남아 있다: " + t.name);
            // 화면에 보이는 카드 순서(활성 형제 순) — 리얼톡 묶음이 이어지고, 그 사이에 윈도우 시작이 끼지 않는다.
            var shown = content.Cast<Transform>().Where(c => c.gameObject.activeSelf).ToList();
            int realTalk = shown.IndexOf(RealTalkCard(content));
            int speak = shown.FindIndex(c => c.name == "SpeakLevelCard");
            int lookup = shown.FindIndex(c => c.name == "RealTalkLookupCard");
            int startup = shown.FindIndex(c => c.name == "StartupCard");
            Must(realTalk >= 0 && speak > realTalk && lookup == speak + 1, "리얼톡 카드들이 이어져 있지 않다(리얼톡 설정 → … → 발화 적극성 → 리얼톡 검색)");
            for (int i = realTalk + 1; i < speak; i++)
                Must(shown[i].name != "StartupCard", "윈도우 시작 카드가 리얼톡 카드들 사이에 있다");
            Must(startup > lookup, "윈도우 시작 카드가 리얼톡 묶음 뒤에 있지 않다");
            for (int i = 0; i < EtcAddedOrder.Length - 1; i++)
                Must(content.Find(EtcAddedOrder[i]).GetSiblingIndex() < content.Find(EtcAddedOrder[i + 1]).GetSiblingIndex(),
                    "덧붙인 카드 순서가 EtcAddedOrder와 다르다: " + EtcAddedOrder[i] + " / " + EtcAddedOrder[i + 1]);

            var emotion = ThinkBalloonLabel(panel);
            Must(emotion != null && emotion.text == EmotionCardLabel, "감정 카드 토글 라벨이 '" + EmotionCardLabel + "'이 아니다");

            var lockResult = LockResultLabel(scene);
            Must(lockResult != null && lockResult.text == LockResultText, "잠금 화면 결과 줄 원문이 다르다");

            var labels = ValueLabelTexts();
            float width = labels[0].rectTransform.sizeDelta.x;
            foreach (var l in labels)
            {
                var rt = l.rectTransform;
                Must(Mathf.Approximately(rt.sizeDelta.x, width), l.name + " 값 라벨 폭이 다른 행과 다르다");
                Must(l.textWrappingMode == TextWrappingModes.NoWrap, l.name + " 값 라벨이 줄바꿈한다 — '10.0'과 's'가 두 줄로 갈린다");
                foreach (var sample in ValueSamples)
                    Must(l.GetPreferredValues(sample, 10000f, 0f).x <= rt.sizeDelta.x + 0.5f, $"{l.name}: '{sample}'이 값 칸({rt.sizeDelta.x:F1})을 넘는다");
                var slider = RowSlider(rt);
                Must(slider != null, l.name + " 행 슬라이더 없음");
                float gap = -slider.offsetMax.x - (-rt.anchoredPosition.x + rt.sizeDelta.x);
                Must(gap >= 8f, $"{l.name}: 슬라이더와 값 라벨 간격 {gap:F1}px — 겹치거나 붙는다");
            }

            var card = panel.Find(LockCardPath);
            Must(card != null, LockCardPath + " 없음");
            var row = card.Find(BootLockSwitchName);
            Must(row != null && row.gameObject.activeSelf, "부팅 잠금 스위치 행이 없거나 꺼져 있다");
            Must(row.GetComponent<Toggle>() != null && row.GetComponent<ToggleSwitchVisual>() != null, "부팅 잠금 행이 스위치가 아니다");
            var visual = new SerializedObject(row.GetComponent<ToggleSwitchVisual>());
            foreach (var f in new[] { "_toggle", "_track", "_knob" })
            {
                var obj = visual.FindProperty(f)?.objectReferenceValue as Component;
                Must(obj != null && obj.transform.IsChildOf(row), $"ToggleSwitchVisual.{f} 참조가 행 밖을 가리킨다 — 복제가 재매핑되지 않았다");
            }
            Must(TextOf(row.Find("Label")) == BootLockLabel, "부팅 잠금 라벨이 '" + BootLockLabel + "'이 아니다");
            foreach (var t in row.GetComponentsInChildren<Toggle>(true))
                Must(new SerializedObject(t).FindProperty("onValueChanged.m_PersistentCalls.m_Calls").arraySize == 0, "부팅 잠금 스위치에 영속 이벤트가 남아 있다");
            var oldRow = card.Find("BootingLockRow");
            Must(oldRow == null || !oldRow.gameObject.activeSelf, "옛 '부팅 잠금 설정' 버튼 행이 보인다");
            var lockOn = card.Find("LockOnRow");
            Must(lockOn != null && row.GetSiblingIndex() > lockOn.GetSiblingIndex(), "부팅 잠금 스위치가 화면 잠금 행 아래에 있지 않다");
        }

        /// <summary>기타 탭 활성 카드 순서(로그용).</summary>
        static string DumpEtcOrder(Transform panel)
        {
            var content = panel.Find(EtcContent);
            if (content == null) return "(없음)";
            return string.Join("\n", content.Cast<Transform>().Where(c => c.gameObject.activeSelf)
                .Select(c => $"  {c.GetSiblingIndex(),2} {c.name} '{TextOf(c.Find("CardHeader"))}'"));
        }

        // ── 유틸 ──────────────────────────────────────────────────────────────────

        /// <summary>t의 TMP 문구(없으면 null).</summary>
        static string TextOf(Transform t)
        {
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            return tmp != null ? tmp.text : null;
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

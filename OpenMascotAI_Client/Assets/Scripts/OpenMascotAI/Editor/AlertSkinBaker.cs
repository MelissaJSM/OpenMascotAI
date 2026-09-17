// ──────────────────────────────────────────────────────────────────────────────
// Editor/AlertSkinBaker.cs
// MainScene 확인 팝업(TotalCanvas 아래 Targets 표 8개)의 외관을 현행 다크 UI에 맞추는 에디터 베이커 —
// 디머 스트레치·제목줄 레이아웃 참여·글자색·한국어 버튼 라벨·✕ 고스트 틴트(ControlSkinBaker 위임)를 굽고 SelfCheck 뒤 씬을 저장한다.
// 실행: 메뉴 Tools/OpenMascotAI/Bake Alert Skin 또는 -batchmode -executeMethod OpenMascotAI.EditorTools.AlertSkinBaker.Bake. 멱등(이미 맞는 값은 건너뛴다).
// EN: Editor baker that normalizes the confirmation popups in MainScene (dimmer stretch, header layout,
//     text contrast, Korean button labels) and delegates the ghost close tint to ControlSkinBaker.
//     Run from the Tools menu or -executeMethod ...AlertSkinBaker.Bake; idempotent, self-checked before save.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.Layout;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 확인 팝업 9개의 외관을 현행 UI에 맞추는 베이크(멱등).
    ///
    /// UI 대개편 때 손질이 고르지 않아 팝업마다 다른 상태로 남아 있었다(2026-08-26 제보).
    /// 실측으로 확인된 어긋남 세 가지:
    ///
    ///  · **제목줄이 구석에** — 카드가 VerticalLayoutGroup을 쓰는데 Head에
    ///    `LayoutElement.ignoreLayout = true`가 걸려 레이아웃이 제목줄을 건너뛰었다.
    ///    그러면 Head는 자기 앵커 (0,0)—카드 좌하단—에 폭 0으로 붙는다. 카드 아래쪽에는
    ///    제목줄 몫 40px이 빈 칸으로 남는다. (AlartDimmerReset·AlartDimmerLock)
    ///  · **어두운 배경에 검은 글씨** — 제목과 본문이 #000000이라 사실상 보이지 않았다.
    ///    위 제목줄 문제가 그동안 눈에 안 띈 것도 글자가 안 보였기 때문이다.
    ///    (AllDeleteAlert·AlartDimmerReset·AlartDimmerLock·CharacterAlert)
    ///  · **영어 라벨** — 앱 전체가 한국어인데 버튼만 Ok/Cancel이었다.
    ///
    /// 로그창 두 개는 디머가 pivot (1,1)의 고정 상자라 카드가 창 구석에 치우쳐 떴다 —
    /// 이 둘만 디머를 부모 가득 늘린다(<see cref="Target.StretchDimmer"/>). Dimmers 아래
    /// 팝업들은 이미 중앙 450×650이라 건드리지 않는다.
    ///
    /// ✕(DialogClose)의 고스트 틴트는 ControlSkinBaker가 규칙으로 갖는다(그쪽 GhostClose) —
    /// 여기서는 NormalizeTree로 함께 적용하고 결과만 SelfCheck한다.
    ///
    /// 이미 멀쩡한 팝업(InstructionDimmer·InstructionAboutMe·LockDimmer)도 표에 넣어 둔다 —
    /// 손댈 것은 없지만 SelfCheck 대상이 되어 나중에 어긋나면 여기서 걸린다.
    /// </summary>
    public static class AlertSkinBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string CanvasPath = "GUI/TotalCanvas";

        /// <summary>베이크 대상 팝업 하나의 정의 — 경로·버튼 문구·디머 처리 방식.</summary>
        /// <param name="Path">TotalCanvas 기준 경로</param>
        /// <param name="Ok">확인 버튼 문구(null이면 그런 버튼이 없다)</param>
        /// <param name="Cancel">취소 버튼 문구</param>
        /// <param name="StretchDimmer">디머를 부모 가득 늘릴지 — 창 안에 사는 팝업만 해당</param>
        readonly struct Target
        {
            /// <summary>TotalCanvas 기준 경로 / 확인 버튼 문구(null = 없음) / 취소 버튼 문구.</summary>
            public readonly string Path, Ok, Cancel;
            /// <summary>디머를 부모 가득 늘릴지(창 안에 사는 팝업만 true).</summary>
            public readonly bool StretchDimmer;
            /// <summary>필드를 그대로 채우는 생성자.</summary>
            public Target(string path, string ok, string cancel, bool stretchDimmer)
            { Path = path; Ok = ok; Cancel = cancel; StretchDimmer = stretchDimmer; }
        }

        /// <summary>문구는 동작을 명시한다 — 되돌릴 수 없는 것이 섞여 있어 "확인"보다 안전하다.</summary>
        static readonly Target[] Targets =
        {
            // 로그창 안에 사는 팝업 — 디머가 창을 덮어야 카드가 창 정중앙에 온다.
            new Target("LogPanel/AllDeleteAlert",        "삭제",   "취소", true),

            // 전체 화면 Dimmers 아래 — 배치는 이미 맞다.
            new Target("Dimmers/AlartDimmerReset",       "초기화", "취소", false),
            new Target("Dimmers/AlartDimmerLock",        "잠금",   "취소", false),
            new Target("Dimmers/LockPasswordChange",     "변경",   "취소", false),
            new Target("Dimmers/CharacterAlert",         "확인",   "취소", false),
            new Target("Dimmers/InstructionDimmer",      null,     null,   false),
            new Target("Dimmers/InstructionAboutMe",     null,     null,   false),
            new Target("Dimmers/LockDimmer",             null,     null,   false),
        };

        /// <summary>
        /// 진입점. MainScene을 열어 Targets 표의 팝업마다 디머·제목줄·글자색·라벨·스킨을 맞추고, SelfCheck가 통과해야 씬을 저장한다.
        /// 어느 한 검사라도 실패하면 예외로 중단하며 저장하지 않는다(부분 적용 방지). 메인스레드(에디터) 전용.
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Alert Skin")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var canvas = FindInScene(scene, CanvasPath) ?? throw new Exception(CanvasPath + " 없음");

            foreach (var t in Targets)
            {
                var alert = canvas.Find(t.Path) ?? throw new Exception(t.Path + " 없음");
                if (t.StretchDimmer) StretchDimmer((RectTransform)alert);
                JoinHeadToLayout(alert);
                LightenChrome(alert);
                LocalizeLabels(alert, t);
                // ✕·버튼 틴트는 스킨 베이커가 소유한다. 여기서 함께 불러 두 베이커의
                // 실행 순서에 결과가 의존하지 않게 한다(둘 다 멱등).
                ControlSkinBaker.NormalizeTree(alert);
            }

            SelfCheck(canvas);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log($"[AlertSkinBaker] OK — 팝업 {Targets.Length}개");
        }

        /// <summary>디머를 부모 가득 채운다. 카드는 중앙 앵커라 자동으로 정중앙에 놓인다.</summary>
        static void StretchDimmer(RectTransform dimmer)
        {
            dimmer.anchorMin = Vector2.zero;
            dimmer.anchorMax = Vector2.one;
            dimmer.pivot = new Vector2(0.5f, 0.5f);
            dimmer.offsetMin = Vector2.zero;
            dimmer.offsetMax = Vector2.zero;
            MarkChanged(dimmer);
        }

        /// <summary>
        /// 제목줄을 카드의 세로 레이아웃에 참여시킨다(VLG를 쓰는 카드만).
        /// 참여시키면 Head(40) → Main(110) → Bottom(50) = 200 = 카드 높이로 정확히 쌓이고,
        /// childControlWidth·childForceExpandWidth가 폭을 카드에 맞춰 준다.
        /// 그림자·✕는 겹쳐 그려야 하므로 계속 레이아웃에서 뺀다.
        /// </summary>
        static void JoinHeadToLayout(Transform alert)
        {
            var card = alert.Find("Alert");
            if (card == null || card.GetComponent<VerticalLayoutGroup>() == null) return;
            var le = card.Find("Head")?.GetComponent<LayoutElement>();
            if (le == null || !le.ignoreLayout) return;
            le.ignoreLayout = false;
            MarkChanged(le);
        }

        /// <summary>제목·본문의 검은 글씨를 다크 배경용 전경색으로 올린다.</summary>
        static void LightenChrome(Transform alert)
        {
            foreach (var path in new[] { "Alert/Head/Text (TMP)", "Alert/Main/Text (TMP)" })
            {
                var tmp = alert.Find(path)?.GetComponent<TMP_Text>();
                if (tmp == null) continue;                       // 팝업마다 본문 구조가 다르다
                if (tmp.color == UiTheme.TextPrimary) continue;  // 이미 맞다(멱등)
                tmp.color = UiTheme.TextPrimary;
                MarkChanged(tmp);
            }
        }

        /// <summary>버튼 라벨의 영어 잔재를 한국어로. 표에 문구가 없는 팝업은 건드리지 않는다.</summary>
        static void LocalizeLabels(Transform alert, Target t)
        {
            var map = new Dictionary<string, string>();
            if (t.Ok != null) map["Ok"] = t.Ok;
            if (t.Cancel != null) map["Cancel"] = t.Cancel;
            if (map.Count == 0) return;

            foreach (var tmp in alert.GetComponentsInChildren<TMP_Text>(true))
            {
                if (!map.TryGetValue(tmp.text.Trim(), out var korean)) continue;
                tmp.text = korean;
                MarkChanged(tmp);
            }
        }

        // ── 검증 ────────────────────────────────────────────────────────────────
        /// <summary>
        /// 베이크 결과를 씬 상태에서 되읽어 검증한다 — 디머 범위·카드 중앙 앵커·글자 휘도·✕ 고스트·
        /// 세로 레이아웃 높이 합·영어 라벨 잔존. 손대지 않은 팝업(표의 null 항목)도 같은 기준으로 본다.
        /// 실패 시 예외(호출부가 저장을 건너뛴다).
        /// </summary>
        static void SelfCheck(Transform canvas)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }

            foreach (var t in Targets)
            {
                var name = t.Path;
                var alert = canvas.Find(t.Path);
                Must(alert != null, name + " 없음");
                var rt = (RectTransform)alert;

                if (t.StretchDimmer)
                    Must(rt.anchorMin == Vector2.zero && rt.anchorMax == Vector2.one
                         && rt.offsetMin == Vector2.zero && rt.offsetMax == Vector2.zero,
                        $"{name} 디머가 부모를 덮지 않는다 — 카드가 한쪽으로 치우쳐 뜬다");

                var card = alert.Find("Alert") as RectTransform;
                Must(card != null, name + "/Alert 없음");
                Must(card.anchorMin == card.anchorMax
                     && Mathf.Approximately(card.anchorMin.x, 0.5f) && Mathf.Approximately(card.anchorMin.y, 0.5f),
                    $"{name}/Alert가 중앙 앵커가 아님");
                Must(card.anchoredPosition == Vector2.zero, $"{name}/Alert가 중앙에서 밀려 있다 ({card.anchoredPosition})");

                foreach (var path in new[] { "Alert/Head/Text (TMP)", "Alert/Main/Text (TMP)" })
                {
                    var tmp = alert.Find(path)?.GetComponent<TMP_Text>();
                    if (tmp == null) continue;
                    Must(Luminance(tmp.color) >= 0.5f,
                        $"{name}/{path} 가 다크 배경 위에서 너무 어둡다 (휘도 {Luminance(tmp.color):F2})");
                }

                var close = alert.Find("Alert/DialogClose")?.GetComponent<Button>();
                if (close != null)
                    Must(close.colors.normalColor.a < 0.01f,
                        $"{name} ✕가 고스트가 아님 (normal 알파 {close.colors.normalColor.a:F2}) — " +
                        "ControlSkinBaker.GhostClose 규칙이 적용됐는지 확인하라");

                // 세로 레이아웃을 쓰는 카드는 제목줄이 거기에 참여해야 한다 — 빠지면 폭 0으로
                // 구석에 붙고 카드 아래에 그만큼 빈 칸이 남는다.
                if (card.GetComponent<VerticalLayoutGroup>() != null)
                {
                    var headLe = card.Find("Head")?.GetComponent<LayoutElement>();
                    Must(headLe == null || !headLe.ignoreLayout,
                        $"{name}/Alert/Head 가 레이아웃에서 빠져 있다 — 제목이 구석에 0px 폭으로 붙는다");

                    float stacked = 0f;
                    foreach (RectTransform child in card)
                    {
                        var le = child.GetComponent<LayoutElement>();
                        if (le != null && le.ignoreLayout) continue;   // 그림자·✕는 겹쳐 그린다
                        stacked += child.sizeDelta.y;
                    }
                    Must(Mathf.Approximately(stacked, card.rect.height),
                        $"{name}/Alert 자식 높이 합 {stacked}가 카드 높이 {card.rect.height}와 다르다 — 빈 칸이나 넘침이 생긴다");
                }

                foreach (var tmp in alert.GetComponentsInChildren<TMP_Text>(true))
                {
                    var text = tmp.text.Trim();
                    Must(text != "Ok" && text != "Cancel", $"{name}에 영어 라벨 '{text}'가 남아 있다");
                }
            }
        }

        /// <summary>sRGB 상대 휘도(Rec.709 가중치). 0.5 이상이면 다크 배경 위에서 읽히는 글자로 본다.</summary>
        static float Luminance(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        // ── 유틸 ────────────────────────────────────────────────────────────────
        /// <summary>"루트이름/자식/경로" 형식의 경로로 씬 루트부터 Transform을 찾는다. 없으면 null(비활성 포함).</summary>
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

        /// <summary>프리팹 인스턴스 안의 변경은 Record를 불러야 씬에 오버라이드로 기록된다.</summary>
        static void MarkChanged(Component c)
        {
            EditorUtility.SetDirty(c);
            if (PrefabUtility.IsPartOfPrefabInstance(c))
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }
    }
}

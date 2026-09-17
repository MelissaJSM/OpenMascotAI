// ──────────────────────────────────────────────────────────────────────────────
// Editor/SettingRowLayoutBaker.cs
// MainScene·IntroScene의 설정 행에 있는 TMP_Dropdown·Scrollbar 배치를 정규화하는 베이커
// (드롭다운 가로 스트레치, 캡션·항목 NoWrap/Ellipsis, 스크롤바 라벨 열 폭 통일).
// 메뉴 Tools/OpenMascotAI/Bake Setting Row Layout 또는 -executeMethod ...SettingRowLayoutBaker.Bake. 멱등(이미 맞으면 저장하지 않는다).
// Normalize(dd)는 다른 베이커가 새 드롭다운을 만든 직후 호출하는 공개 진입점.
// EN: Scene baker that normalizes settings rows: stretches dropdowns from the label to the row's right edge,
//     forces single-line ellipsis text, and widens scrollbar label columns. Idempotent across both scenes;
//     Normalize() is reused by other bakers right after they create a dropdown.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 설정 행(드롭다운·스크롤바)의 폭·줄바꿈 정규화 베이크(멱등).
    ///
    /// 행 템플릿(구 UserGender — 유저 프로필 서버 이관으로 삭제, 현재는 IconFade 등 동종 드롭다운 행에 남은 배치)이
    /// 드롭다운을 오른쪽 280px 고정으로 두는 바람에
    /// ① 라벨과 드롭다운 사이 약 190px이 놀고 ② 캡션이 `wrap=true / overflow=Overflow`라
    /// 긴 값(캐릭터 이름·마이크 장치명·VRM 표정 키)이 두 줄로 흘러내렸다(2026-08-19 제보).
    ///
    /// 고치는 것:
    ///  · 드롭다운을 라벨 오른쪽부터 행 끝까지 가로 스트레치 — 창 리사이즈에도 같이 늘어난다.
    ///  · 캡션·항목 텍스트를 `wrap=false / overflow=Ellipsis` — 값이 아무리 길어도 한 줄이 보장된다.
    ///
    /// 한 행에 드롭다운이 둘 이상이면 서로 자리를 나눠 쓰는 배치라 건드리지 않는다
    /// (과거 생년월일 년/월/일 행이 이런 배치였다 — 유저 프로필 서버 이관으로 현재는 없음).
    /// </summary>
    public static class SettingRowLayoutBaker
    {
        static readonly string[] ScenePaths =
        {
            "Assets/Scenes/MainScene.unity",
            "Assets/Scenes/IntroScene.unity",
        };

        /// <summary>드롭다운 오른쪽 여백(px). 행 템플릿의 기존 값과 같다.</summary>
        const float RightInset = 16f;
        /// <summary>라벨과 드롭다운 사이 간격(px).</summary>
        const float LabelGap = 8f;
        /// <summary>이 폭 이하의 드롭다운은 좁게 쓰려고 만든 것으로 보고 폭을 건드리지 않는다.</summary>
        const float NarrowWidthThreshold = 150f;
        /// <summary>스크롤바 행 라벨 열의 폭. 가장 긴 라벨 "상하 회전 (3D)"(30px 기준 210) + 여유.
        /// 이 값을 넘는 라벨이 생기면 SelfCheck 가 베이크를 세운다.</summary>
        const float ScrollbarLabelWidth = 216f;

        /// <summary>
        /// 두 씬을 차례로 열어 모든 드롭다운·스크롤바를 정규화하고 SelfCheck 뒤 바뀐 것이 있을 때만 저장한다.
        /// 씬이 없으면 건너뛰고, 결과 건수를 씬별로 로그에 남긴다.
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Setting Row Layout")]
        public static void Bake()
        {
            var report = new List<string>();

            foreach (var scenePath in ScenePaths)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
                {
                    report.Add($"{scenePath}: 씬 없음 — 건너뜀");
                    continue;
                }

                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                int widened = 0, unwrapped = 0, skipped = 0;

                foreach (var dd in Object.FindObjectsByType<TMP_Dropdown>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (NormalizeText(dd)) unwrapped++;

                    switch (TryStretch(dd))
                    {
                        case StretchResult.Applied: widened++; break;
                        case StretchResult.Skipped: skipped++; break;
                    }
                }

                int labels = 0;
                foreach (var sc in Object.FindObjectsByType<Scrollbar>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (WidenScrollbarLabel(sc)) labels++;

                SelfCheck(scenePath);

                if (widened > 0 || unwrapped > 0 || labels > 0)
                {
                    EditorSceneManager.MarkAllScenesDirty();
                    EditorSceneManager.SaveOpenScenes();
                }

                report.Add($"{scenePath}: 드롭다운 폭 {widened}건 / 줄바꿈 차단 {unwrapped}건 / 스크롤바 라벨 {labels}건 / 건너뜀 {skipped}건");
            }

            Debug.Log("[SettingRowLayoutBaker] " + string.Join("\n[SettingRowLayoutBaker] ", report));
        }

        /// <summary>베이크 후 남은 위반을 잡는다 — 저장해 버리면 실앱에서야 드러난다.</summary>
        static void SelfCheck(string scenePath)
        {
            foreach (var dd in Object.FindObjectsByType<TMP_Dropdown>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var path = Path(dd.transform);
                foreach (var t in new[] { dd.captionText, dd.itemText })
                {
                    if (t == null) continue;
                    if (t.textWrappingMode != TextWrappingModes.NoWrap || t.overflowMode != TextOverflowModes.Ellipsis)
                        throw new Exception($"SelfCheck: {scenePath} {path} 의 '{t.name}' 가 줄바꿈 허용 상태 → 긴 값이 두 줄로 흐른다");
                }

                // 폭을 건드리지 않기로 한 것(생년월일 등)은 검사 대상이 아니다.
                var rt = (RectTransform)dd.transform;
                if (TryStretch(dd) == StretchResult.Skipped) continue;
                if (!Mathf.Approximately(rt.anchorMin.x, 0f) || !Mathf.Approximately(rt.anchorMax.x, 1f))
                    throw new Exception($"SelfCheck: {scenePath} {path} 가 가로 스트레치가 아님 → 폭이 고정이라 남는 공간을 못 쓴다");
            }

            foreach (var sc in Object.FindObjectsByType<Scrollbar>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var row = sc.transform.parent as RectTransform;
                var label = row?.Find("Text (TMP)") as RectTransform;
                var tmp = label?.GetComponent<TMP_Text>();
                if (tmp == null || !Mathf.Approximately(label.anchorMin.x, label.anchorMax.x)) continue;

                // 한 줄로 그렸을 때 실제 필요한 폭이 라벨 열을 넘으면 말줄임으로 잘려 나간다.
                var need = tmp.GetPreferredValues(tmp.text, 10000f, 0f).x;
                if (need > label.sizeDelta.x + 0.5f)
                    throw new Exception($"SelfCheck: {scenePath} {Path(label)} \"{tmp.text}\" 가 라벨 열보다 넓다 " +
                                        $"(필요 {need:F0} > 열 {label.sizeDelta.x:F0}) → ScrollbarLabelWidth 를 키워라");
            }
        }

        /// <summary>로그용 계층 경로("루트/자식/…").</summary>
        static string Path(Transform t)
        {
            var s = t.name;
            for (var p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
            return s;
        }

        /// <summary>
        /// 스크롤바 행의 라벨 열을 넓힌다. 라벨이 좁아 "상하 회전 (3D)" 같은 값이 두 줄로 접히던 걸 막는다.
        /// 넓힌 만큼 스크롤바 시작점을 그대로 밀어 라벨과의 간격을 보존한다.
        /// </summary>
        public static bool WidenScrollbarLabel(Scrollbar scrollbar)
        {
            if (scrollbar == null) return false;
            var row = scrollbar.transform.parent as RectTransform;
            if (row == null) return false;

            // 행에 스크롤바가 여럿이면 자리를 나눠 쓰는 배치다. 건드리지 않는다.
            if (row.GetComponentsInChildren<Scrollbar>(true).Count(s => s.transform.parent == row) > 1) return false;

            var label = row.Find("Text (TMP)") as RectTransform;
            if (label == null) return false;
            var tmp = label.GetComponent<TMP_Text>();
            if (tmp == null) return false;

            // 폭이 부모에 끌려가는(스트레치) 라벨은 이 계산의 대상이 아니다.
            if (!Mathf.Approximately(label.anchorMin.x, label.anchorMax.x)) return false;

            bool changed = false;

            if (tmp.textWrappingMode != TextWrappingModes.NoWrap || tmp.overflowMode != TextOverflowModes.Ellipsis)
            {
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.overflowMode = TextOverflowModes.Ellipsis;
                MarkChanged(tmp);
                changed = true;
            }

            var delta = ScrollbarLabelWidth - label.sizeDelta.x;
            if (delta <= 0.5f) return changed;   // 이미 충분히 넓다(멱등)

            // 라벨은 왼쪽 모서리를 고정한 채 오른쪽으로만 자란다.
            label.sizeDelta = new Vector2(ScrollbarLabelWidth, label.sizeDelta.y);
            label.anchoredPosition = new Vector2(label.anchoredPosition.x + delta * label.pivot.x, label.anchoredPosition.y);
            MarkChanged(label);

            // 스크롤바는 넓힌 만큼만 오른쪽으로 밀어 기존 간격을 그대로 유지한다.
            var srt = (RectTransform)scrollbar.transform;
            if (Mathf.Approximately(srt.anchorMin.x, srt.anchorMax.x))
                srt.anchoredPosition = new Vector2(srt.anchoredPosition.x + delta, srt.anchoredPosition.y);
            else
                srt.offsetMin = new Vector2(srt.offsetMin.x + delta, srt.offsetMin.y);
            MarkChanged(srt);

            return true;
        }

        /// <summary>드롭다운 하나를 규칙에 맞게 정규화한다. 다른 베이커가 새 드롭다운을 만든 직후 부른다.</summary>
        public static void Normalize(TMP_Dropdown dd)
        {
            if (dd == null) return;
            NormalizeText(dd);
            TryStretch(dd);
        }

        /// <summary>TryStretch 결과 — 적용함 / 의도된 배치라 건드리지 않음 / 이미 규칙대로라 변경 없음.</summary>
        enum StretchResult { Applied, Skipped, AlreadyDone }

        /// <summary>캡션·항목 텍스트가 절대 줄바꿈하지 않고 넘치면 말줄임표로 잘리게 한다.</summary>
        static bool NormalizeText(TMP_Dropdown dd)
        {
            bool changed = false;
            foreach (var t in new[] { dd.captionText, dd.itemText })
            {
                if (t == null) continue;
                if (t.textWrappingMode == TextWrappingModes.NoWrap && t.overflowMode == TextOverflowModes.Ellipsis) continue;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.overflowMode = TextOverflowModes.Ellipsis;
                MarkChanged(t);
                changed = true;
            }
            return changed;
        }

        /// <summary>드롭다운을 라벨 오른쪽부터 행 오른쪽 끝까지 늘린다.</summary>
        static StretchResult TryStretch(TMP_Dropdown dd)
        {
            var rt = (RectTransform)dd.transform;
            var row = rt.parent as RectTransform;
            if (row == null) return StretchResult.Skipped;

            // 한 행에 드롭다운이 여럿이면 서로 자리를 나눠 쓰는 배치다(생년월일). 건드리지 않는다.
            if (row.GetComponentsInChildren<TMP_Dropdown>(true).Count(d => d.transform.parent == row) > 1)
                return StretchResult.Skipped;

            // 좁게 쓰려고 만든 드롭다운은 의도된 폭으로 본다.
            if (rt.anchorMin.x == rt.anchorMax.x && rt.sizeDelta.x <= NarrowWidthThreshold)
                return StretchResult.Skipped;

            var left = LeftInsetFor(row, rt);
            if (left < 0f) return StretchResult.Skipped;

            bool already = Mathf.Approximately(rt.anchorMin.x, 0f) && Mathf.Approximately(rt.anchorMax.x, 1f)
                        && Mathf.Approximately(rt.offsetMin.x, left) && Mathf.Approximately(rt.offsetMax.x, -RightInset);
            if (already) return StretchResult.AlreadyDone;

            // 가로만 손댄다. 세로 앵커·피벗·오프셋은 그대로 두어 행 높이 배치를 보존한다.
            rt.anchorMin = new Vector2(0f, rt.anchorMin.y);
            rt.anchorMax = new Vector2(1f, rt.anchorMax.y);
            rt.pivot = new Vector2(0.5f, rt.pivot.y);
            rt.offsetMin = new Vector2(left, rt.offsetMin.y);
            rt.offsetMax = new Vector2(-RightInset, rt.offsetMax.y);

            MarkChanged(rt);
            return StretchResult.Applied;
        }

        /// <summary>행 라벨의 오른쪽 끝 + 간격. 라벨이 없으면 기본 여백, 계산 불가면 음수.</summary>
        static float LeftInsetFor(RectTransform row, RectTransform dropdown)
        {
            RectTransform label = null;
            foreach (Transform child in row)
            {
                if (child == dropdown) continue;
                var t = child.GetComponent<TMP_Text>();
                if (t != null) { label = (RectTransform)child; break; }
            }

            if (label == null) return RightInset;

            // 라벨이 왼쪽 앵커일 때만 행 폭과 무관하게 오른쪽 끝을 계산할 수 있다.
            // (배치 모드에서는 레이아웃이 아직 안 돌아 행의 실제 폭을 신뢰할 수 없다.)
            if (!Mathf.Approximately(label.anchorMin.x, 0f) || !Mathf.Approximately(label.anchorMax.x, 0f))
                return -1f;

            var width = label.sizeDelta.x;
            var pivotToRight = width * (1f - label.pivot.x);
            return label.anchoredPosition.x + pivotToRight + LabelGap;
        }

        /// <summary>프리팹 인스턴스 안의 변경은 Record 를 불러야 씬에 오버라이드로 기록된다(베이크 함정 #2).</summary>
        static void MarkChanged(Component c)
        {
            EditorUtility.SetDirty(c);
            if (PrefabUtility.IsPartOfPrefabInstance(c))
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }
    }
}

// ──────────────────────────────────────────────────────────────────────────────
// GUI/Localize/SceneLocalizer.cs
// 씬/프리팹에 구워진 한국어를 영어 모드에서 한 번 훑어 바꾸는 스윕 — TMP_Text·UI.Text·TMP_Dropdown 옵션·영어판 스프라이트.
// 씬 단위는 IntroFlowController.Run·UiRuntimeBootstrap.Core가, 런타임 Instantiate 프리팹은 생성 직후 호출자가
// (CharacterMappingController.Motions·SaveController) Apply(GameObject)로 부른다. 한국어 모드면 no-op.
// EN: One-shot sweep that swaps baked Korean UI strings (and *_en sprites) for English via Loc.T. Called per scene
//     at startup and per prefab instance right after Instantiate; does nothing in Korean mode.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpenMascotAI.GUI.Localize
{
    /// <summary>
    /// 씬·오브젝트에 구워진 텍스트를 한 번 훑어 번역한다(스펙 2026-09-15 ui-i18n §4-5). 한국어 모드면 아무것도 하지 않는다.
    /// 텍스트·드롭다운 옵션 문자열만 바꾸고 오브젝트 이름(Find 키)·선택 인덱스·바인딩 값은 건드리지 않는다.
    /// 호출 지점: 인트로 시작(IntroFlowController.Run)·메인 씬 부트스트랩 시작(UiRuntimeBootstrap.Install) — 씬 로드 직후 1회.
    /// 런타임에 Instantiate하는 프리팹 에셋(구운 한국어 포함)은 스윕 뒤에 생기므로 생성 직후 Apply(row)를 따로 부른다.
    ///
    /// 이미지(글자가 구워진 그림)도 같은 스윕에서 바꾼다 — 영어판은 `Assets/Resources/Localization/&lt;스프라이트 이름&gt;_en.png`.
    /// 그 경로에 스프라이트가 있으면 Image.sprite를 갈아 끼우고, 없으면 원본 그대로 둔다(About 배너가 첫 사례).
    /// </summary>
    public static class SceneLocalizer
    {
        /// <summary>씬의 루트 오브젝트 전부에 Apply(GameObject). 반환: 바꾼 항목 수(한국어 모드·무효 씬이면 0).</summary>
        public static int Apply(Scene scene)
        {
            if (!Loc.IsEnglish || !scene.IsValid()) return 0;
            int n = 0;
            foreach (var root in scene.GetRootGameObjects()) n += Apply(root);
            return n;
        }

        /// <summary>root 아래(비활성 포함)의 텍스트·드롭다운 옵션·이미지를 번역한다. 입력창 본문은 사용자 값이라 제외.
        /// 반환: 바꾼 항목 수 — 호출부 로그용.</summary>
        public static int Apply(GameObject root)
        {
            if (!Loc.IsEnglish || root == null) return 0;
            int n = 0;
            // 입력창 본문(textComponent)은 사용자 값이라 번역하지 않는다 — placeholder는 별도 TMP_Text라 그대로 번역된다.
            var userTexts = new HashSet<TMP_Text>();
            foreach (var input in root.GetComponentsInChildren<TMP_InputField>(true))
                if (input.textComponent != null) userTexts.Add(input.textComponent);
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (userTexts.Contains(t)) continue;
                if (Swap(t.text, out var en)) { t.text = en; n++; }
            }
            foreach (var t in root.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                if (Swap(t.text, out var en)) { t.text = en; n++; }
            foreach (var dd in root.GetComponentsInChildren<TMP_Dropdown>(true))
            {
                bool changed = false;
                foreach (var option in dd.options)
                    if (Swap(option.text, out var en)) { option.text = en; changed = true; n++; }
                if (changed) dd.RefreshShownValue();
            }
            foreach (var img in root.GetComponentsInChildren<UnityEngine.UI.Image>(true))
            {
                var en = EnglishSprite(img.sprite);
                if (en != null) { img.sprite = en; n++; }
            }
            return n;
        }

        // 스프라이트 이름 → 영어판(없으면 null). Resources.Load는 미스도 비싸서 이름 단위로 한 번만 조회한다.
        static readonly Dictionary<string, Sprite> EnCache = new Dictionary<string, Sprite>(StringComparer.Ordinal);

        /// <summary>스프라이트의 영어판(Resources/Localization/&lt;이름&gt;_en) — 없으면 null. 이미 _en이면 조회하지 않는다.</summary>
        static Sprite EnglishSprite(Sprite ko)
        {
            if (ko == null) return null;
            var name = ko.name;
            if (string.IsNullOrEmpty(name) || name.EndsWith("_en", StringComparison.Ordinal)) return null;
            if (!EnCache.TryGetValue(name, out var en))
            {
                en = Resources.Load<Sprite>("Localization/" + name + "_en");
                EnCache[name] = en;
            }
            return en;
        }

        /// <summary>Loc.T로 번역해 원문과 달라졌을 때만 true — 표에 없는 문자열은 원문이 그대로 돌아와 false.</summary>
        static bool Swap(string ko, out string en)
        {
            en = Loc.T(ko);
            return !string.Equals(en, ko, StringComparison.Ordinal);
        }
    }
}

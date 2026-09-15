using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using OpenMascotAI.Localization;
using TMPro;
using UnityEngine;

namespace OpenMascotAI.GUI.Localize
{
    /// <summary>
    /// 진단 플래그(명령행 <c>-locdebug</c>, 스펙 2026-09-15 ui-i18n §4-8): 1초마다 활성 TMP 텍스트를 훑어
    /// ① 영어 모드에서 한글이 남은 텍스트(감싸기 누락) ② 넘침·말줄임 ③ 폰트에 없는 글리프를 경고 로그로 남긴다(같은 대상은 한 번).
    /// 플래그가 없으면 설치하지 않는다 — 평소 비용 0.
    /// </summary>
    public sealed class LocDebugProbe : MonoBehaviour
    {
        public static readonly bool Enabled = Array.IndexOf(Environment.GetCommandLineArgs(), "-locdebug") >= 0;

        static LocDebugProbe s_instance;
        static readonly Regex RichTextTag = new Regex("<[^>]+>");
        readonly HashSet<string> _reported = new HashSet<string>();
        float _next;

        public static void EnsureInstalled()
        {
            if (!Enabled || s_instance != null) return;
            var go = new GameObject("LocDebugProbe");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<LocDebugProbe>();
            Debug.Log($"[LocDebug] on — language={Loc.Language}");
        }

        void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            foreach (var t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                string text = t.text;
                if (!t.isActiveAndEnabled || string.IsNullOrEmpty(text)) continue;
                if (Loc.IsEnglish && Loc.HasHangul(text)) Report("hangul", t, text);
                if (t.isTextOverflowing || t.isTextTruncated) Report("overflow", t, text);
                // 폴백 폰트까지 찾고 동적 폰트엔 글리프 추가를 시도한다 — 2인자 오버로드는 둘 다 안 해서 거짓 누락을 낸다.
                if (t.font != null
                    && !t.font.HasCharacters(RichTextTag.Replace(text, ""), out uint[] missing, searchFallbacks: true, tryAddCharacter: true)
                    && missing != null)
                {
                    var seen = new HashSet<uint>();
                    var shown = new StringBuilder();
                    foreach (var cp in missing)
                        if (!IsInvisible(cp) && seen.Add(cp)) shown.Append(char.ConvertFromUtf32((int)cp));
                    if (shown.Length > 0) Report("glyph", t, shown.ToString());
                }
            }
        }

        /// <summary>공백·제어·서식 문자(U+200B 등)는 글리프가 없어도 보이지 않으니 누락으로 치지 않는다. 잘못된 코드포인트도 제외.</summary>
        static bool IsInvisible(uint cp)
        {
            if (cp > 0x10FFFF || (cp >= 0xD800 && cp <= 0xDFFF)) return true;
            if (cp == 0x200B || cp == 0xFEFF) return true;
            string s = char.ConvertFromUtf32((int)cp);
            if (char.IsWhiteSpace(s, 0)) return true;
            var cat = CharUnicodeInfo.GetUnicodeCategory(s, 0);
            return cat == UnicodeCategory.Format || cat == UnicodeCategory.Control;
        }

        /// <summary>같은 종류·같은 대상은 한 번만 — 키에 본문을 넣지 않아 스트리밍·갱신 텍스트가 재보고되거나 집합이 끝없이 커지지 않는다.</summary>
        void Report(string kind, Component c, string detail)
        {
            string path = PathOf(c.transform);
            if (!_reported.Add(kind + "|" + path)) return;
            string brief = detail.Length > 80 ? detail.Substring(0, 80) + "…" : detail;
            Debug.LogWarning($"[LocDebug] {kind} {path}: {brief.Replace("\n", "⏎")}");
        }

        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    }
}

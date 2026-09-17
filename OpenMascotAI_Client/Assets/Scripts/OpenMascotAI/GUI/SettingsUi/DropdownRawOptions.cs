// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/DropdownRawOptions.cs
// 표시 라벨과 저장값(원문)이 다른 TMP_Dropdown의 원문 목록 등록부. SettingsBindingInstaller.Refresh*Options가 Set으로 채우고
// DropdownTextWidget이 TryGet으로 읽어 저장/복원한다.
// EN: Side table mapping a TMP_Dropdown to its raw (saved) option strings when the displayed labels are translated;
//     filled by SettingsBindingInstaller, consumed by DropdownTextWidget.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using TMPro;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>
    /// 표시 라벨과 저장값이 다른 텍스트 드롭다운의 원문 목록(스펙 2026-09-15 ui-i18n §4-7). Set으로 옵션을 채우면
    /// DropdownTextWidget이 표시 라벨 대신 같은 인덱스의 원문을 읽고 쓴다 — UI 언어를 바꿔도 settings.json 값이 그대로 맞는다.
    /// 등록하지 않은 드롭다운은 전처럼 표시 라벨이 곧 값이다.
    /// </summary>
    public static class DropdownRawOptions
    {
        // 드롭다운 → 원문 목록. ConditionalWeakTable이라 드롭다운이 파괴되면 항목도 함께 회수된다(씬 재로드 누수 없음).
        static readonly ConditionalWeakTable<TMP_Dropdown, List<string>> s_raw = new ConditionalWeakTable<TMP_Dropdown, List<string>>();

        /// <summary>드롭다운 옵션을 display로 채우고 같은 순서의 raw를 원문 목록으로 등록한다(재호출 시 교체). raw와 display는 길이가 같아야 한다.</summary>
        public static void Set(TMP_Dropdown dd, IReadOnlyList<string> raw, IReadOnlyList<string> display)
        {
            if (dd == null) return;
            var options = new List<TMP_Dropdown.OptionData>(display.Count);
            foreach (var text in display) options.Add(new TMP_Dropdown.OptionData(text));
            dd.options = options;
            s_raw.AddOrUpdate(dd, new List<string>(raw));
        }

        /// <summary>등록된 원문 목록을 돌려준다. 등록하지 않은 드롭다운이면 false.</summary>
        public static bool TryGet(TMP_Dropdown dd, out List<string> raw) => s_raw.TryGetValue(dd, out raw);
    }
}

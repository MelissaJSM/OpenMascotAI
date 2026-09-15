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
        static readonly ConditionalWeakTable<TMP_Dropdown, List<string>> s_raw = new ConditionalWeakTable<TMP_Dropdown, List<string>>();

        public static void Set(TMP_Dropdown dd, IReadOnlyList<string> raw, IReadOnlyList<string> display)
        {
            if (dd == null) return;
            var options = new List<TMP_Dropdown.OptionData>(display.Count);
            foreach (var text in display) options.Add(new TMP_Dropdown.OptionData(text));
            dd.options = options;
            s_raw.AddOrUpdate(dd, new List<string>(raw));
        }

        public static bool TryGet(TMP_Dropdown dd, out List<string> raw) => s_raw.TryGetValue(dd, out raw);
    }
}

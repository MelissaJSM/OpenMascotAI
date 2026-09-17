// ──────────────────────────────────────────────────────────────────────────────
// Layout/MonitorSelectionModel.cs
// 표시 모니터 드롭다운의 라벨 생성·저장값 매칭 — 순수 로직. 라벨 형식은 CaptureMonitorModel도 공유한다.
// SettingsBindingInstaller가 옵션을 만들고, Windows/Display/TransparentApp이 저장값을 ResolveIndex로 디스플레이 인덱스로 푼다.
// EN: Pure label builder and saved-value matcher for the display-monitor dropdown. Options are built by
//     SettingsBindingInstaller; TransparentApp resolves the saved label to a display index (-1 = primary).
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 표시 모니터 드롭다운의 라벨 생성·저장값 매칭 — 순수 로직.
    ///
    /// 저장값은 드롭다운 라벨 문자열 그대로다(MicDevice 방식). 라벨에 순번을 넣는
    /// 이유는 같은 모델 모니터 2대일 때 이름만으로는 구분할 수 없기 때문이다.
    /// 순번·해상도가 함께 박히므로 모니터 구성이 바뀌면 매칭이 깨지는데, 그때는
    /// ResolveIndex가 -1(주 모니터 폴백)을 돌려준다 — 엉뚱한 모니터로 가느니 폴백이 맞다.
    /// </summary>
    public static class MonitorSelectionModel
    {
        /// <summary>드롭다운 0번 옵션 — 저장값으로는 빈 문자열("")로 환원된다. 화면에는 BuildOptions(display: true)가 번역해 보인다.</summary>
        public const string DefaultLabel = "기본 (주 모니터)";   // loc-key
        // 이름이 비어 온 디스플레이의 대체 표기
        const string UnnamedMonitor = "모니터";   // loc-key
        // 주 모니터 라벨 꼬리표
        const string PrimaryMark = ", 주";   // loc-key

        /// <summary>디스플레이 1개 — 이름과 해상도(Screen.GetDisplayLayout에서 옮긴 값).</summary>
        public readonly struct MonitorDesc
        {
            /// <summary>디스플레이 이름(비어 있을 수 있다).</summary>
            public readonly string Name;
            /// <summary>해상도 — 라벨에 박혀 매칭 키의 일부가 된다.</summary>
            public readonly int Width;
            public readonly int Height;
            /// <summary>값 묶음 생성.</summary>
            public MonitorDesc(string name, int width, int height)
            {
                Name = name; Width = width; Height = height;
            }
        }

        /// <summary>표시 라벨 — "1: 이름 (2560×1440, 주)". index 0이 주 모니터(Screen.GetDisplayLayout 규약).
        /// display=false(기본)는 저장·매칭용 한국어 원문, true는 드롭다운에 보일 번역 라벨(스펙 2026-09-15 ui-i18n §4-7).</summary>
        public static string FormatLabel(int index, string name, int width, int height, bool display = false)
        {
            string shown = string.IsNullOrEmpty(name) ? Word(UnnamedMonitor, display) : name;
            string primary = index == 0 ? Word(PrimaryMark, display) : "";
            return $"{index + 1}: {shown} ({width}×{height}{primary})";
        }

        /// <summary>고정 낱말 — 화면용이면 번역, 저장용이면 원문.</summary>
        internal static string Word(string ko, bool display) => display ? Loc.T(ko) : ko;

        /// <summary>디스플레이 목록 → 라벨 목록 (드롭다운 옵션에서 Default 다음에 온다).</summary>
        public static List<string> BuildLabels(IReadOnlyList<MonitorDesc> displays, bool display = false)
        {
            var labels = new List<string>(displays.Count);
            for (int i = 0; i < displays.Count; i++)
                labels.Add(FormatLabel(i, displays[i].Name, displays[i].Width, displays[i].Height, display));
            return labels;
        }

        /// <summary>드롭다운 옵션 전체 — [기본, 모니터1, 모니터2, …].</summary>
        public static List<string> BuildOptions(IReadOnlyList<MonitorDesc> displays, bool display = false)
        {
            var options = new List<string>(displays.Count + 1) { Word(DefaultLabel, display) };
            options.AddRange(BuildLabels(displays, display));
            return options;
        }

        /// <summary>저장 라벨 → 디스플레이 인덱스. 기본값·미발견은 -1(주 모니터 폴백).</summary>
        public static int ResolveIndex(string saved, IReadOnlyList<string> labels)
        {
            if (string.IsNullOrEmpty(saved) || saved == DefaultLabel) return -1;
            for (int i = 0; i < labels.Count; i++)
                if (labels[i] == saved) return i;
            return -1;
        }

        /// <summary>드롭다운 선택 텍스트 → 저장값 (기본 옵션은 ""로 저장).</summary>
        public static string SettingFromOption(string optionText)
            => optionText == DefaultLabel ? "" : optionText;
    }
}

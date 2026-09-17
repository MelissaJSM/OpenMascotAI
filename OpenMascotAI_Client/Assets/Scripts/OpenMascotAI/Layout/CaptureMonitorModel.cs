// ──────────────────────────────────────────────────────────────────────────────
// Layout/CaptureMonitorModel.cs
// 리얼톡 캡처 디스플레이 선택의 순수 로직 — 모니터 정렬·드롭다운 라벨·저장값 변환·캡처 영역 결정.
// SettingsBindingInstaller(드롭다운)·DesktopObserver/ForegroundProbe(캡처 영역)·MonitorInterop(열거 결과)이 쓴다.
// EN: Pure model for the RealTalk capture-monitor picker — sorting, dropdown labels, setting round-trip and
//     the final capture region (saved monitor → character's monitor → primary). Used by the settings dropdown
//     and the desktop observer; EditMode-tested.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 리얼톡 캡처 디스플레이 선택 — 순수 로직(스펙 2026-09-13 realtalk-capture-monitor §4-2).
    ///
    /// 목록 출처는 Win32(MonitorInterop.ListMonitors)라 가상 데스크톱 좌표를 함께 든다 — Unity DisplayInfo에는
    /// 위치가 없다. 라벨 형식은 표시 모니터와 같은 MonitorSelectionModel.FormatLabel이고, 저장값은 라벨 문자열
    /// 그대로("" = 캐릭터가 있는 화면). 구성이 바뀌어 라벨이 안 맞으면 캐릭터 모니터로 폴백한다(오캡처보다 낫다).
    /// </summary>
    public static class CaptureMonitorModel
    {
        /// <summary>드롭다운 0번 옵션 — 저장값으로는 ""로 환원된다.</summary>
        public const string DefaultLabel = "캐릭터가 있는 화면";   // loc-key

        /// <summary>가상 데스크톱 좌표 영역.</summary>
        public readonly struct Region : IEquatable<Region>
        {
            /// <summary>가상 데스크톱 픽셀 — Left/Top이 원점(좌상단), Width/Height가 크기.</summary>
            public readonly int Left, Top, Width, Height;

            /// <summary>원점과 크기로 만든다.</summary>
            public Region(int left, int top, int width, int height)
            {
                Left = left; Top = top; Width = width; Height = height;
            }

            /// <summary>Win32 RECT(left, top, right, bottom)에서 만든다 — MonitorInterop의 rcMonitor 변환용.</summary>
            public static Region FromLtrb(int left, int top, int right, int bottom)
                => new Region(left, top, right - left, bottom - top);

            /// <summary>폭·높이가 0 이하면 빈 영역(캡처 불가) — Choose가 이런 모니터를 건너뛴다.</summary>
            public bool IsEmpty => Width <= 0 || Height <= 0;

            /// <summary>네 값이 전부 같을 때 동등.</summary>
            public bool Equals(Region o) => Left == o.Left && Top == o.Top && Width == o.Width && Height == o.Height;
            /// <summary>박싱 경로의 동등 비교.</summary>
            public override bool Equals(object obj) => obj is Region o && Equals(o);
            /// <summary>네 값을 섞은 해시.</summary>
            public override int GetHashCode() => ((Left * 397 ^ Top) * 397 ^ Width) * 397 ^ Height;
            /// <summary>"(L,T W×H)" 디버그 표기.</summary>
            public override string ToString() => $"({Left},{Top} {Width}×{Height})";
        }

        /// <summary>열거된 모니터 1대 — Win32 장치 이름·가상 데스크톱 영역·주 모니터 여부.</summary>
        public readonly struct Monitor
        {
            /// <summary>장치 이름(예 "\\.\DISPLAY1" 또는 친숙한 이름) — 비어 있으면 라벨에 "모니터"로 대체.</summary>
            public readonly string Name;
            /// <summary>모니터 전체 영역(rcMonitor).</summary>
            public readonly Region Bounds;
            /// <summary>주 모니터인가 — 정렬에서 맨 앞, Choose의 최종 폴백.</summary>
            public readonly bool Primary;

            /// <summary>값 묶음 생성.</summary>
            public Monitor(string name, Region bounds, bool primary)
            {
                Name = name; Bounds = bounds; Primary = primary;
            }
        }

        /// <summary>주 모니터 먼저, 그다음 왼쪽→오른쪽(Left), 위→아래(Top). 입력은 바꾸지 않는다.</summary>
        public static List<Monitor> Sort(IEnumerable<Monitor> monitors)
        {
            var list = new List<Monitor>(monitors);
            list.Sort((a, b) =>
            {
                if (a.Primary != b.Primary) return a.Primary ? -1 : 1;
                int byLeft = a.Bounds.Left.CompareTo(b.Bounds.Left);
                return byLeft != 0 ? byLeft : a.Bounds.Top.CompareTo(b.Bounds.Top);
            });
            return list;
        }

        /// <summary>정렬된 목록 → 라벨("1: 이름 (W×H, 주)"). display는 MonitorSelectionModel.FormatLabel과 같은 뜻.</summary>
        public static List<string> BuildLabels(IReadOnlyList<Monitor> sorted, bool display = false)
        {
            var labels = new List<string>(sorted?.Count ?? 0);
            if (sorted == null) return labels;
            for (int i = 0; i < sorted.Count; i++)
                labels.Add(MonitorSelectionModel.FormatLabel(i, sorted[i].Name, sorted[i].Bounds.Width, sorted[i].Bounds.Height, display));
            return labels;
        }

        /// <summary>드롭다운 옵션 전체 — [캐릭터가 있는 화면, 1: …, 2: …].</summary>
        public static List<string> BuildOptions(IReadOnlyList<Monitor> sorted, bool display = false)
        {
            var options = new List<string> { MonitorSelectionModel.Word(DefaultLabel, display) };
            options.AddRange(BuildLabels(sorted, display));
            return options;
        }

        /// <summary>드롭다운 선택 텍스트 → 저장값(기본 옵션은 "").</summary>
        public static string SettingFromOption(string option)
            => string.IsNullOrEmpty(option) || option == DefaultLabel ? "" : option;

        /// <summary>저장값 → 드롭다운 표시 텍스트("" → 기본 옵션).</summary>
        public static string OptionFromSetting(string saved)
            => string.IsNullOrEmpty(saved) ? DefaultLabel : saved;

        /// <summary>
        /// 캡처 영역 결정. 저장값이 있으면 라벨이 같은 모니터, 없거나(기본) 못 찾으면 캐릭터 모니터,
        /// 캐릭터 모니터도 모르면(에디터 등) 주 모니터. <paramref name="missing"/> = 저장값이 있는데 못 찾음.
        /// <paramref name="sorted"/>는 기본값일 때 null이어도 된다(열거 생략).
        /// </summary>
        public static Region Choose(string saved, IReadOnlyList<Monitor> sorted, Region? character, Region primary, out bool missing)
        {
            missing = false;
            if (!string.IsNullOrEmpty(saved) && saved != DefaultLabel)
            {
                var labels = BuildLabels(sorted);
                for (int i = 0; i < labels.Count; i++)
                    if (labels[i] == saved && !sorted[i].Bounds.IsEmpty) return sorted[i].Bounds;
                missing = true;
            }
            if (character.HasValue && !character.Value.IsEmpty) return character.Value;
            return primary;
        }
    }
}

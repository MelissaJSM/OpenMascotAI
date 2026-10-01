// ──────────────────────────────────────────────────────────────────────────────
// Settings/WindowScaleModel.cs
// 창 배율(보고서 C15) 저장값 규칙 — 기타 탭 드롭다운 "창 배율 100/125/150%"의 선택지·드롭다운 인덱스 변환·손상값 정화·배율 계산. 순수.
// 저장값은 퍼센트 정수 misc.windowScalePercent(기본 100 — 키가 없는 예전 settings.json도 100%라 기존 사용자 변화 없음). 설정창 확인(Save) 때 커밋되고
// GUI/Window/WindowScaleApplier가 설정·로그·매핑 창과 컨텍스트 메뉴의 루트 스케일에 곱한다(캐릭터·말풍선·상태등·캡처 오버레이는 제외).
// 옵션 표기(100%·125%·150%)는 숫자라 번역하지 않는다. SettingsBindingInstaller(드롭다운)·AppSettings.Normalize가 쓴다.
// EN: Pure rules for the window-scale setting (C15) — the three options, dropdown index mapping, normalisation of hand-edited values
//     (nearest option) and the scale factor. Stored as misc.windowScalePercent (default 100, so existing users see no change).
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Settings
{
    /// <summary>창 배율 선택지·변환(순수).</summary>
    public static class WindowScaleModel
    {
        /// <summary>선택지(퍼센트) — 드롭다운 순서.</summary>
        public static readonly int[] Percents = { 100, 125, 150 };
        /// <summary>기본값 — 배율 1(예전 화면 그대로).</summary>
        public const int DefaultPercent = 100;

        /// <summary>저장값 정화 — 선택지면 그대로, 그 밖(손으로 고친 값·손상값)은 가장 가까운 선택지(같은 거리면 작은 쪽). 100 미만은 100.</summary>
        public static int Normalize(int percent)
        {
            if (percent <= Percents[0]) return Percents[0];
            int best = Percents[0];
            int bestDistance = int.MaxValue;
            foreach (var p in Percents)
            {
                int d = Math.Abs(p - percent);
                if (d < bestDistance) { best = p; bestDistance = d; }
            }
            return best;
        }

        /// <summary>저장값 → 드롭다운 인덱스(목록 밖 값은 정화한 선택지의 자리).</summary>
        public static int IndexOf(int percent) => Array.IndexOf(Percents, Normalize(percent));

        /// <summary>드롭다운 인덱스 → 저장값(범위 밖 인덱스는 양 끝으로).</summary>
        public static int FromIndex(int index) => Percents[Math.Max(0, Math.Min(Percents.Length - 1, index))];

        /// <summary>저장값 → 배율(1·1.25·1.5). 손상값은 정화한 뒤 계산한다.</summary>
        public static float Factor(int percent) => Normalize(percent) / 100f;

        /// <summary>선택지 표기 — "125%"(번역하지 않는 숫자 표기).</summary>
        public static string Label(int percent) => Normalize(percent) + "%";

        /// <summary>드롭다운 옵션 표기 전부(Percents 순서).</summary>
        public static string[] Labels()
        {
            var labels = new string[Percents.Length];
            for (int i = 0; i < Percents.Length; i++) labels[i] = Percents[i] + "%";
            return labels;
        }
    }
}

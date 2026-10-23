// ──────────────────────────────────────────────────────────────────────────────
// Layout/ContextMenuModel.cs
// 컨텍스트 메뉴(캐릭터 우클릭·채팅 로그)의 중립 항목 모델과 트레이 항목 변환·카드 폭 계산·카드 위치(창 배율 C15 반영) — 순수.
// UiRuntimeBootstrap.Tray가 FromTray로 항목을 만들고, GUI/Widgets/ContextMenu가 그린다(Place·FitScale로 카드를 화면 안에 둔다).
// EN: Renderer-neutral context-menu item model, conversion from tray items, card-width math and card placement that accounts
//     for the window scale (C15). Built by UiRuntimeBootstrap.Tray, drawn by the ContextMenu widget.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 컨텍스트 메뉴 한 줄. 호출처(트레이·채팅 로그)와 무관한 중립 표현이다.
    /// Label이 null이면 구분선, Run이 null이면 비활성(회색), Checked가 null이면 체크 열이 없다.
    /// 트레이 항목의 IsEnabled가 false(잠금 중)면 Run을 비워 같은 회색 경로로 그린다.
    /// </summary>
    public readonly struct ContextMenuItem
    {
        /// <summary>표시 문구. null이면 구분선.</summary>
        public readonly string Label;
        /// <summary>클릭 시 실행. null이면 비활성(회색).</summary>
        public readonly Action Run;
        /// <summary>토글 체크 상태. null이면 체크 열 없음.</summary>
        public readonly bool? Checked;

        /// <summary>항목 하나를 만든다 — isChecked 생략 시 체크 열 없음.</summary>
        public ContextMenuItem(string label, Action run, bool? isChecked = null)
        {
            Label = label;
            Run = run;
            Checked = isChecked;
        }

        /// <summary>구분선인가(Label == null).</summary>
        public bool IsSeparator => Label == null;

        /// <summary>구분선 항목.</summary>
        public static ContextMenuItem Separator => new ContextMenuItem(null, null);
    }

    /// <summary>트레이 메뉴 항목 → 컨텍스트 메뉴 항목 변환 + 카드 치수 계산.</summary>
    public static class ContextMenuModel
    {
        /// <summary>카드 최소 폭 — 짧은 라벨 메뉴(채팅 로그)의 기존 폭.</summary>
        public const float MinCardWidth = 168f;
        /// <summary>카드 안쪽 패딩(항목 좌우 각각).</summary>
        public const float Pad = 6f;
        /// <summary>뒤집기 판정의 허용 오차(캔버스 px) — 공간에 꼭 맞춘 카드가 부동소수 오차로 욱여넣기가 되지 않게.</summary>
        const float EdgeSlack = 0.01f;
        /// <summary>체크 열이 있는 메뉴의 라벨 왼쪽 들여쓰기. 체크 없는 메뉴는 LabelIndentPlain.</summary>
        public const float LabelIndentWithCheck = 26f;
        /// <summary>체크 열이 없는 메뉴의 라벨 왼쪽 들여쓰기 — 라벨 오른쪽 여백으로도 같은 값을 쓴다.</summary>
        public const float LabelIndentPlain = 10f;
        /// <summary>실측 폭에 더하는 여유 — TMP 실측 오차·말줄임 방지.</summary>
        public const float LabelSlack = 8f;

        /// <summary>
        /// 가장 긴 라벨의 실측 폭으로 카드 폭을 정한다. 폰트를 키운 뒤(2026-09-04 FontSmall 15)
        /// "상태등 왼쪽에 표시"가 고정 168px에 꽉 차던 문제 — 라벨 + 들여쓰기 + 우측 여백 + 패딩 + 여유,
        /// 최소 <see cref="MinCardWidth"/>. 실측이 NaN·음수면 최소 폭.
        /// </summary>
        public static float CardWidth(float maxLabelWidth, bool hasCheckColumn)
        {
            if (float.IsNaN(maxLabelWidth) || maxLabelWidth <= 0f) return MinCardWidth;
            float indent = hasCheckColumn ? LabelIndentWithCheck : LabelIndentPlain;
            float w = maxLabelWidth + indent + LabelIndentPlain + Pad * 2f + LabelSlack;
            return Math.Max(MinCardWidth, w);
        }

        /// <summary>
        /// 카드 좌상단(pivot(0,1)·앵커(0,0)라 anchoredPosition = 좌상단 꼭짓점, 캔버스 단위 = 화면 px) 위치 — 화면에 그려지는 크기는 로컬 크기 × scale.
        /// 세로: 커서에서 아래로 펴고, 아래 공간이 모자라면 위로 뒤집어 커서를 카드 아래 모서리에 두고(클램프로 밀어 올리면 커서가 메뉴 한가운데 얹혀
        /// 곧바로 누른 좌클릭이 엉뚱한 항목을 실행한다), 둘 다 안 되면 화면 안에 욱여넣는다. 가로: 화면 안으로. scale 1이면 예전 배치 그대로.
        /// </summary>
        public static UnityEngine.Vector2 Place(UnityEngine.Vector2 cursor, UnityEngine.Vector2 cardLocalSize, UnityEngine.Vector2 canvasSize, float scale)
        {
            float s = float.IsNaN(scale) || float.IsInfinity(scale) || scale <= 0f ? 1f : scale;
            float w = cardLocalSize.x * s, h = cardLocalSize.y * s;
            float y;
            // EdgeSlack: FitScale이 넓은 쪽에 꼭 맞춘 카드(h == 그쪽 공간)가 부동소수 오차로 욱여넣기로 떨어지지 않게
            if (cursor.y - h >= -EdgeSlack) y = cursor.y;                              // 아래로 펼침
            else if (cursor.y + h <= canvasSize.y + EdgeSlack) y = cursor.y + h;       // 위로 뒤집음
            else y = Math.Max(Math.Min(h, canvasSize.y), Math.Min(cursor.y, canvasSize.y));   // 둘 다 불가 — 화면 안에 욱여넣음(Clamp(cursor, min(h, H), H))
            float x = Math.Max(0f, Math.Min(cursor.x, Math.Max(0f, canvasSize.x - w)));
            return new UnityEngine.Vector2(x, y);
        }

        /// <summary>
        /// 카드에 실제로 쓸 배율 — 요청 배율(창 배율)로 카드가 커서 위·아래 중 넓은 쪽에 안 들어가면 들어가는 만큼만 키운다(가로는 화면 폭 — Place가
        /// 화면 안으로 민다). 화면 높이에 맞추면 긴 메뉴(캐릭터 메뉴 775px)가 125·150%에서 늘 욱여넣기가 돼 커서가 메뉴 한가운데 얹힌다(K10 검토 2).
        /// 1 아래로는 줄이지 않는다(배율 1로도 어느 쪽에도 안 들어가면 100%와 같은 욱여넣기). 잘못된 요청(NaN·1 이하)은 1.
        /// </summary>
        public static float FitScale(float requested, UnityEngine.Vector2 cardLocalSize, UnityEngine.Vector2 canvasSize, UnityEngine.Vector2 cursor)
        {
            if (float.IsNaN(requested) || float.IsInfinity(requested) || requested <= 1f) return 1f;
            float cy = Math.Max(0f, Math.Min(canvasSize.y, cursor.y));
            float room = Math.Max(cy, canvasSize.y - cy);   // 커서 아래(cy)·위(H − cy) 중 넓은 쪽 — 캔버스 y는 아래에서 위로
            float cap = requested;
            if (cardLocalSize.x > 0f) cap = Math.Min(cap, canvasSize.x / cardLocalSize.x);
            if (cardLocalSize.y > 0f) cap = Math.Min(cap, room / cardLocalSize.y);
            return Math.Max(1f, cap);
        }

        /// <summary>
        /// 토글의 체크 상태와 바뀌는 문구(LabelSource)는 <b>이 호출 시점에</b> 평가한다. 결과를 캐시하지 말고
        /// 메뉴를 열 때마다 다시 만들어야 체크 표시가 현재 상태를 따른다.
        /// </summary>
        public static ContextMenuItem[] FromTray(IReadOnlyList<TrayMenuItem> items)
        {
            if (items == null) return Array.Empty<ContextMenuItem>();

            var result = new ContextMenuItem[items.Count];
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                // 구분선 판정은 Kind가 아니라 결과의 Label == null이 정한다 — 라벨 없는
                // 액션 항목이 들어오면 렌더러가 구분선으로 그린다. TrayMenuModel.Build가
                // 항상 라벨을 채운다는 계약에 기대고 있다(생산자가 하나뿐이라 지금은 안전).
                if (it.Kind == TrayItemKind.Separator)
                {
                    result[i] = ContextMenuItem.Separator;
                    continue;
                }

                bool? isChecked = it.Kind == TrayItemKind.Toggle && it.IsChecked != null
                    ? it.IsChecked()
                    : (bool?)null;
                // 잠금 중 비활성 — Execute를 떼어 렌더러가 회색으로 그리게 한다(Run==null 계약).
                bool enabled = it.IsEnabled == null || it.IsEnabled();
                // 문구도 지금 상태로("먼저 말 걸기 30분 쉬기 (12분 남음)", F13) — LabelSource가 없으면 Label 그대로.
                result[i] = new ContextMenuItem(it.DisplayLabel, enabled ? it.Execute : null, isChecked);
            }
            return result;
        }
    }
}

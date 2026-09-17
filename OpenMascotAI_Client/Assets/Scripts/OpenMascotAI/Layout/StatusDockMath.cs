// ──────────────────────────────────────────────────────────────────────────────
// Layout/StatusDockMath.cs
// 상태등(VAD/WS 등) 도킹 좌표 계산 — 작업 영역 아래 모서리 가로 나열(실사용)과 세로 스택(구 경로). 순수 함수.
// GUI/Widgets/StatusDock이 WorkAreaProvider의 작업 영역을 넘겨 SolveHorizontal을 부른다.
// EN: Pure dock math for the status lights — a horizontal row along the bottom of the work area (current)
//     and the legacy vertical stack. Called by the StatusDock widget.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>상태등 도킹 좌표 — 화면 좌/우 하단에서 위로 쌓는 세로 스택 (스크린 픽셀, 원점 좌하단).</summary>
    public static class StatusDockMath
    {
        // 4차 공사(R9)부터 StatusDock의 실사용 경로는 SolveHorizontal — 상태등을
        // 작업표시줄 위 가로 나열로 변경. 세로 스택 Solve는 소비자가 없어졌지만
        // 순수 함수라 무해하므로 삭제하지 않고 유지(계획서 F2 지침).
        /// <summary>세로 스택(구 경로) — 좌/우 하단 모서리에서 위로 쌓는다. 현재 소비자 없음.</summary>
        public static Rect[] Solve(int count, Vector2 cellSize, Vector2 screen,
            bool left, float margin, float spacing)
        {
            var rects = new Rect[Mathf.Max(0, count)];
            float x = left ? margin : screen.x - margin - cellSize.x;
            float y = margin;
            for (int i = 0; i < rects.Length; i++)
            {
                rects[i] = new Rect(x, y, cellSize.x, cellSize.y);
                y += cellSize.y + spacing;
            }
            return rects;
        }

        /// <summary>화면 전체를 영역으로 삼는 편의 오버로드.</summary>
        public static Rect[] SolveHorizontal(int count, Vector2 cellSize, Vector2 screen,
            bool left, float margin, float spacing) =>
            SolveHorizontal(count, cellSize, new Rect(0f, 0f, screen.x, screen.y), left, margin, spacing);

        /// <summary>
        /// 상태등 도킹 좌표 — 주어진 영역의 아래쪽 모서리에 가로로 나열한다.
        ///
        /// area는 작업표시줄을 뺀 **작업 영역**(스크린 픽셀, 원점 좌하단). 창이 화면 전체를
        /// 덮기 때문에 화면 바닥을 기준으로 삼으면 상태등이 작업표시줄 위에 겹쳐 그려진다
        /// (실측 — 시계·트레이 아이콘과 뒤엉켜 오히려 알아보기 어려웠다).
        /// 작업표시줄 정보를 못 얻으면 화면 전체를 그대로 넘기면 된다.
        ///
        /// 우측 도킹은 영역 오른쪽 끝에서 왼쪽으로, 좌측 도킹은 왼쪽 끝에서 오른쪽으로 쌓는다.
        /// </summary>
        public static Rect[] SolveHorizontal(int count, Vector2 cellSize, Rect area,
            bool left, float margin, float spacing)
        {
            var rects = new Rect[Mathf.Max(0, count)];
            float y = area.yMin + margin;
            for (int i = 0; i < rects.Length; i++)
            {
                float x = left
                    ? area.xMin + margin + i * (cellSize.x + spacing)
                    : area.xMax - margin - cellSize.x - i * (cellSize.x + spacing);
                rects[i] = new Rect(x, y, cellSize.x, cellSize.y);
            }
            return rects;
        }
    }
}

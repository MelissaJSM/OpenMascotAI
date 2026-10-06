// ──────────────────────────────────────────────────────────────────────────────
// Layout/SilhouetteProfile.cs
// 캐릭터 실루엣의 "높이별 가로 범위" — 세로를 일정한 행으로 나눠 행마다 가장 왼쪽·오른쪽 x를 적어 둔다. 순수 계산.
// 위성 UI(말풍선·입력창)를 캐릭터 전체 사각형이 아니라 "그 UI가 놓이는 높이의 실루엣" 바로 옆에 붙이려고 쓴다 —
// 트윈테일·망토처럼 아래쪽이 넓은 캐릭터도 머리 옆 UI는 머리 폭만 피하면 된다.
// Characters/CharacterSilhouette가 메시 삼각형을 넣어 만들고, SatelliteLayoutSolver가 TryExtent로 읽는다.
// EN: Per-row horizontal extents of a character silhouette (pure). Lets the satellite UI hug the silhouette at the
//     height it actually occupies instead of the full bounding box. Filled from mesh triangles by CharacterSilhouette,
//     queried by SatelliteLayoutSolver.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 실루엣 프로필 — [yMin, yMax]를 rows개의 가로 띠(행)로 나누고 행마다 x 범위를 모은다.
    /// 좌표계는 넣는 쪽이 정한다(위성 배치에서는 "캡처 시점 스크린 px ÷ 배율, 캐릭터 루트 기준").
    /// 범위 밖(yMin 아래·yMax 위)의 도형은 잘라 버린다. 메인 스레드 전용이 아니며 Unity 오브젝트를 만지지 않는다.
    /// </summary>
    public sealed class SilhouetteProfile
    {
        readonly float _yMin, _yMax, _rowHeight;
        readonly float[] _min, _max;   // 행별 x 범위 — 빈 행은 _min > _max

        /// <summary>[yMin, yMax]를 rows개 행으로 나눈 빈 프로필. rows는 1 이상, yMax는 yMin보다 커야 한다(아니면 최소 높이로 보정).</summary>
        public SilhouetteProfile(float yMin, float yMax, int rows)
        {
            if (rows < 1) rows = 1;
            if (!(yMax > yMin)) yMax = yMin + 1e-3f;
            _yMin = yMin; _yMax = yMax; _rowHeight = (yMax - yMin) / rows;
            _min = new float[rows]; _max = new float[rows];
            for (int i = 0; i < rows; i++) { _min[i] = float.MaxValue; _max[i] = float.MinValue; }
        }

        /// <summary>아직 아무 도형도 들어오지 않았는가.</summary>
        public bool IsEmpty { get; private set; } = true;

        /// <summary>선분 하나를 넣는다 — 선분이 지나는 행마다 그 행 안에 든 부분의 x 범위로 넓힌다.</summary>
        public void AddSegment(Vector2 a, Vector2 b)
        {
            float lo = Mathf.Min(a.y, b.y), hi = Mathf.Max(a.y, b.y);
            if (!(hi >= _yMin) || !(lo <= _yMax)) return;   // 범위 밖(또는 NaN)
            lo = Mathf.Max(lo, _yMin); hi = Mathf.Min(hi, _yMax);
            float dy = b.y - a.y;
            if (Mathf.Abs(dy) < 1e-12f) { Widen(RowOf(lo), a.x, b.x); return; }   // 수평 선분 — 한 행에 통째로
            int r0 = RowOf(lo), r1 = RowOf(hi);
            for (int r = r0; r <= r1; r++)
            {
                // 이 행 안에 든 구간 [ya, yb]의 양 끝 x — 선분은 직선이라 그 사이 x는 두 값 사이다.
                float ya = Mathf.Max(lo, _yMin + r * _rowHeight), yb = Mathf.Min(hi, _yMin + (r + 1) * _rowHeight);
                if (ya > yb) continue;   // 행 경계에 걸친 끝점 — 이웃 행이 이미 담았다
                Widen(r, a.x + (b.x - a.x) * (ya - a.y) / dy, a.x + (b.x - a.x) * (yb - a.y) / dy);
            }
        }

        /// <summary>행 r의 범위를 두 x를 품도록 넓힌다.</summary>
        void Widen(int r, float x0, float x1)
        {
            if (x0 > x1) { float t = x0; x0 = x1; x1 = t; }
            if (x0 < _min[r]) _min[r] = x0;
            if (x1 > _max[r]) _max[r] = x1;
            IsEmpty = false;
        }

        /// <summary>삼각형 하나를 넣는다. 삼각형이 어떤 행에서 차지하는 x 범위는 세 변이 그 행에서 차지하는 범위의 합과 같다.</summary>
        public void AddTriangle(Vector2 a, Vector2 b, Vector2 c)
        {
            AddSegment(a, b);
            AddSegment(b, c);
            AddSegment(c, a);
        }

        /// <summary>세로 구간 [y0, y1]에 조금이라도 걸친 행들의 x 범위 합집합. 그 구간에 실루엣이 없으면 false.</summary>
        public bool TryExtent(float y0, float y1, out float xMin, out float xMax)
        {
            xMin = 0f; xMax = 0f;
            if (y0 > y1) { float t = y0; y0 = y1; y1 = t; }
            if (IsEmpty || !(y1 >= _yMin) || !(y0 <= _yMax)) return false;
            int r0 = RowOf(Mathf.Max(y0, _yMin));
            // 윗끝이 행 경계에 딱 걸리면 그 위 행은 구간과 겹치는 높이가 0이다 — 넣지 않는다.
            int r1 = Mathf.Clamp(Mathf.CeilToInt((Mathf.Min(y1, _yMax) - _yMin) / _rowHeight) - 1, r0, _min.Length - 1);
            float lo = float.MaxValue, hi = float.MinValue;
            for (int r = r0; r <= r1; r++)
            {
                if (_min[r] > _max[r]) continue;
                if (_min[r] < lo) lo = _min[r];
                if (_max[r] > hi) hi = _max[r];
            }
            if (lo > hi) return false;
            xMin = lo; xMax = hi;
            return true;
        }

        /// <summary>y가 속한 행 번호(0 = 맨 아래). 범위 밖은 가장자리 행으로 모은다.</summary>
        int RowOf(float y) => Mathf.Clamp(Mathf.FloorToInt((y - _yMin) / _rowHeight), 0, _min.Length - 1);

        /// <summary>
        /// 월드 좌표 → 프로필 좌표 행렬(원근 포함 — Matrix4x4.MultiplyPoint로 쓴다).
        /// 프로필 좌표 = (스크린 px − <paramref name="originPx"/>) ÷ <paramref name="pxPerUnit"/>.
        /// 원점을 캐릭터 루트의 스크린 위치로, 배율을 루트 로컬 1단위의 px로 주면 루트가 옮겨지거나 커져도 프로필을 그대로 다시 쓸 수 있다.
        /// worldToClip = 카메라의 projectionMatrix × worldToCameraMatrix, pixelWidth/Height = 카메라 뷰포트 크기(px).
        /// </summary>
        public static Matrix4x4 WorldToProfile(Matrix4x4 worldToClip, float pixelWidth, float pixelHeight, Vector2 originPx, float pxPerUnit)
        {
            // 클립 좌표를 w로 나눈 값(−1..1)을 px로 펴고, 원점을 빼고, 배율로 나누는 것까지 한 행렬에 접는다:
            // x' = ndc.x × W/(2k) + (W/2 − ox)/k. 마지막 행이 (0,0,0,1)이라 MultiplyPoint의 w 나눗셈 뒤에도 식이 그대로 선다.
            var ndcToProfile = Matrix4x4.identity;
            ndcToProfile.m00 = pixelWidth / (2f * pxPerUnit);
            ndcToProfile.m03 = (pixelWidth * 0.5f - originPx.x) / pxPerUnit;
            ndcToProfile.m11 = pixelHeight / (2f * pxPerUnit);
            ndcToProfile.m13 = (pixelHeight * 0.5f - originPx.y) / pxPerUnit;
            return ndcToProfile * worldToClip;
        }
    }
}

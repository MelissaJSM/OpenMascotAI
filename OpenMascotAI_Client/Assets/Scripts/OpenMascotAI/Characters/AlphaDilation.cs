// ──────────────────────────────────────────────────────────────────────────────
// Characters/AlphaDilation.cs
// 런타임 로드 PNG의 투명 텍셀 RGB를 이웃 불투명색으로 채우는 알파 팽창(깊이 제한 BFS, 병렬).
// 에디터 임포터의 alphaIsTransparency를 대신해 Cubism 셰이더의 흰 테두리를 막는다.
// CharacterTextureLoader.DilateAlpha가 텍스처 1장당 로드 시 1회 부른다. 순수 배열 연산이라 EditMode 테스트 대상.
// EN: Alpha dilation for runtime-loaded PNGs — fills RGB of transparent texels from solid neighbours
//     (depth-limited BFS, parallel per level) so Cubism's premultiplied sampling shows no white fringe.
//     Called once per texture from CharacterTextureLoader.DilateAlpha.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace OpenMascotAI.Characters
{
    /// <summary>
    /// 알파 팽창(alphaIsTransparency 대체): 투명(a==0) 텍셀의 RGB를 인접 불투명/이미 채워진 텍셀 평균색으로 채운다.
    /// 깊이 제한 BFS. 알파는 바꾸지 않는다.
    ///
    /// 왜 필요한가 — Cubism 에디터 임포터는 TextureImporter.alphaIsTransparency=true를 강제해(에셋 임포트 시
    /// RGB를 투명 영역으로 번지게 한다) 흰 테두리를 막는다. 런타임 Texture2D.LoadImage는 그 처리를 하지 않아
    /// PNG의 투명 텍셀 RGB(보통 흰색)가 그대로 남고, Cubism 셰이더가 스트레이트 알파를 샘플링한 뒤
    /// 프리멀티플라이(COLOR.rgb *= COLOR.a)하므로 바이리니어·밉 필터링이 경계에서 흰색을 섞어 흰 테두리를 만든다.
    /// </summary>
    public static class AlphaDilation
    {
        /// <summary>기본 팽창 깊이. 일반적인 표시 크기에서 쓰이는 밉 레벨까지 덮는다.</summary>
        public const int DefaultMaxDepth = 16;

        // visited 상태
        const byte Unvisited = 0;
        const byte Solid = 1;     // a>0 이거나 이미 채워진 텍셀 — 평균의 재료가 된다
        const byte Queued = 2;    // 이번/다음 레벨 프런티어에 이미 들어간 텍셀

        /// <summary>이 크기 이상의 프런티어에서만 레벨 색 계산을 병렬화한다(작은 레벨은 스케줄링이 더 비싸다).</summary>
        const int ParallelThreshold = 4096;

        /// <summary>
        /// px를 제자리에서 팽창시킨다. 성능: 8192² 전수 주사는 텍스처당 로드 시 1회(수백 ms 규모)이며
        /// 초기 주사와 레벨별 색 계산을 병렬화한다. 레벨 처리 순서는 결과에 영향을 주지 않는다 —
        /// 각 레벨의 색은 직전 레벨까지 확정된(Solid) 이웃에서만 계산하기 때문이다.
        /// parallel=false는 레벨별 색 계산 패스만 순차로 돌린다(테스트 기준선용, 결과는 병렬과 바이트 동일) —
        /// 초기 주사(불투명 표시 + 프런티어 수집)는 parallel 값과 무관하게 항상 행 단위로 병렬 실행되며,
        /// 행별로 계산이 독립적이라 결정적이다.
        /// </summary>
        /// <returns>채운 텍셀 수</returns>
        public static int Dilate(Color32[] px, int width, int height, int maxDepth = DefaultMaxDepth, bool parallel = true)
        {
            if (px == null || width <= 0 || height <= 0 || px.Length < width * height || maxDepth <= 0) return 0;

            var visited = new byte[width * height];
            var rowFrontier = new List<int>[height];

            // 1) 초기 주사 — 불투명 표시 + 각 행의 프런티어(투명이면서 4이웃에 불투명이 있는 텍셀) 수집.
            //    두 단계로 나눈다: 프런티어 판정이 이웃의 Solid 표시를 읽어야 하므로.
            Parallel.For(0, height, y =>
            {
                int row = y * width;
                for (int x = 0; x < width; x++)
                    if (px[row + x].a > 0) visited[row + x] = Solid;
            });

            Parallel.For(0, height, y =>
            {
                List<int> list = null;
                int row = y * width;
                for (int x = 0; x < width; x++)
                {
                    int i = row + x;
                    if (visited[i] != Unvisited) continue;
                    if (!HasSolid4Neighbour(visited, width, height, x, y)) continue;
                    (list ?? (list = new List<int>())).Add(i);
                }
                rowFrontier[y] = list;
            });

            // 행 순서대로 합쳐 결정적인 프런티어를 만든다.
            var frontier = new List<int>();
            for (int y = 0; y < height; y++)
            {
                var list = rowFrontier[y];
                if (list == null) continue;
                foreach (var i in list) { visited[i] = Queued; frontier.Add(i); }
            }

            int filled = 0;
            var next = new List<int>();
            for (int depth = 0; depth < maxDepth && frontier.Count > 0; depth++)
            {
                // (a) 이번 레벨의 색 계산 — 제자리 기록이 안전한 이유: 프런티어 텍셀은 아직 Queued라
                //     평균의 재료(Solid)로 읽히지 않는다. 프런티어 텍셀은 각자 자기 칸만 쓰고 재료는
                //     직전 레벨까지 확정된 Solid만 읽으므로 청크 병렬화가 결과를 바꾸지 않는다
                //     (Dilate_ParallelMatchesSequential_OnNoisyImage가 순차와 바이트 동일을 보장).
                int filledThisLevel = 0;
                var fr = frontier;   // 람다 캡처용(아래 swap으로 참조가 바뀌므로 지역에 고정)
                if (parallel && fr.Count >= ParallelThreshold)
                {
                    int chunks = System.Environment.ProcessorCount * 4;
                    int chunkSize = (fr.Count + chunks - 1) / chunks;
                    var counts = new int[chunks];
                    Parallel.For(0, chunks, ci =>
                    {
                        int start = ci * chunkSize, end = System.Math.Min(fr.Count, start + chunkSize);
                        int local = 0;
                        for (int k = start; k < end; k++)
                        {
                            int i = fr[k];
                            int x = i % width, y = i / width;
                            if (TryAverage8(px, visited, width, height, x, y, out var c))
                            {
                                px[i] = new Color32(c.r, c.g, c.b, px[i].a);   // 알파는 그대로
                                local++;
                            }
                        }
                        counts[ci] = local;
                    });
                    foreach (var n in counts) filledThisLevel += n;
                }
                else
                {
                    foreach (var i in fr)
                    {
                        int x = i % width, y = i / width;
                        if (TryAverage8(px, visited, width, height, x, y, out var c))
                        {
                            px[i] = new Color32(c.r, c.g, c.b, px[i].a);   // 알파는 그대로
                            filledThisLevel++;
                        }
                    }
                }
                filled += filledThisLevel;

                // (b) 레벨 확정 — 이제부터 다음 레벨의 재료가 된다.
                foreach (var i in frontier) visited[i] = Solid;

                // (c) 다음 레벨 수집 — 미방문 투명 4이웃(중복은 Queued 표시로 제거).
                next.Clear();
                foreach (var i in frontier)
                {
                    int x = i % width, y = i / width;
                    TryEnqueue(visited, next, width, height, x - 1, y);
                    TryEnqueue(visited, next, width, height, x + 1, y);
                    TryEnqueue(visited, next, width, height, x, y - 1);
                    TryEnqueue(visited, next, width, height, x, y + 1);
                }

                var swap = frontier; frontier = next; next = swap;
            }

            return filled;
        }

        /// <summary>초기 프런티어 판정 — (x,y)의 상하좌우 4이웃 중 Solid가 하나라도 있는가.</summary>
        static bool HasSolid4Neighbour(byte[] visited, int w, int h, int x, int y)
        {
            if (x > 0 && visited[y * w + x - 1] == Solid) return true;
            if (x + 1 < w && visited[y * w + x + 1] == Solid) return true;
            if (y > 0 && visited[(y - 1) * w + x] == Solid) return true;
            if (y + 1 < h && visited[(y + 1) * w + x] == Solid) return true;
            return false;
        }

        /// <summary>(x,y)가 범위 안이고 아직 미방문 투명 텍셀이면 Queued로 표시하고 다음 레벨 프런티어에 넣는다.</summary>
        static void TryEnqueue(byte[] visited, List<int> next, int w, int h, int x, int y)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            int i = y * w + x;
            if (visited[i] != Unvisited) return;
            visited[i] = Queued;
            next.Add(i);
        }

        /// <summary>8이웃 중 Solid인 텍셀들의 RGB 정수 평균.</summary>
        static bool TryAverage8(Color32[] px, byte[] visited, int w, int h, int x, int y, out Color32 result)
        {
            int r = 0, g = 0, b = 0, n = 0;
            int y0 = y > 0 ? y - 1 : 0, y1 = y + 1 < h ? y + 1 : h - 1;
            int x0 = x > 0 ? x - 1 : 0, x1 = x + 1 < w ? x + 1 : w - 1;
            for (int yy = y0; yy <= y1; yy++)
            {
                int row = yy * w;
                for (int xx = x0; xx <= x1; xx++)
                {
                    if (xx == x && yy == y) continue;
                    int i = row + xx;
                    if (visited[i] != Solid) continue;
                    var c = px[i];
                    r += c.r; g += c.g; b += c.b; n++;
                }
            }
            if (n == 0) { result = default; return false; }
            result = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 0);
            return true;
        }
    }
}

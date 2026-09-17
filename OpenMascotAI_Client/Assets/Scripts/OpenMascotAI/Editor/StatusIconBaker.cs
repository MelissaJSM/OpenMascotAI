// ──────────────────────────────────────────────────────────────────────────────
// Editor/StatusIconBaker.cs
// 상태등 아이콘 5종(status_realtalk/vad/think/server/jarvis)을 코드로 그려 Assets/UI/Baked/Status/*.png(128px, 흰색+알파)로 굽고
// Sprite 임포트 설정을 맞추는 베이커. 메뉴 Tools/OpenMascotAI/Bake Status Icons 또는 -executeMethod ...StatusIconBaker.Bake.
// 멱등(바이트가 같으면 다시 쓰지 않는다). 이 PNG를 씬에 배선하는 쪽은 StatusLightsBaker, 색은 런타임 StatusLightPalette.
// EN: Editor tool that rasterizes the five status-light glyphs from signed-shape functions with 3x3
//     coverage anti-aliasing, writes them as white-alpha PNG sprites and pins the importer settings.
//     Idempotent; StatusLightsBaker wires the sprites into the scene.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 상태등 아이콘 생성(멱등). 도형을 코드로 그려 PNG로 굽는다 —
    /// Assets/UI/Baked의 Circle·RoundedControl과 같은 성격의 산출물이다.
    ///
    /// **왜 그려서 굽나**: 예전 아이콘은 출처 불명의 512×512 PNG 24장(약 600KB)이었고,
    /// 30px로 그려지는 표시등에 과했으며 상태 색이 그림에 박혀 있어 테마를 못 따라갔다.
    /// 코드로 그리면 라이선스가 깨끗하고, 모드가 늘어도 <see cref="Shapes"/>에 한 줄이면 되고,
    /// 색은 런타임에 StatusLightPalette가 얹는다(도형은 흰색 알파만 갖는다).
    ///
    /// 그리기는 커버리지 기반 안티에일리어싱이다 — 픽셀마다 3×3으로 잘게 나눠 도형 안에
    /// 든 비율을 알파로 쓴다. 128px로 구워 30px로 축소되므로 가장자리가 부드럽다.
    /// </summary>
    public static class StatusIconBaker
    {
        const string OutDir = "Assets/UI/Baked/Status";
        /// <summary>굽는 해상도(px). 화면에는 30px로 그려지지만 여유를 둬 축소 품질을 확보한다.</summary>
        const int Size = 128;
        /// <summary>픽셀당 안티에일리어싱 표본(가로·세로 각각).</summary>
        const int Aa = 3;
        /// <summary>선 두께(0~1 정규화 좌표). 30px에서 약 2px로 보인다.</summary>
        const float Stroke = 0.075f;

        /// <summary>도형 = 정규화 좌표(0~1, 원점 좌하단)에서 "이 점이 도형 안인가"를 답하는 함수.</summary>
        public static readonly (string Name, Func<Vector2, bool> Hit)[] Shapes =
        {
            ("status_realtalk", Realtalk),
            ("status_vad",      Vad),
            ("status_think",    Think),
            ("status_server",   Server),
            ("status_jarvis",   Jarvis),
        };

        /// <summary>
        /// Shapes를 전부 렌더해 PNG로 쓰고(내용이 같으면 건너뜀), 임포트 설정을 Sprite/Single로 맞춘 뒤 SelfCheck한다.
        /// 임포트 반영을 위해 AssetDatabase.Refresh를 두 번 부른다.
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Status Icons")]
        public static void Bake()
        {
            Directory.CreateDirectory(OutDir);
            var written = new List<string>();
            foreach (var (name, hit) in Shapes)
            {
                var path = Path.Combine(OutDir, name + ".png").Replace('\\', '/');
                var png = Render(hit);
                // 내용이 같으면 다시 쓰지 않는다 — 재실행마다 파일 시각·메타가 흔들리지 않게(멱등).
                if (File.Exists(path) && BytesEqual(File.ReadAllBytes(path), png)) continue;
                File.WriteAllBytes(path, png);
                written.Add(name);
            }
            AssetDatabase.Refresh();
            foreach (var (name, _) in Shapes) ApplyImportSettings(Path.Combine(OutDir, name + ".png").Replace('\\', '/'));
            // 임포트 설정을 바꾼 뒤 한 번 더 — SelfCheck가 Sprite로 읽으려면 반영이 끝나 있어야 한다.
            AssetDatabase.Refresh();
            SelfCheck();
            Debug.Log($"[StatusIconBaker] OK — 아이콘 {Shapes.Length}개 " +
                      (written.Count == 0 ? "(변경 없음)" : "갱신: " + string.Join(", ", written)));
        }

        // ── 도형 ────────────────────────────────────────────────────────────────
        // 좌표는 0~1, 원점 좌하단. 30px 표시등에서 알아볼 수 있도록 요소를 크고 적게 둔다.

        /// <summary>리얼톡 — 파형 막대 3개(가운데가 가장 높다).</summary>
        static bool Realtalk(Vector2 p)
        {
            // Bar의 셋째 인자는 끝 좌표가 아니라 **길이**다 — 끝 좌표를 넘겨 막대가 위로
            // 삐져나갔고 SelfCheck의 여백 검사가 잡았다. 둥근 끝(half)까지 더해 0.9 안쪽에 둔다.
            float half = Stroke * 0.9f;
            if (Bar(p, 0.26f, 0.34f, 0.32f, half)) return true;   // 왼쪽(중간)  0.34~0.66
            if (Bar(p, 0.50f, 0.22f, 0.56f, half)) return true;   // 가운데(가장 김) 0.22~0.78
            if (Bar(p, 0.74f, 0.38f, 0.24f, half)) return true;   // 오른쪽(가장 짧음) 0.38~0.62
            return false;
        }

        /// <summary>음성 감지 — 마이크 몸통 + 받침대, 좌우로 감지 호.</summary>
        static bool Vad(Vector2 p)
        {
            // 마이크 캡슐(세로 둥근 막대)
            if (Capsule(p, new Vector2(0.5f, 0.44f), new Vector2(0.5f, 0.74f), 0.115f)) return true;
            // 받침 — 아래 반원 테두리
            if (Ring(p, new Vector2(0.5f, 0.50f), 0.235f, Stroke * 0.8f) && p.y < 0.50f) return true;
            // 스탠드
            if (Bar(p, 0.5f, 0.16f, 0.27f, Stroke * 0.45f)) return true;
            return false;
        }

        /// <summary>생각 모드 — 사각별(반짝임) 하나 + 작은 것 하나.</summary>
        static bool Think(Vector2 p)
        {
            if (Sparkle(p, new Vector2(0.47f, 0.46f), 0.32f)) return true;   // 가운데 — 치우치면 기울어 보인다
            if (Sparkle(p, new Vector2(0.79f, 0.81f), 0.13f)) return true;   // 곁다리 반짝임
            return false;
        }

        /// <summary>서버 연결 — 맞물린 사슬 고리 두 개(대각선).</summary>
        static bool Server(Vector2 p)
        {
            // 겹치는 두 고리를 그대로 둔다 — 사분면을 잘라내 "맞물린" 느낌을 내려 했더니
            // 자른 자국이 남아 고리가 깨져 보였다(실측). 겹침만으로 사슬로 읽힌다.
            float t = Stroke * 0.85f;
            if (Ring(p, new Vector2(0.37f, 0.63f), 0.20f, t)) return true;
            if (Ring(p, new Vector2(0.63f, 0.37f), 0.20f, t)) return true;
            return false;
        }

        /// <summary>자비스 — 바깥 고리 + 가운데 채운 코어(작업을 대신 수행하는 모드).</summary>
        static bool Jarvis(Vector2 p)
        {
            if (Ring(p, new Vector2(0.5f, 0.5f), 0.34f, Stroke * 0.85f)) return true;
            if (Disc(p, new Vector2(0.5f, 0.5f), 0.145f)) return true;
            // 고리 안쪽의 짧은 눈금 넷. 코어(반지름 0.145)와 **띄워야** 한다 —
            // 붙이면 살+코어+살이 이어져 십자 막대 하나로 뭉쳐 보인다(실측).
            float tick = Stroke * 0.4f, len = 0.10f;
            if (Bar(p, 0.5f, 0.185f, len, tick)) return true;    // 아래
            if (Bar(p, 0.5f, 0.715f, len, tick)) return true;    // 위
            if (BarH(p, 0.5f, 0.185f, len, tick)) return true;   // 왼쪽
            if (BarH(p, 0.5f, 0.715f, len, tick)) return true;   // 오른쪽
            return false;
        }

        // ── 원시 도형 ────────────────────────────────────────────────────────────
        /// <summary>채운 원 — 중심 c, 반지름 r.</summary>
        static bool Disc(Vector2 p, Vector2 c, float r) => (p - c).sqrMagnitude <= r * r;

        /// <summary>고리 — 중심 c, 반지름 r, 선 두께 t(r을 가운데 두고 안팎 t/2).</summary>
        static bool Ring(Vector2 p, Vector2 c, float r, float t)
        {
            float d = (p - c).magnitude;
            return d <= r + t * 0.5f && d >= r - t * 0.5f;
        }

        /// <summary>세로 막대(둥근 끝). x 중심, y0..y0+len.</summary>
        static bool Bar(Vector2 p, float x, float y0, float len, float half)
            => Capsule(p, new Vector2(x, y0), new Vector2(x, y0 + len), half);

        /// <summary>가로 막대(둥근 끝). y 중심, x0..x0+len.</summary>
        static bool BarH(Vector2 p, float y, float x0, float len, float half)
            => Capsule(p, new Vector2(x0, y), new Vector2(x0 + len, y), half);

        /// <summary>캡슐 — 선분 a→b에서 거리 r 이내(둥근 끝 막대). 선분에 사영한 점까지의 거리로 판정한다.</summary>
        static bool Capsule(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            var ab = b - a; var ap = p - a;
            float t = ab.sqrMagnitude <= 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(ap, ab) / ab.sqrMagnitude);
            return (ap - ab * t).sqrMagnitude <= r * r;
        }

        /// <summary>사각별 — 네 갈래가 오목하게 이어지는 반짝임(|x|^0.5 + |y|^0.5 &lt;= 1 형태).</summary>
        static bool Sparkle(Vector2 p, Vector2 c, float r)
        {
            float x = Mathf.Abs(p.x - c.x) / r, y = Mathf.Abs(p.y - c.y) / r;
            if (x > 1f || y > 1f) return false;
            return Mathf.Sqrt(x) + Mathf.Sqrt(y) <= 1f;
        }

        // ── 렌더 ────────────────────────────────────────────────────────────────
        /// <summary>흰색 + 커버리지 알파로 굽는다. 색은 런타임에 StatusLightPalette가 얹는다.</summary>
        static byte[] Render(Func<Vector2, bool> hit)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            var px = new Color32[Size * Size];
            float step = 1f / (Size * Aa);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int inside = 0;
                for (int sy = 0; sy < Aa; sy++)
                for (int sx = 0; sx < Aa; sx++)
                {
                    var p = new Vector2((x * Aa + sx + 0.5f) * step, (y * Aa + sy + 0.5f) * step);
                    if (hit(p)) inside++;
                }
                byte a = (byte)Mathf.RoundToInt(255f * inside / (Aa * Aa));
                px[y * Size + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            var png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            return png;
        }

        /// <summary>PNG 임포터를 Sprite/Single·알파 투명·밉맵 없음·Bilinear로 맞춘다. 이미 맞으면 재임포트하지 않는다(멱등).</summary>
        static void ApplyImportSettings(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null)
            {
                // 갓 쓴 파일이라 아직 임포트 전일 수 있다 — 동기로 한 번 밀어 넣고 다시 잡는다.
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) throw new Exception("텍스처 임포터를 얻지 못했다: " + path);
            }
            // spriteImportMode를 Single로 못 박아야 Sprite 서브에셋이 생긴다 — 3D 프로젝트라
            // 기본값이 None이고, textureType만 Sprite로 바꾸면 LoadAssetAtPath<Sprite>가 null이다.
            bool dirty = imp.textureType != TextureImporterType.Sprite
                         || imp.spriteImportMode != SpriteImportMode.Single
                         || imp.alphaIsTransparency != true
                         || imp.mipmapEnabled != false
                         || imp.filterMode != FilterMode.Bilinear;
            if (!dirty) return;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.filterMode = FilterMode.Bilinear;
            imp.SaveAndReimport();
        }

        /// <summary>바이트 배열 완전 일치 비교(멱등 판정용).</summary>
        static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        // ── 검증 ────────────────────────────────────────────────────────────────
        /// <summary>
        /// 굽고 난 뒤 자가 검증 — 각 아이콘이 Sprite로 로드되는지, 32×32 표본 채움 비율이 4%~60% 안인지(빈 아이콘·꽉 찬 사각형 배제),
        /// 도형이 가장자리 1% 띠에 닿지 않는지. 어긋나면 예외.
        /// </summary>
        static void SelfCheck()
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }

            foreach (var (name, hit) in Shapes)
            {
                var path = Path.Combine(OutDir, name + ".png").Replace('\\', '/');
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Must(sprite != null, $"{name}: 스프라이트로 임포트되지 않았다");

                // 도형이 실제로 그려졌는지 — 빈 아이콘(전부 투명)이나 꽉 찬 사각형은 둘 다 사고다.
                int inside = 0, total = 0;
                for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    total++;
                    if (hit(new Vector2((x + 0.5f) / 32f, (y + 0.5f) / 32f))) inside++;
                }
                float fill = (float)inside / total;
                Must(fill > 0.04f, $"{name}: 채움 {fill:P0} — 30px에서 보이지 않을 만큼 얇거나 비었다");
                Must(fill < 0.60f, $"{name}: 채움 {fill:P0} — 뭉개져 도형을 알아볼 수 없다");

                // 가장자리 여백 — 30px 표시등이 서로 붙어 있어 테두리까지 꽉 차면 뭉쳐 보인다.
                for (int i = 0; i < 32; i++)
                {
                    float t = (i + 0.5f) / 32f;
                    Must(!hit(new Vector2(t, 0.01f)) && !hit(new Vector2(t, 0.99f))
                         && !hit(new Vector2(0.01f, t)) && !hit(new Vector2(0.99f, t)),
                        $"{name}: 도형이 가장자리에 닿는다 — 여백이 필요하다");
                }
            }
        }
    }
}

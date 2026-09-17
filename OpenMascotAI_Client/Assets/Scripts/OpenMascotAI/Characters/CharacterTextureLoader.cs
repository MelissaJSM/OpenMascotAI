// ──────────────────────────────────────────────────────────────────────────────
// Characters/CharacterTextureLoader.cs
// 모델 텍스처 PNG 바이트 → Texture2D. 알파 팽창(AlphaDilation) → 품질 정책(원본/BC3 압축/4096·2048 축소) → 샘플러 설정 → 밉맵·CPU 사본 해제.
// CharacterLoader.LoadSteps가 텍스처마다 부른다(메인 스레드, GPU Blit 사용). 진단 문자열은 CharacterHost 요약에 실린다.
// EN: Decodes a model texture PNG into a Texture2D: alpha dilation first, then the quality policy (original /
//     BC3 / downscale), sampler settings, mipmaps and CPU-copy release. Called per texture from
//     CharacterLoader.LoadSteps on the main thread (uses a GPU Blit for downscaling).
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Characters
{
    /// <summary>PNG 바이트 → Texture2D(스펙 §4.1-2). Original/BC3/축소 정책, Clamp·Trilinear·aniso 4.</summary>
    public static class CharacterTextureLoader
    {
        /// <summary>
        /// PNG 바이트를 디코드해 품질 정책을 적용한 최종 텍스처를 돌려준다(실패 시 null + diagnostics).
        /// 순서: LoadImage → 알파 팽창 → (축소) → (BC3 압축) → Clamp/Trilinear/aniso 4 → Apply(밉맵, CPU 사본 해제 = 이후 읽기 불가).
        /// diagnostics는 크기·포맷·추정 VRAM·팽창 텍셀 수를 담은 진단 1줄. 메인 스레드 전용.
        /// </summary>
        public static Texture2D Load(byte[] png, TextureQuality quality, out string diagnostics)
        {
            diagnostics = "";
            if (png == null || png.Length == 0) { diagnostics = Loc.T("텍스처 데이터 없음"); return null; }
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (!tex.LoadImage(png, false)) { Object.DestroyImmediate(tex); diagnostics = Loc.T("PNG 디코드 실패"); return null; }
            int srcW = tex.width, srcH = tex.height;

            // 알파 팽창은 반드시 축소·압축 전에 — 필터링(Blit 축소·밉 생성·BC3 압축) 전에 투명 텍셀의
            // RGB를 고쳐 놓아야 흰색이 경계로 새지 않는다.
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int dilated = DilateAlpha(tex);
            sw.Stop();

            int maxSize = quality == TextureQuality.Down4096 ? 4096 : quality == TextureQuality.Down2048 ? 2048 : 0;
            if (maxSize > 0 && (tex.width > maxSize || tex.height > maxSize))
            {
                var scaled = Downscale(tex, maxSize);
                Object.DestroyImmediate(tex);
                tex = scaled;
            }
            bool compressed = false;
            if (quality == TextureQuality.CompressedBC3)
            {
                tex.Compress(true);   // RGBA → DXT5(BC3)
                compressed = true;
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            tex.Apply(quality != TextureQuality.CompressedBC3, true);    // 밉맵 갱신(압축본은 Compress가 이미 처리) + CPU 사본 해제
            diagnostics = $"{srcW}x{srcH} → {tex.width}x{tex.height} {tex.format} ({quality}) ≈{EstimateBytes(tex) / (1024 * 1024)}MB";
            if (dilated > 0) diagnostics += $" 알파팽창 {dilated}px {sw.ElapsedMilliseconds}ms";   // loc-ignore
            if (compressed && tex.format != TextureFormat.DXT5 && tex.format != TextureFormat.DXT1)
                diagnostics += " (BC3 미적용: 치수가 4의 배수가 아니거나 압축 불가)";   // loc-ignore
            return tex;
        }

        /// <summary>
        /// 알파 팽창을 읽기 가능한 텍스처에 적용한다(에디터 임포터의 alphaIsTransparency 대체).
        /// 알파 채널이 없는 포맷(RGB24 등)은 흰 테두리가 생길 수 없으므로 건너뛴다.
        /// </summary>
        /// <returns>채운 텍셀 수(0이면 아무것도 바꾸지 않았다)</returns>
        public static int DilateAlpha(Texture2D readableTexture)
        {
            if (readableTexture == null) return 0;
            var f = readableTexture.format;
            if (f != TextureFormat.RGBA32 && f != TextureFormat.ARGB32) return 0;
            var px = readableTexture.GetPixels32();
            int n = AlphaDilation.Dilate(px, readableTexture.width, readableTexture.height);
            if (n > 0)
            {
                readableTexture.SetPixels32(px);
                // GPU 사본까지 갱신 — 뒤이은 Graphics.Blit 축소가 GPU 텍스처를 읽는다.
                readableTexture.Apply(false);
            }
            return n;
        }

        /// <summary>긴 변이 maxSize가 되도록 비율을 지켜 GPU Blit으로 축소한 새 RGBA32 텍스처(밉 있음). 원본은 파괴하지 않는다(호출자 몫).</summary>
        static Texture2D Downscale(Texture2D src, int maxSize)
        {
            float k = Mathf.Min((float)maxSize / src.width, (float)maxSize / src.height);
            int w = Mathf.Max(1, Mathf.RoundToInt(src.width * k)), h = Mathf.Max(1, Mathf.RoundToInt(src.height * k));
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            try
            {
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                var dst = new Texture2D(w, h, TextureFormat.RGBA32, true);
                dst.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                return dst;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        /// <summary>VRAM 추정(밉맵 포함 ×4/3). 진단 표시용.</summary>
        public static long EstimateBytes(Texture2D t)
        {
            long bpp = t.format == TextureFormat.DXT5 ? 1 : 4;   // DXT5 = 1 byte/px
            return t.width * (long)t.height * bpp * 4 / 3;
        }
    }
}

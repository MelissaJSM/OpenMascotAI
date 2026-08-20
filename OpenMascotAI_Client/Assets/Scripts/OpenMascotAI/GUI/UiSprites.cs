using UnityEngine;

namespace OpenMascotAI.GUI
{
    /// <summary>절차 생성 UI 스프라이트 캐시. 부팅 시 1회 생성, 9-slice(border) 지원.
    /// 프로퍼티는 항상 유효한 스프라이트를 반환한다(생성에 실패 경로 없음) —
    /// 소비자 측 null 가드는 방어적 관례일 뿐 실제 null 경로는 없다.</summary>
    public static class UiSprites
    {
        static Sprite _window, _control, _circle, _shadow;

        public static Sprite RoundedWindow  => _window  ??= MakeRounded((int)Layout.UiTheme.WindowCornerRadius);
        public static Sprite RoundedControl => _control ??= MakeRounded((int)Layout.UiTheme.ControlCornerRadius);
        public static Sprite Circle         => _circle  ??= MakeCircle(24);
        public static Sprite Shadow         => _shadow  ??= MakeShadow(32, 12);

        /// <summary>흰색 라운드 사각형 (radius px 코너, 9-slice). 색은 Image.color로 입힌다.</summary>
        static Sprite MakeRounded(int radius)
        {
            int size = radius * 2 + 4; // 중앙 2px 스트레치 영역
            var tex = NewTex(size, size);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, RoundedAlpha(x, y, size, size, radius)));
            tex.Apply();
            var border = Vector4.one * (radius + 1);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, border);
        }

        /// <summary>모서리 반경 기반 커버리지 알파 (1px 안티에일리어싱).</summary>
        static float RoundedAlpha(int x, int y, int w, int h, int radius)
        {
            float cx = Mathf.Clamp(x + 0.5f, radius, w - radius);
            float cy = Mathf.Clamp(y + 0.5f, radius, h - radius);
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
            return Mathf.Clamp01(radius - d + 0.5f);
        }

        static Sprite MakeCircle(int size)
        {
            var tex = NewTex(size, size);
            float r = size / 2f - 0.5f;
            var c = new Vector2(size / 2f, size / 2f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f)));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        /// <summary>부드러운 그림자: 중심 불투명 코어 + falloff px 가장자리 감쇠 (9-slice).</summary>
        static Sprite MakeShadow(int size, int falloff)
        {
            var tex = NewTex(size, size);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Min(x + 0.5f, size - x - 0.5f);
                float dy = Mathf.Min(y + 0.5f, size - y - 0.5f);
                float t = Mathf.Clamp01(Mathf.Min(dx, dy) / falloff);
                float a = t * t * (3f - 2f * t); // SmoothStep 감쇠
                tex.SetPixel(x, y, new Color(0f, 0f, 0f, a));
            }
            tex.Apply();
            var border = Vector4.one * (falloff + 2);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, border);
        }

        static Texture2D NewTex(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
        }
    }
}

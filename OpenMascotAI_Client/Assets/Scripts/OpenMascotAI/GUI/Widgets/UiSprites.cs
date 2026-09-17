// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/UiSprites.cs
// 런타임 UI가 쓰는 절차 생성 스프라이트(라운드 사각형·타이틀바·원·그림자·삼각형)의 지연 생성 캐시.
// ContextMenu·ThinkBalloonView·WindowAnimator 등 코드로 UI를 조립하는 곳이 프로퍼티로 가져다 쓴다.
// 텍스처는 HideAndDontSave라 씬에 구울 수 없다(감정 카드가 씬 베이크 예외인 이유).
// EN: Lazily generated, cached UI sprites (rounded rects, circle, shadow, triangle) for code-built UI.
//     Textures are HideAndDontSave, so consumers such as ContextMenu and ThinkBalloonView build at runtime.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>절차 생성 UI 스프라이트 캐시. 부팅 시 1회 생성, 9-slice(border) 지원.
    /// 프로퍼티는 항상 유효한 스프라이트를 반환한다(생성에 실패 경로 없음) —
    /// 소비자 측 null 가드는 방어적 관례일 뿐 실제 null 경로는 없다.</summary>
    public static class UiSprites
    {
        static Sprite _window, _titleBar, _control, _circle, _shadow, _triangle;   // 프로퍼티별 1회 생성 캐시

        /// <summary>창·카드용 라운드 사각형(WindowCornerRadius, 9-slice).</summary>
        public static Sprite RoundedWindow  => _window  ??= MakeRounded((int)Layout.UiTheme.WindowCornerRadius);
        /// <summary>타이틀바 전용 — 위 코너만 라운드, 아래는 직각. 하단 구분선과 만나는
        /// 좌우 아래 라운드가 어색하다는 실측 피드백(2026-08-31)으로 분리.</summary>
        public static Sprite RoundedTitleBar => _titleBar ??= MakeRounded((int)Layout.UiTheme.WindowCornerRadius, topOnly: true);
        /// <summary>버튼·메뉴 항목 등 컨트롤용 라운드 사각형(ControlCornerRadius, 9-slice).</summary>
        public static Sprite RoundedControl => _control ??= MakeRounded((int)Layout.UiTheme.ControlCornerRadius);
        /// <summary>24px 안티에일리어싱 원 — 체크 점·상태 점 등. 늘리면 흐려지므로 작은 용도 전용.</summary>
        public static Sprite Circle         => _circle  ??= MakeCircle(24);
        /// <summary>부드러운 그림자(32px, 12px 감쇠, 9-slice). 카드 뒤에 offset을 키워 깐다.</summary>
        public static Sprite Shadow         => _shadow  ??= MakeShadow(32, 12);

        /// <summary>감정 카드 꼬리 — 위를 향하는 이등변삼각형. 실제 사용 크기(18×8)의 2배로 구워
        /// 늘렸을 때 빗변 안티에일리어싱이 유지되게 한다. 색은 Image.color로 입힌다.</summary>
        public static Sprite Triangle => _triangle ??= MakeTriangle(36, 16);

        /// <summary>흰색 라운드 사각형 (radius px 코너, 9-slice). 색은 Image.color로 입힌다.
        /// <paramref name="topOnly"/>면 아래쪽 반을 꽉 채워 위 코너만 라운드(타이틀바용).</summary>
        static Sprite MakeRounded(int radius, bool topOnly = false)
        {
            int size = radius * 2 + 4; // 중앙 2px 스트레치 영역
            var tex = NewTex(size, size);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // 텍스처 y=0이 아래쪽 — topOnly면 아래 반(y < size/2)은 직각으로 채운다.
                float a = topOnly && y < size / 2 ? 1f : RoundedAlpha(x, y, size, size, radius);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            var border = topOnly
                ? new Vector4(radius + 1, 2f, radius + 1, radius + 1)   // (좌, 하, 우, 상)
                : Vector4.one * (radius + 1);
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

        /// <summary>size×size 흰 원. 중심 거리 기반 1px 커버리지 안티에일리어싱, 9-slice 아님.</summary>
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

        /// <summary>위를 향하는 이등변삼각형 (밑변 = 텍스처 폭, 꼭짓점 = 상단 중앙).
        /// 두 빗변·밑변까지의 부호 거리 중 최솟값으로 1px 커버리지 안티에일리어싱 — RoundedAlpha와 같은 결.
        /// 9-slice가 아니다(삼각형은 늘려도 모양이 유지된다).</summary>
        static Sprite MakeTriangle(int w, int h)
        {
            var tex = NewTex(w, h);
            float half = w * 0.5f;
            // 왼쪽 빗변:  h·px - half·py + h·half = 0  (안쪽이 양수)
            // 오른쪽 빗변: -h·px - half·py + h·half = 0
            float inv = 1f / Mathf.Sqrt(h * (float)h + half * half);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = x + 0.5f - half, py = y + 0.5f;
                float dLeft  = ( h * px - half * py + h * half) * inv;
                float dRight = (-h * px - half * py + h * half) * inv;
                float d = Mathf.Min(Mathf.Min(dLeft, dRight), py);   // 밑변도 포함
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(d + 0.5f)));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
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

        /// <summary>RGBA32·밉맵 없음·Clamp·Bilinear·HideAndDontSave 텍스처. 씬에 저장되지 않고 도메인 리로드 때 함께 사라진다.</summary>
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

using NUnit.Framework;
using OpenMascotAI.Layout;
using UnityEngine;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>
    /// 창 배율(보고서 C15)의 "배율 1 전제" 계산 — 설정·로그·매핑 창 루트에 배율 s를 곱하면 화면에 그려지는 크기는 로컬 크기 × s다.
    /// 그립 드래그(화면 px → 로컬), 저장 크기 클램프(저장은 배율 1 기준 로컬 단위, 화면 상한만 ÷ s), 좌상단 고정, 화면 안 클램프, 등장 팝 스케일,
    /// 화면에 안 들어가는 배율의 상한. 배율 1에서는 전부 예전 계산(WindowResizeMath·DraggableWindow)과 같아야 한다(기존 사용자 변화 없음).
    /// </summary>
    public class WindowScaleRuleTests
    {
        static readonly Vector2 FullHd = new Vector2(1920f, 1080f);
        const float Margin = WindowResizeMath.ScreenEdgeMargin;

        static void Near(Vector2 expected, Vector2 actual, string because = null)
        {
            Assert.AreEqual(expected.x, actual.x, 0.01f, because);
            Assert.AreEqual(expected.y, actual.y, 0.01f, because);
        }

        // ── 화면에 들어가는 배율 ──────────────────────────────────────────

        [Test]
        public void Fit_KeepsTheRequestWhenTheMinimumWindowFits()
        {
            Assert.AreEqual(1.5f, WindowScaleRule.Fit(1.5f, new Vector2(720f, 450f), FullHd, Margin), 1e-4f);
            Assert.AreEqual(1.25f, WindowScaleRule.Fit(1.25f, new Vector2(720f, 450f), FullHd, Margin), 1e-4f);
            Assert.AreEqual(1f, WindowScaleRule.Fit(1f, new Vector2(720f, 450f), FullHd, Margin), 1e-4f);
        }

        /// <summary>작은 화면(1024×600)에서 150%면 최소 크기 창도 화면을 넘는다 — 들어가는 만큼만 키운다.</summary>
        [Test]
        public void Fit_CapsTheScaleSoTheMinimumWindowStaysOnScreen()
        {
            float s = WindowScaleRule.Fit(1.5f, new Vector2(720f, 450f), new Vector2(1024f, 600f), Margin);
            Assert.AreEqual((600f - Margin) / 450f, s, 1e-4f);
            Assert.Less(s, 1.5f);
        }

        /// <summary>배율 1 아래로는 줄이지 않는다 — 100%의 동작(최소 크기가 화면보다 크면 넘친다)은 예전 그대로.</summary>
        [Test]
        public void Fit_NeverGoesBelowOne_AndBadInputIsOne()
        {
            Assert.AreEqual(1f, WindowScaleRule.Fit(1.5f, new Vector2(720f, 450f), new Vector2(640f, 400f), Margin));
            Assert.AreEqual(1f, WindowScaleRule.Fit(float.NaN, new Vector2(720f, 450f), FullHd, Margin));
            Assert.AreEqual(1f, WindowScaleRule.Fit(0f, new Vector2(720f, 450f), FullHd, Margin));
            Assert.AreEqual(1f, WindowScaleRule.Fit(-2f, new Vector2(720f, 450f), FullHd, Margin));
        }

        // ── 크기 ─────────────────────────────────────────────────────────

        [Test]
        public void ClampLocalSize_AtOne_IsTheOldClamp()
        {
            foreach (var size in new[] { new Vector2(800f, 600f), new Vector2(5000f, 5000f), new Vector2(10f, 10f), new Vector2(float.NaN, 300f) })
                Near(WindowResizeMath.Clamp(size, new Vector2(720f, 450f), FullHd, Margin),
                     WindowScaleRule.ClampLocalSize(size, new Vector2(720f, 450f), FullHd, Margin, 1f), size.ToString());
        }

        /// <summary>저장 크기(배율 1 기준 로컬)는 그대로 두고, 화면 상한만 배율로 나눈다 — 150%에서 1400×900 창은 화면을 넘으므로 로컬 1253×693으로.</summary>
        [Test]
        public void ClampLocalSize_DividesTheScreenLimitByTheScale()
        {
            var c = WindowScaleRule.ClampLocalSize(new Vector2(1400f, 900f), new Vector2(720f, 450f), FullHd, Margin, 1.5f);
            Near(new Vector2((1920f - Margin) / 1.5f, (1080f - Margin) / 1.5f), c);
            Near(new Vector2(800f, 500f), WindowScaleRule.ClampLocalSize(new Vector2(800f, 500f), new Vector2(720f, 450f), FullHd, Margin, 1.5f), "들어가면 그대로");
            Near(new Vector2(720f, 450f), WindowScaleRule.ClampLocalSize(new Vector2(100f, 100f), new Vector2(720f, 450f), FullHd, Margin, 1.5f), "하한은 로컬 최소 크기");
        }

        // ── 그립 드래그 ───────────────────────────────────────────────────

        /// <summary>포인터가 화면에서 30px 움직이면 150% 창의 로컬 크기는 20만큼 바뀐다 — 그립이 손가락을 따라간다.</summary>
        [Test]
        public void LocalDelta_DividesByTheScale()
        {
            Near(new Vector2(20f, -10f), WindowScaleRule.LocalDelta(new Vector2(30f, -15f), 1.5f));
            Near(new Vector2(30f, -15f), WindowScaleRule.LocalDelta(new Vector2(30f, -15f), 1f));
            Near(new Vector2(30f, -15f), WindowScaleRule.LocalDelta(new Vector2(30f, -15f), 0f), "배율 0·NaN은 1로");
            Near(new Vector2(30f, -15f), WindowScaleRule.LocalDelta(new Vector2(30f, -15f), float.NaN));
        }

        /// <summary>좌상단 고정 — position(화면 px)은 로컬 크기 변화 × 배율만큼 옮긴다. 배율 1이면 WindowResizeMath와 같다.</summary>
        [Test]
        public void PositionForFixedTopLeft_ScalesTheShift()
        {
            var start = new Vector2(1000f, 800f);
            var from = new Vector2(800f, 500f);
            var to = new Vector2(900f, 600f);
            Near(WindowResizeMath.PositionForFixedTopLeft(start, new Vector2(1f, 1f), from, to),
                 WindowScaleRule.PositionForFixedTopLeft(start, new Vector2(1f, 1f), from, to, 1f), "배율 1 = 예전 계산");
            Near(new Vector2(1150f, 800f), WindowScaleRule.PositionForFixedTopLeft(start, new Vector2(1f, 1f), from, to, 1.5f), "pivot(1,1): 오른쪽 변이 늘어난 폭 × 1.5만큼");
            Near(new Vector2(1075f, 725f), WindowScaleRule.PositionForFixedTopLeft(start, new Vector2(0.5f, 0.5f), from, to, 1.5f));
            Near(start, WindowScaleRule.PositionForFixedTopLeft(start, new Vector2(0f, 1f), from, to, 1.5f), "pivot이 좌상단이면 움직이지 않는다");
        }

        // ── 화면 안 클램프 ────────────────────────────────────────────────

        /// <summary>pivot(1,1) 창: 로컬 800×500 × 1.5 = 화면 1200×750 — 오른쪽 위 모서리가 화면 안이고 왼쪽 아래도 화면 안이어야 한다.</summary>
        [Test]
        public void ClampPivotToScreen_UsesTheScaledRect()
        {
            var size = new Vector2(800f, 500f);
            var pivot = new Vector2(1f, 1f);
            Near(new Vector2(1920f, 1080f), WindowScaleRule.ClampPivotToScreen(new Vector2(2500f, 1500f), size, pivot, 1.5f, FullHd), "오른쪽 위 밖 → 화면 모서리");
            Near(new Vector2(1200f, 750f), WindowScaleRule.ClampPivotToScreen(new Vector2(100f, 100f), size, pivot, 1.5f, FullHd), "왼쪽 아래 밖 → 1200×750만큼 안으로");
            Near(new Vector2(800f, 500f), WindowScaleRule.ClampPivotToScreen(new Vector2(100f, 100f), size, pivot, 1f, FullHd), "배율 1 = 예전 계산");
            Near(new Vector2(1500f, 900f), WindowScaleRule.ClampPivotToScreen(new Vector2(1500f, 900f), size, pivot, 1.5f, FullHd), "안이면 그대로");
        }

        /// <summary>화면이 창보다 작으면 왼쪽 아래(min)가 이긴다 — DraggableWindow의 예전 규칙.</summary>
        [Test]
        public void ClampPivotToScreen_MinWinsWhenTheWindowIsLargerThanTheScreen()
        {
            var c = WindowScaleRule.ClampPivotToScreen(new Vector2(0f, 0f), new Vector2(1600f, 900f), new Vector2(1f, 1f), 1.5f, FullHd);
            Near(new Vector2(2400f, 1350f), c);
        }

        // ── 나란히 놓기(매핑 창 첫 열기) ───────────────────────────────────

        /// <summary>
        /// 매핑 창을 처음 열 때 설정창 오른쪽 옆에 붙인다(둘 다 중앙 피벗) — 중심 사이 거리는 화면에 그려지는 반폭(로컬 폭 × 배율 ÷ 2)의 합 + 간격.
        /// 배율 1이면 예전 식(설정 폭/2 + 매핑 폭/2 + 12)과 같고, 150%에서는 1.5배 떨어져야 겹치지 않는다.
        /// </summary>
        [Test]
        public void SideBySideOffset_UsesTheScaledWidths()
        {
            Assert.AreEqual(800f * 0.5f + 640f * 0.5f + 12f, WindowScaleRule.SideBySideOffset(800f, 1f, 640f, 1f, 12f), 1e-3f);
            Assert.AreEqual(800f * 1.5f * 0.5f + 640f * 1.5f * 0.5f + 12f, WindowScaleRule.SideBySideOffset(800f, 1.5f, 640f, 1.5f, 12f), 1e-3f);
            Assert.AreEqual(800f * 1.25f * 0.5f + 640f * 1.5f * 0.5f + 12f, WindowScaleRule.SideBySideOffset(800f, 1.25f, 640f, 1.5f, 12f), 1e-3f, "창마다 화면에 맞춘 배율이 다를 수 있다");
            Assert.AreEqual(800f * 0.5f + 640f * 0.5f + 12f, WindowScaleRule.SideBySideOffset(800f, 0f, 640f, float.NaN, 12f), 1e-3f, "잘못된 배율은 1");
        }

        // ── 창 안 이미지 해상도(가이드 탭) ─────────────────────────────────

        /// <summary>
        /// 설정창 가이드 탭은 받은 이미지를 화면에 그려지는 크기(표시 높이 × 캔버스 배율)로 줄여 남긴다 — 창 배율을 빼면 150%에서 260px 텍스처를
        /// 390px로 늘려 그려 흐려진다. 창 안 내용의 배율은 캔버스 배율 × 창 배율.
        /// </summary>
        [Test]
        public void ContentScale_MultipliesCanvasAndWindowScale()
        {
            Assert.AreEqual(1.5f, WindowScaleRule.ContentScale(1f, 1.5f), 1e-6f);
            Assert.AreEqual(2.5f, WindowScaleRule.ContentScale(2f, 1.25f), 1e-6f);
            Assert.AreEqual(1f, WindowScaleRule.ContentScale(1f, 1f), 1e-6f, "배율 1 = 예전 값(캔버스 배율만)");
            Assert.AreEqual(1f, WindowScaleRule.ContentScale(float.NaN, 0f), 1e-6f, "잘못된 값은 각각 1");
            Assert.AreEqual(390, ImageFit.DisplayPixels(260f, WindowScaleRule.ContentScale(1f, 1.5f)), "가이드 이미지 표시 높이 260 → 150%면 390px로 받아 둔다");
        }

        // ── 등장 애니메이션 ───────────────────────────────────────────────

        /// <summary>팝 스케일(0.96→1)은 창 배율에 곱한다 — 덮어쓰면 열 때마다 100%로 튀었다가 배율로 돌아간다.</summary>
        [Test]
        public void PopScale_MultipliesTheBaseScale()
        {
            Assert.AreEqual(0.96f * 1.5f, WindowScaleRule.PopScale(0f, 0.96f, 1.5f), 1e-5f);
            Assert.AreEqual(1.5f, WindowScaleRule.PopScale(1f, 0.96f, 1.5f), 1e-5f);
            Assert.AreEqual(Mathf.Lerp(0.96f, 1f, 0.4f), WindowScaleRule.PopScale(0.4f, 0.96f, 1f), 1e-6f, "배율 1 = 예전 값");
            Assert.AreEqual(1f, WindowScaleRule.PopScale(1f, 0.96f, 0f), 1e-6f, "배율이 이상하면 1로");
        }
    }
}

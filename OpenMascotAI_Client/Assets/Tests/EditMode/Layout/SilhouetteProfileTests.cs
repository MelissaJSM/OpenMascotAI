using NUnit.Framework;
using OpenMascotAI.Layout;
using UnityEngine;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>실루엣 프로필 — 높이 구간별 가로 범위. 위성 UI가 "그 높이의 실루엣" 옆에 붙는 근거.</summary>
    public class SilhouetteProfileTests
    {
        /// <summary>축에 나란한 사각형을 삼각형 두 개로 넣는다.</summary>
        static void AddBox(SilhouetteProfile p, float xMin, float yMin, float xMax, float yMax)
        {
            var a = new Vector2(xMin, yMin); var b = new Vector2(xMax, yMin);
            var c = new Vector2(xMax, yMax); var d = new Vector2(xMin, yMax);
            p.AddTriangle(a, b, c);
            p.AddTriangle(a, c, d);
        }

        /// <summary>넓은 몸통(y 0~8, x ±5) 위에 좁은 머리(y 8~10, x ±1).</summary>
        static SilhouetteProfile HeadOnBody()
        {
            var p = new SilhouetteProfile(0f, 10f, 100);
            AddBox(p, -5f, 0f, 5f, 8f);
            AddBox(p, -1f, 8f, 1f, 10f);
            return p;
        }

        [Test]
        public void NewProfile_IsEmpty_AndHasNoExtent()
        {
            var p = new SilhouetteProfile(0f, 10f, 100);
            Assert.That(p.IsEmpty, Is.True);
            Assert.That(p.TryExtent(0f, 10f, out _, out _), Is.False);
        }

        [Test]
        public void AddTriangle_MakesProfileNonEmpty()
        {
            var p = new SilhouetteProfile(0f, 10f, 100);
            p.AddTriangle(new Vector2(0f, 0f), new Vector2(4f, 0f), new Vector2(0f, 4f));
            Assert.That(p.IsEmpty, Is.False);
        }

        [Test]
        public void Extent_AtHeadHeight_IsHeadWidth_NotBodyWidth()
        {
            var p = HeadOnBody();
            Assert.That(p.TryExtent(8.5f, 9.5f, out float xMin, out float xMax), Is.True);
            Assert.That(xMin, Is.EqualTo(-1f).Within(0.01f));
            Assert.That(xMax, Is.EqualTo(1f).Within(0.01f));
        }

        [Test]
        public void Extent_BandReachingIntoBody_IsBodyWidth()
        {
            var p = HeadOnBody();
            Assert.That(p.TryExtent(7f, 9.5f, out float xMin, out float xMax), Is.True);
            Assert.That(xMin, Is.EqualTo(-5f).Within(0.01f));
            Assert.That(xMax, Is.EqualTo(5f).Within(0.01f));
        }

        [Test]
        public void Extent_OfSlopedTriangle_FollowsTheSlope()
        {
            // 직각삼각형 (0,0)-(10,0)-(0,10): 높이 y에서 x 범위는 [0, 10-y].
            var p = new SilhouetteProfile(0f, 10f, 100);
            p.AddTriangle(new Vector2(0f, 0f), new Vector2(10f, 0f), new Vector2(0f, 10f));

            Assert.That(p.TryExtent(8f, 9f, out float xMin, out float xMax), Is.True);
            Assert.That(xMin, Is.EqualTo(0f).Within(0.01f));
            Assert.That(xMax, Is.EqualTo(2f).Within(0.15f), "구간 아래쪽 끝(y=8)의 폭 2 — 행 하나만큼의 오차 허용");

            Assert.That(p.TryExtent(0f, 1f, out _, out xMax), Is.True);
            Assert.That(xMax, Is.EqualTo(10f).Within(0.01f));
        }

        [Test]
        public void Extent_BandAboveOrBelowTheProfile_IsFalse()
        {
            var p = HeadOnBody();
            Assert.That(p.TryExtent(10.5f, 12f, out _, out _), Is.False, "프로필 위");
            Assert.That(p.TryExtent(-3f, -0.5f, out _, out _), Is.False, "프로필 아래");
        }

        [Test]
        public void Extent_BandPartlyAboveTheProfile_UsesTheCoveredPart()
        {
            var p = HeadOnBody();
            Assert.That(p.TryExtent(9f, 30f, out float xMin, out float xMax), Is.True);
            Assert.That(xMin, Is.EqualTo(-1f).Within(0.01f));
            Assert.That(xMax, Is.EqualTo(1f).Within(0.01f));
        }

        [Test]
        public void Extent_RowsWithNothingInThem_AreSkipped()
        {
            // 두 덩어리 사이(y 4~6)는 비어 있다.
            var p = new SilhouetteProfile(0f, 10f, 100);
            AddBox(p, -2f, 0f, 2f, 3.5f);
            AddBox(p, -1f, 6.5f, 1f, 10f);
            Assert.That(p.TryExtent(4.5f, 5.5f, out _, out _), Is.False);
        }

        [Test]
        public void Extent_ReversedBand_IsTreatedAsTheSameBand()
        {
            var p = HeadOnBody();
            Assert.That(p.TryExtent(9.5f, 8.5f, out float xMin, out float xMax), Is.True);
            Assert.That(xMin, Is.EqualTo(-1f).Within(0.01f));
            Assert.That(xMax, Is.EqualTo(1f).Within(0.01f));
        }

        [Test]
        public void Geometry_OutsideTheRange_IsClippedAway()
        {
            // 범위 [0,10] 밖(y 10~14)으로 솟은 넓은 판은 무시하고, 범위 안쪽 부분만 남는다.
            var p = new SilhouetteProfile(0f, 10f, 100);
            AddBox(p, -1f, 9f, 1f, 9.8f);
            AddBox(p, -8f, 10.5f, 8f, 14f);
            Assert.That(p.TryExtent(9f, 10f, out float xMin, out float xMax), Is.True);
            Assert.That(xMin, Is.EqualTo(-1f).Within(0.01f));
            Assert.That(xMax, Is.EqualTo(1f).Within(0.01f));
        }

        [Test]
        public void HorizontalSegment_CountsInItsRow()
        {
            var p = new SilhouetteProfile(0f, 10f, 100);
            p.AddSegment(new Vector2(-3f, 5.02f), new Vector2(4f, 5.02f));
            Assert.That(p.TryExtent(5f, 5.04f, out float xMin, out float xMax), Is.True);
            Assert.That(xMin, Is.EqualTo(-3f).Within(0.01f));
            Assert.That(xMax, Is.EqualTo(4f).Within(0.01f));
        }

        /// <summary>월드 → 프로필 행렬이 Unity 카메라의 실제 투영(WorldToScreenPoint)과 같은 답을 내는지 — 깊이가 다른 점(원근)까지.</summary>
        [Test]
        public void WorldToProfile_AgreesWithTheCameraProjection()
        {
            var go = new GameObject("silhouette-test-camera");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.transform.position = new Vector3(0.3f, -0.2f, -6.5488f);
                cam.fieldOfView = 20f; cam.nearClipPlane = 0.01f; cam.farClipPlane = 100f;
                Assume.That(cam.pixelWidth, Is.GreaterThan(0));
                Assume.That(cam.pixelHeight, Is.GreaterThan(0));

                var root = new Vector3(1.1f, -0.9f, 0f);
                const float unit = 0.75f;   // 루트 로컬 1단위 = 월드 0.75(캐릭터 배율)
                Vector2 origin = cam.WorldToScreenPoint(root);
                float scale = cam.WorldToScreenPoint(root + cam.transform.right * unit).x - origin.x;
                Assume.That(scale, Is.GreaterThan(1f));

                var m = SilhouetteProfile.WorldToProfile(cam.projectionMatrix * cam.worldToCameraMatrix,
                    cam.pixelWidth, cam.pixelHeight, origin, scale);

                Vector2 atRoot = m.MultiplyPoint(root);
                Assert.That(atRoot.x, Is.EqualTo(0f).Within(1e-3f));
                Assert.That(atRoot.y, Is.EqualTo(0f).Within(1e-3f));
                Vector2 oneUnitRight = m.MultiplyPoint(root + Vector3.right * unit);
                Assert.That(oneUnitRight.x, Is.EqualTo(1f).Within(1e-3f));

                var points = new[]
                {
                    root + new Vector3(0.4f, 1.2f, 0f),
                    root + new Vector3(-0.5f, 0.3f, 0.25f),    // 카메라에서 더 먼 점
                    root + new Vector3(0.2f, 1.5f, -0.3f),     // 더 가까운 점
                    new Vector3(-1.4f, 0.8f, 0.1f),
                };
                foreach (var p in points)
                {
                    Vector2 expected = ((Vector2)cam.WorldToScreenPoint(p) - origin) / scale;
                    Vector2 actual = m.MultiplyPoint(p);
                    Assert.That(actual.x, Is.EqualTo(expected.x).Within(2e-3f), "x at " + p);
                    Assert.That(actual.y, Is.EqualTo(expected.y).Within(2e-3f), "y at " + p);
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void DegenerateRange_DoesNotThrow()
        {
            var p = new SilhouetteProfile(5f, 5f, 0);
            Assert.DoesNotThrow(() => p.AddTriangle(new Vector2(0f, 5f), new Vector2(1f, 5f), new Vector2(0f, 5f)));
            Assert.DoesNotThrow(() => p.TryExtent(0f, 10f, out _, out _));
        }
    }
}

using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    public class CameraRigTests
    {
        [Test]
        public void Constants_AreMeterScale()
        {
            Assert.AreEqual(6.5488f, CameraRig.Distance);
            Assert.AreEqual(0.01f, CameraRig.NearClip);
            Assert.AreEqual(100f, CameraRig.FarClip);
            Assert.AreEqual(20f, CameraRig.FieldOfView);
            Assert.AreEqual(2000f, CameraRig.LegacyDistance);
            Assert.AreEqual(60f, CameraRig.LegacyFieldOfView);
        }

        [Test]
        public void LegacyPositionScale_IsVisibleHeightRatio()
        {
            // 구 세계(z=-2000·FOV 60, 루트 스케일 1000) → 새 세계(z=-6.5488·FOV 20, 스케일 1): z=0 평면 위 저장 위치 배율은 가시 높이 비 = 1/1000(카메라 거리 비가 아니다)
            Assert.AreEqual(0.001f, CameraRig.LegacyPositionScale, 1e-9f);
            Assert.AreEqual(CameraRig.VisibleWorldHeight(CameraRig.Distance, CameraRig.FieldOfView) / CameraRig.VisibleWorldHeight(CameraRig.LegacyDistance, CameraRig.LegacyFieldOfView), CameraRig.LegacyPositionScale, 1e-6f);
        }

        [Test]
        public void VisibleWorldHeight_MatchesPerspectiveFormula()
        {
            // 화면 높이 = 2·d·tan(fov/2): d=6.5488, fov=20 → 2.3094(구 d=2·fov 60과 동일 — 2D 픽셀 불변)
            Assert.AreEqual(2.3094f, CameraRig.VisibleWorldHeight(CameraRig.Distance, CameraRig.FieldOfView), 1e-3f);
            // 구 세계와 픽셀 대비 비율이 같다: 2309.4 / 1000 = 2.3094
            Assert.AreEqual(CameraRig.VisibleWorldHeight(2000f, 60f) * CameraRig.LegacyPositionScale,
                            CameraRig.VisibleWorldHeight(CameraRig.Distance, CameraRig.FieldOfView), 1e-4f);
        }
    }
}

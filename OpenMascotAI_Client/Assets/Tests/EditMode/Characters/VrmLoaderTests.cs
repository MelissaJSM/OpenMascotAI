using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using ProjectLucia.Characters.Vrm;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectLucia.Characters.Tests
{
    public class VrmLoaderTests
    {
        string _runtime; GameObject _parent; LoadedCharacter _loaded;

        [SetUp]
        public void SetUp()
        {
            RadDollPack.RequireOrIgnore();
            _runtime = Path.Combine(Path.GetTempPath(), "lucia-vrmload-" + System.Guid.NewGuid().ToString("N"));
            var dir = Path.Combine(_runtime, "RadDoll"); Directory.CreateDirectory(dir);
            File.Copy(RadDollPack.Path, Path.Combine(dir, "RadDollV3_VRM.vrm"));
            _parent = new GameObject("Live2D Character");
        }

        [TearDown]
        public void TearDown()
        {
            _loaded?.Dispose();
            VrmSceneLight.RestoreAmbient();
            if (_parent != null) Object.DestroyImmediate(_parent);
            if (Directory.Exists(_runtime)) Directory.Delete(_runtime, true);
        }

        [UnityTest]
        public IEnumerator RadDoll_Loads_WithExpressionsCollidersLight_AndDisposes()
        {
            var lib = new CharacterLibrary(_runtime, LuciaPack.PackRoot);
            var entry = lib.Get("RadDoll");
            Assert.IsNotNull(entry);
            Assert.AreEqual(CharacterKind.Vrm, entry.Manifest.Kind);
            var ctx = new LoaderContext { Parent = _parent.transform, AudioInput = null, LookTarget = null, LookCenter = null, SortingOrder = 22 };

            LoadedCharacter c = null; string err = "";
            yield return VrmCharacterLoader.LoadAsync(entry, ctx, (r, e) => { c = r; err = e; }, immediate: true);
            Assert.IsNotNull(c, err);
            _loaded = c;
            foreach (var d in c.Diagnostics) TestContext.Out.WriteLine("[diag] " + d);   // 정면 판정·표정/본 수를 결과 XML에 남긴다

            Assert.AreEqual(CharacterKind.Vrm, c.Kind);
            Assert.IsNotNull(c.Root); Assert.IsNotNull(c.Vrm); Assert.IsNotNull(c.VrmDriver); Assert.IsNotNull(c.TiltPivot);
            Assert.AreSame(_parent.transform, c.Root.transform.parent);
            Assert.AreEqual(1f, c.BaseScale);
            Assert.Greater(c.PlacementOffsetLocal.y, 0.55f);   // RadDoll 렌더러 바운즈 키 1.27m(귀·머리카락 포함, 실측 2026-08-18) → 중심 0.64 — 머리 본 추정(0.58)보다 커야 한다
            Assert.IsTrue(c.Diagnostics.Any(d => d.Contains("키 1.")), "렌더러 바운즈 키가 1.x m여야 한다");
            Assert.AreEqual(c.PlacementPoint(c.Root.transform.position).y, c.Root.transform.position.y + c.PlacementOffsetLocal.y, 1e-4f);
            Assert.AreEqual(Vector3.one, c.Root.transform.localScale);
            Assert.AreEqual(UniVRM10.Vrm10Instance.UpdateTypes.None, c.Vrm.UpdateType);
            Assert.GreaterOrEqual(c.Vrm.Runtime.Expression.ExpressionKeys.Count, 17);
            Assert.IsTrue(c.Vrm.Runtime.Expression.ExpressionKeys.Any(k => k.Name == "happy"));
            // 정면 판정: 로드 후 모델이 카메라(-Z) 쪽을 본다 = 오른팔이 왼팔보다 -X 쪽(캐릭터가 -Z를 보면 오른손은 -X)
            var l = c.Vrm.Humanoid.GetBoneTransform(HumanBodyBones.LeftUpperArm).position.x;
            var r = c.Vrm.Humanoid.GetBoneTransform(HumanBodyBones.RightUpperArm).position.x;
            Assert.Less(r, l, "모델이 -Z(카메라)를 향해야 한다");
            // 콜라이더 6그룹
            var zones = c.Root.GetComponentsInChildren<VrmHitZone>(true);
            CollectionAssert.AreEquivalent(VrmBoneGroups.All, zones.Select(z => z.Group).Distinct());
            // 조명
            Assert.IsNotNull(c.Light); Assert.AreEqual(LightType.Directional, c.Light.GetComponent<Light>().type);
            Assert.IsTrue(c.Diagnostics.Any(d => d.Contains("VRM")));
            // 모션 세트: 로드 직후 구성(매니페스트 .vrma + 기본 세트) + "VRMA 폴더 N·기본 idle N·기본 touch N" 진단
            Assert.IsNotNull(c.VrmMotions);
            Assert.IsTrue(c.Diagnostics.Any(d => d.Contains("VRMA")));
            // 회전: 기본 0/0(설정 기본값), SetYaw/SetTilt는 즉시 틸트 피벗에 적용
            Assert.AreEqual(Quaternion.identity.eulerAngles, c.TiltPivot.localRotation.eulerAngles);
            c.VrmDriver.SetYaw(30f); c.VrmDriver.SetTilt(10f);
            Assert.AreEqual(30f, c.TiltPivot.localRotation.eulerAngles.y, 0.01f);
            Assert.AreEqual(350f, c.TiltPivot.localRotation.eulerAngles.x, 0.01f);   // -10° 피치 → 350
            // 회귀(2026-08-18 최종 리뷰): 모션 레이어 0개로 여러 프레임 돌려도 곱셈 회전(호흡·조준)이 누적되지 않아야 한다.
            for (int i = 0; i < 300; i++) c.VrmDriver.SimulateFrameForTest(1f / 60f);
            var chest = c.Vrm.Runtime.ControlRig.GetBoneTransform(HumanBodyBones.UpperChest) ?? c.Vrm.Runtime.ControlRig.GetBoneTransform(HumanBodyBones.Chest);
            var headB = c.Vrm.Runtime.ControlRig.GetBoneTransform(HumanBodyBones.Head);
            TestContext.Out.WriteLine("[regress] chest=" + Quaternion.Angle(Quaternion.identity, chest.localRotation).ToString("F2") + "° head=" + Quaternion.Angle(Quaternion.identity, headB.localRotation).ToString("F2") + "°");
            Assert.Less(Quaternion.Angle(Quaternion.identity, chest.localRotation), 3f, "가슴 회전 누적");
            Assert.Less(Quaternion.Angle(Quaternion.identity, headB.localRotation), 3f, "머리 회전 누적");
            // 로더는 메시를 보이게 하지 않는다(2026-08-20 회귀 수정). 켜는 건 CharacterHost.Adopt 한 곳뿐이고,
            // 저장 위치·배율을 적용하는 CharacterChanged와 같은 프레임에 일어난다. 로더가 켜던 시절에는
            // 그 사이에 모션 세트 스트리밍(클립 1개당 1프레임, RadDoll 46개 + 중첩 코루틴 1 = 47프레임)이
            // 끼어들어 캐릭터가 원점·배율 1로 보였다가 제자리로 튀었다.
            var renderers = c.Root.GetComponentsInChildren<Renderer>(true)
                .Where(r => r != null && r.GetComponentInParent<UniVRM10.Vrm10Instance>() != null).ToArray();
            Assert.Greater(renderers.Length, 0, "렌더러가 없으면 이 검사가 아무것도 지키지 못한다");
            CollectionAssert.IsEmpty(renderers.Where(r => r.enabled).Select(r => r.name).ToArray(),
                "로드 직후에는 메시가 꺼져 있어야 한다 — 켜는 건 CharacterHost.Adopt의 몫이다");

            // 바운즈 측정은 렌더러가 꺼진 상태에서도 유효해야 한다(위의 PlacementOffsetLocal·키 진단이 그 위에 선다).
            c.ShowMeshes();
            CollectionAssert.IsEmpty(renderers.Where(r => !r.enabled).Select(r => r.name).ToArray(),
                "ShowMeshes 뒤에는 전부 켜져야 한다");

            // Dispose → 루트/조명 사라짐(에디터: 즉시)
            c.Dispose(); _loaded = null;
            Assert.IsTrue(c.Root == null && c.Vrm == null);
            Assert.IsNull(c.VrmMotions);
            Assert.AreEqual(0, _parent.transform.childCount);
        }
    }
}

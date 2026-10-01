using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine.Rendering;

namespace OpenMascotAI.Settings.Tests
{
    public class TransparentWindowRulesTests
    {
        static readonly int D3D11 = (int)GraphicsDeviceType.Direct3D11;
        static readonly int D3D12 = (int)GraphicsDeviceType.Direct3D12;
        static readonly int Vulkan = (int)GraphicsDeviceType.Vulkan;

        // ── 빌드 가드 ──
        [Test] public void Build_D3D11Only_FlipOff_NoViolation()
            => Assert.IsEmpty(TransparentWindowRules.BuildViolations(new[] { D3D11 }, automaticApis: false, flipModelSwapchain: false));

        [Test] public void Build_FlipModelOn_IsViolation()
        {
            var v = TransparentWindowRules.BuildViolations(new[] { D3D11 }, false, flipModelSwapchain: true);
            Assert.AreEqual(1, v.Count);
            StringAssert.Contains("플립 모델", v[0]);
        }

        [Test] public void Build_AutomaticApis_IsViolation()
            => StringAssert.Contains("자동", TransparentWindowRules.BuildViolations(new[] { D3D11 }, automaticApis: true, flipModelSwapchain: false)[0]);

        [Test] public void Build_NonD3D11Api_IsViolation_EachListed()
        {
            var v = TransparentWindowRules.BuildViolations(new[] { D3D12, Vulkan }, false, false);
            Assert.AreEqual(1, v.Count, "API 목록 위반은 한 줄로 모은다");
            StringAssert.Contains("Direct3D12", v[0]);
            StringAssert.Contains("Vulkan", v[0]);
        }

        [Test] public void Build_D3D11First_ThenOthers_IsViolation()
            => Assert.AreEqual(1, TransparentWindowRules.BuildViolations(new[] { D3D11, D3D12 }, false, false).Count);

        [Test] public void Build_EmptyApis_IsViolation()
            => Assert.IsNotEmpty(TransparentWindowRules.BuildViolations(new int[0], false, false));

        [Test] public void Build_NullApis_IsViolation()
            => Assert.IsNotEmpty(TransparentWindowRules.BuildViolations(null, false, false));

        // ── 기동 자가 점검 ──
        [Test] public void SelfCheck_AllGood_Ok()
        {
            bool ok = TransparentWindowRules.SelfCheck(D3D11, dwmHr: 0, compositionEnabled: true,
                exStyle: TransparentWindowRules.WsExLayered, out var report);
            Assert.IsTrue(ok, report);
            StringAssert.Contains("OK", report);
        }

        [Test] public void SelfCheck_WrongDevice_Fails()
        {
            bool ok = TransparentWindowRules.SelfCheck(D3D12, 0, true, TransparentWindowRules.WsExLayered, out var report);
            Assert.IsFalse(ok);
            StringAssert.Contains("Direct3D12", report);
        }

        [Test] public void SelfCheck_DwmError_Fails()
        {
            bool ok = TransparentWindowRules.SelfCheck(D3D11, dwmHr: unchecked((int)0x80070057), compositionEnabled: true,
                exStyle: TransparentWindowRules.WsExLayered, out var report);
            Assert.IsFalse(ok);
            StringAssert.Contains("80070057", report);
        }

        [Test] public void SelfCheck_CompositionOff_Fails()
            => Assert.IsFalse(TransparentWindowRules.SelfCheck(D3D11, 0, false, TransparentWindowRules.WsExLayered, out _));

        [Test] public void SelfCheck_LayeredMissing_Fails()
        {
            Assert.IsFalse(TransparentWindowRules.SelfCheck(D3D11, 0, true, exStyle: 0u, out var report));
            StringAssert.Contains("WS_EX_LAYERED", report);
        }

        [Test] public void SelfCheck_ReportListsEveryFailure()
        {
            TransparentWindowRules.SelfCheck(Vulkan, 1, false, 0u, out var report);
            StringAssert.Contains("Vulkan", report);
            StringAssert.Contains("DWM", report);
            StringAssert.Contains("WS_EX_LAYERED", report);
        }

        // ── D20: 메인 창 핸들을 못 얻은 기동 ──
        [Test] public void SelfCheck_NoWindowHandle_Fails_AndSaysSo()
        {
            bool ok = TransparentWindowRules.SelfCheck(D3D11, 0, true, TransparentWindowRules.WsExLayered, hasWindowHandle: false, out var report);
            Assert.IsFalse(ok);
            StringAssert.Contains("창 핸들 0", report);
        }

        [Test] public void SelfCheck_NoWindowHandle_SkipsHandleDependentItems()
        {
            // 핸들이 없으면 DWM 확장·확장 스타일 실패는 그 결과일 뿐이다 — 원인 한 줄만 남긴다.
            TransparentWindowRules.SelfCheck(D3D11, dwmHr: unchecked((int)0x80070057), compositionEnabled: true, exStyle: 0u,
                hasWindowHandle: false, out var report);
            StringAssert.DoesNotContain("WS_EX_LAYERED", report);
            StringAssert.DoesNotContain("80070057", report);
        }

        [Test] public void SelfCheck_WithHandle_SameAsOldOverload()
        {
            bool a = TransparentWindowRules.SelfCheck(D3D11, 0, true, TransparentWindowRules.WsExLayered, out var r1);
            bool b = TransparentWindowRules.SelfCheck(D3D11, 0, true, TransparentWindowRules.WsExLayered, hasWindowHandle: true, out var r2);
            Assert.AreEqual(a, b);
            Assert.AreEqual(r1, r2);
        }
    }
}

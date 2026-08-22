using NUnit.Framework;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.Settings.Tests
{
    public class JarvisSettingsTests
    {
        [Test]
        public void Defaults_MatchSpec()
        {
            var j = new JarvisSettings();
            Assert.IsFalse(j.enabled);
            Assert.IsTrue(j.confirmMaster);
            Assert.IsTrue(j.confirmPowershell && j.confirmPower && j.confirmRecycle && j.confirmForceKill && j.confirmFileOverwrite && j.confirmInput);
            Assert.AreEqual(30, j.confirmWaitSec);
            Assert.IsTrue(j.textConfirm);
            Assert.IsFalse(j.allowShell, "셸만 기본 OFF");
            Assert.IsTrue(j.allowApp && j.allowWindow && j.allowSystem && j.allowDisplay && j.allowFile && j.allowWeb
                          && j.allowMedia && j.allowInput && j.allowTimer && j.allowClipboard && j.allowNotes && j.allowScreen && j.allowSelf && j.allowNetwork);
            Assert.AreEqual(4, j.maxCalls);
            Assert.AreEqual(30, j.toolTimeoutSec);
            Assert.IsTrue(j.showInLog);
        }

        [Test]
        public void IsCategoryAllowed_ByName()
        {
            var j = new JarvisSettings { allowFile = false };
            Assert.IsFalse(j.IsCategoryAllowed("file"));
            Assert.IsTrue(j.IsCategoryAllowed("app"));
            Assert.IsFalse(j.IsCategoryAllowed("shell"));
            Assert.IsFalse(j.IsCategoryAllowed("unknown"));
        }

        [TestCase("recycle", true, true, true)]
        [TestCase("recycle", true, false, false)]
        [TestCase("recycle", false, true, false)]       // 마스터 OFF → 일반 그룹은 묻지 않음
        [TestCase("powershell", false, true, true)]     // 파워셸은 마스터와 독립
        [TestCase("powershell", false, false, false)]
        [TestCase(null, true, true, false)]
        [TestCase("unknown", true, true, true)]         // 모르는 그룹은 보수적으로 묻는다(마스터 ON일 때)
        public void ShouldConfirm_Table(string group, bool master, bool groupFlag, bool expected)
        {
            var j = new JarvisSettings { confirmMaster = master, confirmRecycle = groupFlag, confirmPowershell = groupFlag };
            Assert.AreEqual(expected, j.ShouldConfirm(group));
        }

        [Test]
        public void Categories_And_RiskGroups_Constants_MatchDefaults()
        {
            var j = new JarvisSettings();
            foreach (var c in JarvisCategories.All)
                Assert.AreEqual(c != JarvisCategories.Shell, j.IsCategoryAllowed(c), $"category={c}");
            foreach (var g in JarvisRiskGroups.All)
                Assert.IsTrue(j.ShouldConfirm(g), $"group={g}");
        }

        [Test]
        public void Normalize_ClampsRanges()
        {
            var j = new JarvisSettings { confirmWaitSec = 999, maxCalls = 0, toolTimeoutSec = -5 };
            j.Normalize();
            Assert.AreEqual(120, j.confirmWaitSec);
            Assert.AreEqual(1, j.maxCalls);
            Assert.AreEqual(5, j.toolTimeoutSec);
            j.maxCalls = 99; j.Normalize();
            Assert.AreEqual(8, j.maxCalls);
        }

        [Test]
        public void AppSettings_HasJarvisSection_AndSurvivesJsonRoundTrip()
        {
            var s = new AppSettings();
            Assert.IsNotNull(s.jarvis);
            s.jarvis.enabled = true; s.jarvis.allowShell = true; s.jarvis.maxCalls = 6;
            var back = JsonUtility.FromJson<AppSettings>(JsonUtility.ToJson(s));
            Assert.IsTrue(back.jarvis.enabled && back.jarvis.allowShell);
            Assert.AreEqual(6, back.jarvis.maxCalls);
        }

        [Test]
        public void OldSettingsJsonWithoutJarvis_LoadsDefaults()
        {
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":3}");
            s.Normalize();
            Assert.IsNotNull(s.jarvis);
            Assert.IsFalse(s.jarvis.enabled);
            Assert.AreEqual(4, s.jarvis.maxCalls);
        }

        [Test]
        public void CarryOver_JarvisEnabledFollowsCurrent_OtherJarvisFieldsFollowDraft()
        {
            var cur = new AppSettings();
            var draft = SettingsService.Clone(cur);
            cur.jarvis.enabled = true;          // 트레이/마스터 토글은 Current 직접 기록
            draft.jarvis.allowShell = true;     // 설정창 편집은 Draft
            SettingsService.CarryOverExternalFields(cur, draft);
            Assert.IsTrue(draft.jarvis.enabled);
            Assert.IsTrue(draft.jarvis.allowShell);
        }
    }
}

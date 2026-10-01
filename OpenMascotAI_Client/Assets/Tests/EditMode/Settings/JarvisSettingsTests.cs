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
            Assert.IsTrue(j.confirmAppExit, "앱 종료·재시작 확인은 기본 켜짐");
            Assert.IsTrue(j.confirmMascotMode, "캐릭터 교체·생각 모드 확인은 기본 켜짐");
            Assert.AreEqual(30, j.confirmWaitSec);
            Assert.IsTrue(j.textConfirm);
            Assert.IsFalse(j.allowShell, "셸만 기본 OFF");
            Assert.IsTrue(j.allowApp && j.allowWindow && j.allowSystem && j.allowDisplay && j.allowFile && j.allowWeb
                          && j.allowMedia && j.allowInput && j.allowTimer && j.allowClipboard && j.allowNotes && j.allowScreen && j.allowSelf && j.allowNetwork);
            Assert.AreEqual(4, j.maxCalls);
            Assert.AreEqual(30, j.toolTimeoutSec);
            Assert.IsTrue(j.showInLog);
            Assert.IsTrue(j.useLora, "도구 턴 페르소나 LoRA는 기본 켜짐(재학습 LoRA 실측)");
            Assert.IsTrue(j.allowMemory, "기억 도구(보고서 F19, 서버 실행)는 기본 켬 — 서버가 allow_memory 없는 구 클라에 쓰는 기본값과 같다");
        }

        /// <summary>기억(memory) 카테고리(S9) — 서버 CATEGORIES의 16번째. 토글이 꺼지면 서버가 remember_fact·forget_fact를 프롬프트에서 뺀다.</summary>
        [Test]
        public void MemoryCategory_IsKnown_AndFollowsItsToggle()
        {
            CollectionAssert.Contains(JarvisCategories.All, "memory");
            Assert.AreEqual("memory", JarvisCategories.Memory);
            Assert.IsTrue(new JarvisSettings().IsCategoryAllowed(JarvisCategories.Memory));
            Assert.IsFalse(new JarvisSettings { allowMemory = false }.IsCategoryAllowed("memory"));
        }

        /// <summary>카테고리 목록은 서버 catalog.CATEGORIES와 1:1(순서까지) — 한쪽만 늘면 허용 토글이 서버에 전달되지 않는다.</summary>
        [Test]
        public void Categories_All_MatchesServerList()
        {
            CollectionAssert.AreEqual(
                new[] { "app", "window", "system", "display", "file", "web", "shell", "media", "input", "timer", "clipboard", "notes", "screen", "self", "network", "memory" },
                JarvisCategories.All);
        }

        /// <summary>기본값이 ON이라는 사실 자체를 못박는 테스트 — 근거는 재학습 Qwen LoRA(scale 8.0) 실측(스펙 부록 D·E).
        /// 켠 쪽이 도구 호출 20/20 vs 18/20, 잡담 특이도 85.7 % vs 82.1 %, 한자 혼입 1.3 % vs 5.1 %로 앞서고,
        /// 경계선 발화에서 "말없이 실행"이 0건 vs 5건이라 더 안전하기까지 하다. 즉 되돌릴 때는 실측을 다시 해야 한다.
        /// 기존 사용자의 settings.json 값은 CarryOverExternalFields가 useLora를 이월하지 않으므로 그대로 유지된다(아래 테스트).</summary>
        [Test]
        public void UseLora_DefaultsOn_ForRetrainedLora()
        {
            Assert.IsTrue(new JarvisSettings().useLora, "재학습 LoRA가 기본 전제 — 켜짐이 더 낫고 더 안전한 기본값");
            var j = new JarvisSettings();
            j.Normalize();
            Assert.IsTrue(j.useLora, "Normalize()가 기본값을 되돌리면 안 된다");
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
        [TestCase("app_exit", false, true, true)]       // 앱 종료·재시작도 마스터와 독립 — '전부 끄기'가 조용한 종료로 이어지면 안 된다
        [TestCase("app_exit", true, false, false)]      // 이 그룹만 끄면 묻지 않는다
        [TestCase("mascot_mode", true, true, true)]
        [TestCase("mascot_mode", true, false, false)]
        [TestCase("mascot_mode", false, true, false)]   // 되돌릴 수 있는 변경이라 마스터를 따른다(app_exit과의 차이)
        [TestCase(null, true, true, false)]
        [TestCase("unknown", true, true, true)]         // 모르는 그룹은 보수적으로 묻는다(마스터 ON일 때)
        public void ShouldConfirm_Table(string group, bool master, bool groupFlag, bool expected)
        {
            var j = new JarvisSettings { confirmMaster = master, confirmRecycle = groupFlag, confirmPowershell = groupFlag,
                                         confirmAppExit = groupFlag, confirmMascotMode = groupFlag };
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

        /// <summary>위험 그룹 목록은 서버 jarvis_tools.RISK_GROUPS와 1:1이다 — 리터럴로 못 박아,
        /// 한쪽만 늘거나 이름이 어긋나면(=확인 우회) 여기가 먼저 깨지게 한다.</summary>
        [Test]
        public void RiskGroups_All_MatchesServerList()
        {
            CollectionAssert.AreEqual(   // 순서까지 서버 RISK_GROUPS와 같게 둔다
                new[] { "powershell", "power", "recycle", "force_kill", "file_overwrite", "input", "app_exit", "mascot_mode", "alias_register" },
                JarvisRiskGroups.All);
            Assert.AreEqual("app_exit", JarvisRiskGroups.AppExit);
            Assert.AreEqual("mascot_mode", JarvisRiskGroups.MascotMode);
            Assert.AreEqual("alias_register", JarvisRiskGroups.AliasRegister);
        }

        /// <summary>마스터와 독립인 두 그룹(powershell·app_exit)은 '확인 전부 끄기'로도 꺼지지 않는다.
        /// 반대로 mascot_mode는 되돌릴 수 있는 변경이라 마스터를 따른다 — 두 성격을 한 자리에서 못 박는다.</summary>
        [Test]
        public void MasterOff_StillConfirms_PowershellAndAppExit_ButNotMascotMode()
        {
            var j = new JarvisSettings { confirmMaster = false };
            Assert.IsTrue(j.ShouldConfirm(JarvisRiskGroups.Powershell));
            Assert.IsTrue(j.ShouldConfirm(JarvisRiskGroups.AppExit));
            Assert.IsTrue(j.ShouldConfirm(JarvisRiskGroups.AliasRegister), "별칭 등록은 전용 토글 없이 항상 확인");
            Assert.IsFalse(j.ShouldConfirm(JarvisRiskGroups.Recycle));
            Assert.IsFalse(j.ShouldConfirm(JarvisRiskGroups.MascotMode), "마스터를 끄면 캐릭터·생각·관찰 모드는 묻지 않는다");

            var on = new JarvisSettings { confirmMaster = true };
            Assert.IsTrue(on.ShouldConfirm(JarvisRiskGroups.MascotMode));
            on.confirmMascotMode = false;
            Assert.IsFalse(on.ShouldConfirm(JarvisRiskGroups.MascotMode), "그룹만 꺼도 묻지 않는다");
            Assert.IsTrue(on.ShouldConfirm(JarvisRiskGroups.AppExit), "다른 그룹은 영향 없음");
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
            // useLora는 기본이 ON이라 라운드트립을 실제로 태우려면 기본값이 아닌 false를 넣어야 한다.
            s.jarvis.enabled = true; s.jarvis.allowShell = true; s.jarvis.maxCalls = 6; s.jarvis.useLora = false;
            s.jarvis.confirmAppExit = false; s.jarvis.confirmMascotMode = false;
            var back = JsonUtility.FromJson<AppSettings>(JsonUtility.ToJson(s));
            Assert.IsTrue(back.jarvis.enabled && back.jarvis.allowShell);
            Assert.AreEqual(6, back.jarvis.maxCalls);
            Assert.IsFalse(back.jarvis.useLora, "기본값(ON)이 아닌 값도 라운드트립에서 살아남아야 한다");
            Assert.IsFalse(back.jarvis.confirmAppExit);
            Assert.IsFalse(back.jarvis.confirmMascotMode);
        }

        /// <summary>자비스가 없던 저장 파일은 물론, 자비스는 있는데 app_exit 키만 없는 구 파일에서도
        /// 확인이 켜진 상태로 올라와야 한다(누락 = 조용한 종료 허용이 되면 안 된다).</summary>
        [Test]
        public void OldJarvisJsonWithoutAppExitKey_DefaultsToConfirm()
        {
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":3,\"jarvis\":{\"enabled\":true,\"confirmMaster\":false}}");
            s.Normalize();
            Assert.IsTrue(s.jarvis.confirmAppExit);
            Assert.IsTrue(s.jarvis.confirmMascotMode);
            Assert.IsTrue(s.jarvis.ShouldConfirm(JarvisRiskGroups.AppExit));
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

        /// <summary>useLora는 설정창 전용(Draft) 토글이다 — 이월 대상이 아니다.
        /// 이월하면 Current의 옛 값이 설정창에서 방금 켠 값을 덮어써 확인이 삼켜진다.</summary>
        [Test]
        public void CarryOver_JarvisUseLora_FollowsDraft_NotCurrent()
        {
            var cur = new AppSettings();
            cur.jarvis.useLora = false;         // Current는 옛 값(끔)
            var draft = SettingsService.Clone(cur);
            draft.jarvis.useLora = true;        // 설정창 편집
            SettingsService.CarryOverExternalFields(cur, draft);
            Assert.IsTrue(draft.jarvis.useLora, "설정창에서 켠 값이 살아남아야 한다");

            var cur2 = new AppSettings { };
            cur2.jarvis.useLora = true;         // Current만 켜져 있어도 Draft(끔)를 되살리지 않는다
            var draft2 = SettingsService.Clone(new AppSettings());
            draft2.jarvis.useLora = false;      // 설정창에서 끔
            SettingsService.CarryOverExternalFields(cur2, draft2);
            Assert.IsFalse(draft2.jarvis.useLora);
        }
    }
}

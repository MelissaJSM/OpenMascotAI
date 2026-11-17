using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>
    /// 도구 카탈로그 파리티 — 이름 중복·카테고리 오타·위험 그룹 오타는 전부 확인 우회나
    /// not_implemented로 이어진다. 도구를 더할 때 여기가 먼저 깨지도록 한 곳에 모아 검사한다.
    /// </summary>
    public class JarvisToolSetTests
    {
        /// <summary>
        /// 서버 카탈로그(Core/jarvis/catalog.py)에서 클라이언트가 실행하는 도구 개수 — 카탈로그 96개 중 서버 실행 4개(웹 2·기억 2)를 뺀 92개.
        /// K10(S9 클라 몫): 늘 미지원으로 답하던 3개(clipboard_history·ocr_active_window·set_night_light)를 빼고(94 → 91) view_file을 더했다(→ 92).
        /// 점검 2026-11-17: 마이크 음소거(set_mic_mute)를 더했다(→ 93). 서버가 프롬프트에서 뺀 4개(get_battery·run_command·press_key·speed_test_open)는
        /// 저장된 루틴이 쓸 수 있어 클라에 그대로 둔다. 서버 카탈로그는 98개(서버 실행 5개 — 웹 2·기억 2·계산 1).
        /// </summary>
        const int ExpectedToolCount = 93;

        static List<IJarvisTool> All()
        {
            var dir = Path.Combine(Path.GetTempPath(), "jarvis-set-" + System.Guid.NewGuid().ToString("N"));
            var paths = new JarvisPaths(dir, dir, _ => null);
            return new List<IJarvisTool>(JarvisToolSet.CreateAll(paths, () => null, () => null, () => null));
        }

        [Test]
        public void NewTools_Exist_WithCategories()
        {
            var all = All();
            Assert.AreEqual(JarvisCategories.Timer, all.Find(t => t.Name == "start_pomodoro")?.Category, "start_pomodoro");
            Assert.AreEqual(JarvisCategories.Self, all.Find(t => t.Name == "undo_last")?.Category, "undo_last");
            Assert.AreEqual(JarvisCategories.Self, all.Find(t => t.Name == "list_undo")?.Category, "list_undo");
            Assert.AreEqual(JarvisCategories.Self, all.Find(t => t.Name == "routine")?.Category, "routine");
            Assert.AreEqual(JarvisCategories.Web, all.Find(t => t.Name == "get_browser_url")?.Category, "get_browser_url");
            Assert.AreEqual(JarvisCategories.System, all.Find(t => t.Name == "set_audio_output")?.Category, "set_audio_output");
            Assert.AreEqual(JarvisCategories.Window, all.Find(t => t.Name == "close_browser_tab")?.Category, "close_browser_tab");
        }

        /// <summary>
        /// 루틴 단계의 확인 여부는 클라 RiskGroup만으로 판정한다(서버 risk 표시 없음) — 서버 카탈로그에서
        /// 정적 risk_group을 가진 도구는 전부 클라에도 위험 판정이 있어야 한다(루틴 스펙 §7).
        /// </summary>
        [Test]
        public void ServerStaticRiskTools_HaveClientRiskGroup()
        {
            var all = All();
            var expected = new System.Collections.Generic.Dictionary<string, string>
            {
                ["power"] = JarvisRiskGroups.Power, ["toggle_wifi"] = JarvisRiskGroups.Power,
                ["kill_process"] = JarvisRiskGroups.ForceKill,
                ["empty_recycle_bin"] = JarvisRiskGroups.Recycle, ["move_to_recycle_bin"] = JarvisRiskGroups.Recycle, ["delete_note"] = JarvisRiskGroups.Recycle,
                ["run_powershell"] = JarvisRiskGroups.Powershell, ["run_command"] = JarvisRiskGroups.Powershell,
                ["type_text"] = JarvisRiskGroups.Input, ["send_hotkey"] = JarvisRiskGroups.Input, ["press_key"] = JarvisRiskGroups.Input,
                ["register_alias"] = JarvisRiskGroups.AliasRegister,
            };
            foreach (var kv in expected)
            {
                var t = all.Find(x => x.Name == kv.Key);
                Assert.IsNotNull(t, kv.Key);
                Assert.AreEqual(kv.Value, t.RiskGroup(Args("action", "lock")), $"{kv.Key}의 클라 위험 그룹");
            }
        }

        [Test]
        public void CreateAll_YieldsExpectedCount_WithUniqueNames()
        {
            var all = All();
            Assert.AreEqual(ExpectedToolCount, all.Count, "도구 개수가 서버 카탈로그와 달라졌어요");
            var names = new HashSet<string>();
            foreach (var t in all)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(t.Name), "이름 없는 도구");
                Assert.IsTrue(names.Add(t.Name), $"이름 중복: {t.Name}");
            }
            Assert.AreEqual(ExpectedToolCount, names.Count);
        }

        /// <summary>
        /// S9에서 서버 카탈로그가 뺀 도구 3개 — 클라 등록에서도 빠져야 한다(남아 있으면 모델이 부를 수 없는 도구가 루틴·기록에 남는다).
        /// 지원 중단 목록(JarvisToolSet.RetiredTools)은 저장 루틴 표시(지원 중단)와 러너 안내가 쓴다.
        /// </summary>
        [Test]
        public void RetiredTools_AreNotRegistered_AndListedAsRetired()
        {
            var all = All();
            foreach (var name in new[] { "clipboard_history", "ocr_active_window", "set_night_light" })
            {
                Assert.IsNull(all.Find(t => t.Name == name), name + "이(가) 아직 등록돼 있어요");
                Assert.IsTrue(JarvisToolSet.IsRetired(name), name + "이(가) 지원 중단 목록에 없어요");
            }
            Assert.IsFalse(JarvisToolSet.IsRetired("get_clipboard_text"));
            Assert.IsFalse(JarvisToolSet.IsRetired(null));
            CollectionAssert.AreEquivalent(new[] { "clipboard_history", "ocr_active_window", "set_night_light" }, JarvisToolSet.RetiredTools);
        }

        /// <summary>view_file(보고서 F21) — 이미지 첨부는 클라 몫. file 카테고리(allow_file), 읽기 전용이라 위험 그룹이 없고, 스레드풀에서 돈다.</summary>
        [Test]
        public void ViewFile_IsReadOnlyFileTool()
        {
            var t = All().Find(x => x.Name == "view_file");
            Assert.IsNotNull(t, "view_file 도구가 없어요");
            Assert.AreEqual(JarvisCategories.File, t.Category);
            Assert.IsNull(t.RiskGroup(Args("path", "사진.png")), "서버 risk safe와 같은 읽기 도구 — 확인 등급이 없어야 해요");
            Assert.IsFalse(t.NeedsMainThread, "파일 읽기는 스레드풀에서");
        }

        [Test]
        public void EveryTool_HasKnownCategory()
        {
            foreach (var t in All())
                CollectionAssert.Contains(JarvisCategories.All, t.Category, $"{t.Name}의 카테고리가 목록 밖: {t.Category}");
        }

        /// <summary>mascot quit/restart는 앱 자신을 끄는 동작이라 전용 등급(app_exit), 캐릭터 교체·생각 모드는
        /// mascot_mode여야 한다 — 여기서 null이 나오면 서버 risk와 무관하게 확인 없이 실행된다.</summary>
        [Test]
        public void MascotTool_ActionsMapToTheirRiskGroups()
        {
            var mascot = All().Find(t => t.Name == "mascot");
            Assert.IsNotNull(mascot, "mascot 도구가 없어요");
            Assert.AreEqual(JarvisRiskGroups.AppExit, mascot.RiskGroup(Args("action", "quit")));
            Assert.AreEqual(JarvisRiskGroups.AppExit, mascot.RiskGroup(Args("action", " Restart ")));
            Assert.AreEqual(JarvisRiskGroups.MascotMode, mascot.RiskGroup(Args("action", "set_character", "value", "루시아")));
            Assert.AreEqual(JarvisRiskGroups.MascotMode, mascot.RiskGroup(Args("action", "toggle_think")));
            // 관찰 모드도 mascot_mode — 실사용 로그에서 서술문을 명령으로 오인해 조용히 켜졌다(2026-09-01).
            Assert.AreEqual(JarvisRiskGroups.MascotMode, mascot.RiskGroup(Args("action", "toggle_observe")),
                            "관찰 모드는 먼저 말을 걸기 시작하므로 한 번은 물어야 해요");
            Assert.IsNull(mascot.RiskGroup(Args("action", "open_log")));
            Assert.IsNull(mascot.RiskGroup(new ToolArgs(null)));
        }

        /// <summary>전원 도구는 잠금 포함 전 동작이 power 확인이다 — 구현 초기의 lock 무확인 예외는
        /// 설정 탭 문구·체크리스트와 어긋나 제거됐다(2026-08-28 실측 제보). 여기서 못 박아 재발을 막는다.</summary>
        [Test]
        public void PowerTool_AllActionsIncludingLock_ArePowerRisk()
        {
            var power = All().Find(t => t.Name == "power");
            Assert.IsNotNull(power, "power 도구가 없어요");
            Assert.AreEqual(JarvisRiskGroups.Power, power.RiskGroup(Args("action", "lock")), "잠금도 확인을 거쳐야 해요");
            Assert.AreEqual(JarvisRiskGroups.Power, power.RiskGroup(Args("action", "shutdown")));
            Assert.AreEqual(JarvisRiskGroups.Power, power.RiskGroup(Args("action", "restart")));
        }

        /// <summary>search_in_files는 읽기 전용 file 도구 — 확인 등급이 붙으면 grep 한 번마다 확인창이 뜨게 된다.</summary>
        [Test]
        public void SearchInFiles_IsReadOnlyFileTool()
        {
            var t = All().Find(x => x.Name == "search_in_files");
            Assert.IsNotNull(t, "search_in_files 도구가 없어요");
            Assert.AreEqual(JarvisCategories.File, t.Category);
            Assert.IsNull(t.RiskGroup(Args("query", "계약")), "읽기 전용이라 확인 등급이 없어야 해요");
            Assert.IsFalse(t.NeedsMainThread, "스레드풀에서 돌아야 해요");
        }

        static ToolArgs Args(params string[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[kv[i]] = kv[i + 1];
            return new ToolArgs(d);
        }

        [Test]
        public void EveryTool_RiskGroup_IsKnownOrNull_AndNeverThrows()
        {
            var empty = new ToolArgs(null);
            foreach (var t in All())
            {
                string group;
                try { group = t.RiskGroup(empty); }
                catch (System.Exception e) { Assert.Fail($"{t.Name}.RiskGroup이 예외를 던짐: {e.Message}"); return; }
                if (group == null) continue;
                CollectionAssert.Contains(JarvisRiskGroups.All, group, $"{t.Name}의 위험 그룹이 목록 밖: {group}");
            }
        }
    }
}

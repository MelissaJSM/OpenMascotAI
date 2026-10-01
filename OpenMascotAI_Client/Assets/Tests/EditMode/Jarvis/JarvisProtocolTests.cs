using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.Jarvis.Tests
{
    public class JarvisProtocolTests
    {
        [Test]
        public void ToolRequestMsg_ParsesServerJson()
        {
            var json = "{\"op\":\"tool_request\",\"call_id\":\"ab12cd34\",\"name\":\"launch_app\",\"args_json\":\"{\\\"name_or_path\\\": \\\"notepad\\\"}\",\"risk\":\"safe\",\"say\":\"켤게요\"}";
            var m = JsonUtility.FromJson<ToolRequestMsg>(json);
            Assert.AreEqual("ab12cd34", m.call_id);
            Assert.AreEqual("launch_app", m.name);
            Assert.AreEqual("safe", m.risk);
            Assert.AreEqual("켤게요", m.say);
            var args = m.ParseArgs();
            Assert.AreEqual("notepad", args.GetString("name_or_path"));
        }

        [Test]
        public void ToolRequestMsg_ParseArgs_EmptyOrInvalidBecomesEmpty()
        {
            Assert.AreEqual(0, new ToolRequestMsg { args_json = "" }.ParseArgs().Count);
            Assert.AreEqual(0, new ToolRequestMsg { args_json = null }.ParseArgs().Count);
            Assert.AreEqual(0, new ToolRequestMsg { args_json = "[1,2]" }.ParseArgs().Count);
            Assert.AreEqual(0, new ToolRequestMsg { args_json = "{oops" }.ParseArgs().Count);
        }

        [Test]
        public void ToolResultPayload_Factories_AndTruncation()
        {
            var ok = ToolResultPayload.Success("c1", new string('x', 5000));
            Assert.IsTrue(ok.ok); Assert.AreEqual(ToolResultPayload.MaxOutputChars, ok.output.Length); Assert.IsTrue(string.IsNullOrEmpty(ok.error));
            // 잘린 흔적(…)이 남아야 모델이 "여기서 끊겼다"를 안다.
            StringAssert.EndsWith("…", ok.output);
            Assert.AreEqual(ToolResultPayload.MaxOutputChars - 1, ok.output.TrimEnd('…').Length);
            var fail = ToolResultPayload.Failure("c1", "denied_by_user");
            Assert.IsFalse(fail.ok); Assert.AreEqual("denied_by_user", fail.error);
            var json = JsonUtility.ToJson(fail);
            StringAssert.Contains("\"call_id\":\"c1\"", json);
            StringAssert.Contains("\"ok\":false", json);
        }

        [Test]
        public void JarvisChatPayload_From_MapsAllFlatFields()
        {
            var s = new JarvisSettings { enabled = true, confirmMaster = false, allowShell = true, maxCalls = 6, toolTimeoutSec = 45, confirmWaitSec = 20, useLora = false };
            var p = JarvisChatPayload.From(s);
            Assert.IsTrue(p.enabled);
            Assert.IsFalse(p.confirm_master);
            Assert.IsTrue(p.allow_shell);
            Assert.IsFalse(p.use_lora, "설정에서 끈 값(기본값 ON의 반대)이 그대로 실려야 한다");
            Assert.IsTrue(p.confirm_app_exit, "앱 종료 확인은 기본 켜짐 — 서버가 mascot quit/restart를 confirm으로 표시한다");
            Assert.IsTrue(p.confirm_mascot_mode, "캐릭터 교체·생각 모드 확인도 기본 켜짐");
            Assert.IsTrue(JarvisChatPayload.From(new JarvisSettings()).use_lora, "기본은 페르소나 LoRA를 얹은 자비스 턴(재학습 LoRA 실측)");
            Assert.AreEqual(6, p.max_calls);
            Assert.AreEqual(45, p.tool_timeout);
            Assert.AreEqual(20, p.confirm_wait);
            var json = JsonUtility.ToJson(p);
            foreach (var key in new[] { "enabled", "confirm_master", "confirm_powershell", "confirm_power", "confirm_recycle", "confirm_force_kill",
                                        "confirm_file_overwrite", "confirm_input", "confirm_app_exit", "confirm_mascot_mode", "allow_app", "allow_window", "allow_system", "allow_display",
                                        "allow_file", "allow_web", "allow_shell", "allow_media", "allow_input", "allow_timer", "allow_clipboard",
                                        "allow_notes", "allow_screen", "allow_self", "allow_network", "allow_memory", "use_lora",
                                        "max_calls", "tool_timeout", "confirm_wait" })
                StringAssert.Contains("\"" + key + "\":", json, "서버 build_tools/risk_for 키와 1:1");
        }

        /// <summary>settings 필드명(camelCase) → payload 필드명(snake_case). "textConfirm"→"text_confirm" 처럼
        /// 대문자 앞에 '_'를 넣고 소문자화한다. int 필드(Sec 접미사 등)는 명시적으로 이름이 다르다.</summary>
        static string ToSnake(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s)
            {
                if (char.IsUpper(c)) { sb.Append('_'); sb.Append(char.ToLowerInvariant(c)); }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        [Test]
        public void JarvisChatPayload_From_PerFieldMapping()
        {
            var settingsType = typeof(JarvisSettings);
            var payloadType = typeof(JarvisChatPayload);
            var payloadFields = payloadType.GetFields(BindingFlags.Public | BindingFlags.Instance);
            var baseline = JarvisChatPayload.From(new JarvisSettings());

            void AssertOnlyFieldChanged(JarvisChatPayload p, FieldInfo changed, string because)
            {
                foreach (var pf in payloadFields)
                {
                    var baseVal = pf.GetValue(baseline);
                    var newVal = pf.GetValue(p);
                    if (pf == changed) Assert.AreNotEqual(baseVal, newVal, $"{because}: {pf.Name}이(가) 바뀌어야 한다");
                    else Assert.AreEqual(baseVal, newVal, $"{because}: {pf.Name}이(가) 바뀌면 안 된다");
                }
            }

            // bool 필드 27개(카멜 케이스 자동 변환: enabled 1 + confirm_* 9 + allow_* 16 + useLora 1) — 페이로드에
            // 대응 필드가 없는 textConfirm/showInLog는 자동 제외. allow_memory(기억 도구, S9)가 16번째 allow_*.
            var boolFields = settingsType.GetFields(BindingFlags.Public | BindingFlags.Instance)
                .Where(f => f.FieldType == typeof(bool)).ToList();
            int mappedBoolCount = 0;
            foreach (var sf in boolFields)
            {
                var pf = payloadType.GetField(ToSnake(sf.Name), BindingFlags.Public | BindingFlags.Instance);
                if (pf == null) continue;
                mappedBoolCount++;

                var s = new JarvisSettings();
                sf.SetValue(s, !(bool)sf.GetValue(s));
                AssertOnlyFieldChanged(JarvisChatPayload.From(s), pf, sf.Name);
            }
            Assert.AreEqual(27, mappedBoolCount, "27개 bool 필드가 페이로드로 매핑되어야 한다");

            // int 필드 3개 — 이름이 기계적으로 대응되지 않아 명시적 맵을 쓴다.
            var intMap = new (string settingsField, string payloadField)[]
            {
                ("confirmWaitSec", "confirm_wait"),
                ("maxCalls", "max_calls"),
                ("toolTimeoutSec", "tool_timeout"),
            };
            foreach (var (settingsField, payloadField) in intMap)
            {
                var sf = settingsType.GetField(settingsField, BindingFlags.Public | BindingFlags.Instance);
                var pf = payloadType.GetField(payloadField, BindingFlags.Public | BindingFlags.Instance);
                Assert.IsNotNull(sf, settingsField); Assert.IsNotNull(pf, payloadField);

                var s = new JarvisSettings();
                sf.SetValue(s, (int)sf.GetValue(s) + 1);
                AssertOnlyFieldChanged(JarvisChatPayload.From(s), pf, settingsField);
            }
        }

        /// <summary>
        /// 예약 루틴 정의(보고서 F20, 서버 routine_schedule이 읽는 모양) — routine_defs = [{name, steps:[{tool, args_json}], needs_confirm}].
        /// JsonUtility로 쓴 JSON이 서버 키와 글자 단위로 같아야 서버가 루틴 단계를 판정한다.
        /// </summary>
        [Test]
        public void JarvisChatPayload_From_CarriesRoutineDefs_InServerShape()
        {
            var defs = new[]
            {
                new RoutineDefWire { name = "morning", needs_confirm = false,
                                     steps = new[] { new RoutineStepWire { tool = "launch_app", args_json = "{\"name_or_path\":\"chrome\"}" } } },
                new RoutineDefWire { name = "정리", needs_confirm = true,
                                     steps = new[] { new RoutineStepWire { tool = "move_to_recycle_bin", args_json = "{\"path\":\"a.txt\"}" } } },
            };
            var p = JarvisChatPayload.From(new JarvisSettings { enabled = true }, new[] { "morning", "정리" }, null, null, defs);
            var json = JsonUtility.ToJson(p);
            StringAssert.Contains("\"routine_defs\":[{\"name\":\"morning\",\"steps\":[{\"tool\":\"launch_app\",\"args_json\":\"{\\\"name_or_path\\\":\\\"chrome\\\"}\"}],\"needs_confirm\":false}", json);
            var back = JsonUtility.FromJson<JarvisChatPayload>(json);
            Assert.AreEqual(2, back.routine_defs.Length);
            Assert.AreEqual("정리", back.routine_defs[1].name, "한글 이름도 왕복한다");
            Assert.IsTrue(back.routine_defs[1].needs_confirm);
            Assert.AreEqual("move_to_recycle_bin", back.routine_defs[1].steps[0].tool);
            // 정의를 안 넘기면 빈 목록 — 서버는 '이 클라는 정의를 보낸다'로 보고 없는 이름을 routine_not_found로 답한다.
            StringAssert.Contains("\"routine_defs\":[]", JsonUtility.ToJson(JarvisChatPayload.From(new JarvisSettings { enabled = true })));
        }

        [Test]
        public void JarvisChatPayload_From_Null_IsDisabled()
        {
            Assert.IsFalse(JarvisChatPayload.From(null).enabled);
        }

        [Test]
        public void StatusMsg_Parses()
        {
            var m = JsonUtility.FromJson<StatusMsg>("{\"op\":\"status\",\"stage\":\"tool_running\"}");
            Assert.AreEqual("tool_running", m.stage);
            Assert.IsTrue(string.IsNullOrEmpty(m.req_id), "구 서버는 req_id 없음");
            var m2 = JsonUtility.FromJson<StatusMsg>("{\"op\":\"status\",\"stage\":\"tool_running\",\"req_id\":\"abc\"}");
            Assert.AreEqual("abc", m2.req_id);
        }

        /// <summary>부록 S14 — tool_request의 req_id(턴 식별자)를 읽는다. 구 서버는 키가 없어 빈 값.</summary>
        [Test]
        public void ToolRequestMsg_ParsesReqId_AndOldServerIsEmpty()
        {
            var m = JsonUtility.FromJson<ToolRequestMsg>("{\"op\":\"tool_request\",\"call_id\":\"c1\",\"name\":\"open_url\",\"req_id\":\"turn-7\"}");
            Assert.AreEqual("turn-7", m.req_id);
            var old = JsonUtility.FromJson<ToolRequestMsg>("{\"op\":\"tool_request\",\"call_id\":\"c1\",\"name\":\"open_url\"}");
            Assert.IsTrue(string.IsNullOrEmpty(old.req_id));
        }
    }
}

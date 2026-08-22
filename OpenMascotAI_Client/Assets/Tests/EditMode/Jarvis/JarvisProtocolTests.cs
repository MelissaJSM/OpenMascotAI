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
            var fail = ToolResultPayload.Failure("c1", "denied_by_user");
            Assert.IsFalse(fail.ok); Assert.AreEqual("denied_by_user", fail.error);
            var json = JsonUtility.ToJson(fail);
            StringAssert.Contains("\"call_id\":\"c1\"", json);
            StringAssert.Contains("\"ok\":false", json);
        }

        [Test]
        public void JarvisChatPayload_From_MapsAllFlatFields()
        {
            var s = new JarvisSettings { enabled = true, confirmMaster = false, allowShell = true, maxCalls = 6, toolTimeoutSec = 45, confirmWaitSec = 20 };
            var p = JarvisChatPayload.From(s);
            Assert.IsTrue(p.enabled);
            Assert.IsFalse(p.confirm_master);
            Assert.IsTrue(p.allow_shell);
            Assert.AreEqual(6, p.max_calls);
            Assert.AreEqual(45, p.tool_timeout);
            Assert.AreEqual(20, p.confirm_wait);
            var json = JsonUtility.ToJson(p);
            foreach (var key in new[] { "enabled", "confirm_master", "confirm_powershell", "confirm_power", "confirm_recycle", "confirm_force_kill",
                                        "confirm_file_overwrite", "confirm_input", "allow_app", "allow_window", "allow_system", "allow_display",
                                        "allow_file", "allow_web", "allow_shell", "allow_media", "allow_input", "allow_timer", "allow_clipboard",
                                        "allow_notes", "allow_screen", "allow_self", "allow_network", "max_calls", "tool_timeout", "confirm_wait" })
                StringAssert.Contains("\"" + key + "\":", json, "서버 build_tools/risk_for 키와 1:1");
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
        }
    }
}

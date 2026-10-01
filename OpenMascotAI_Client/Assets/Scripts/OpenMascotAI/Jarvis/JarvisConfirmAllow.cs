// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/JarvisConfirmAllow.cs
// "네, 다시 묻지 않기" 기억 목록 — (도구, 대상) 단위 허용을 DataDir/confirm_allow.json에 영속한다.
// JarvisHost.Bind가 만들어 JarvisDispatcher(확인 생략·추가)와 설정 자비스 탭(건수·지우기)에 넘긴다.
// EN: Persisted "don't ask again" allow-list keyed by (tool, target). Created in JarvisHost.Bind,
//     consulted by JarvisDispatcher before showing a confirm panel, listed/cleared from the settings tab.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis
{
    /// <summary>"다시 묻지 않기"로 기억한 허용 1건 — (도구, 대상) 쌍.</summary>
    public sealed class ConfirmAllowEntry
    {
        /// <summary>도구 이름(서버 카탈로그 이름).</summary>
        public string Tool;
        /// <summary>TargetOf가 만든 대상 키(경로·앱 이름·스크립트 해시 등, "*"는 도구 전체).</summary>
        public string Target;
        /// <summary>기억 당시의 위험 그룹(표시용 — 판정에는 쓰지 않는다).</summary>
        public string Group;
        /// <summary>기억한 시각(로컬).</summary>
        public DateTime Added;
    }

    /// <summary>
    /// 확인 기억 목록(스펙 2026-09-11 3차 §2). 설정 탭의 그룹 토글이 "이 종류 전부"라면 이것은 "이 대상만" —
    /// 특정 앱·경로·스크립트(해시)·루틴 이름 단위로 다음부터 묻지 않는다. 앱 종료·재시작(app_exit)과
    /// 판정 실패(unknown)는 기억할 수 없다. 파일 하나(JSON), 변경 즉시 저장, 락.
    /// </summary>
    public sealed class JarvisConfirmAllow
    {
        /// <summary>기억 상한 — 넘치면 가장 오래된 것부터 버린다.</summary>
        public const int Max = 200;
        /// <summary>대상 키 "도구 전체" — 대상 인자가 없는 도구(empty_recycle_bin 등)에 쓴다.</summary>
        public const string Any = "*";

        readonly string _file;
        readonly JarvisStoreFile _store;   // 원자적 쓰기·깨진 파일 격리(D25) — 확인 기억은 빈 목록이 안전 쪽이라 .bak 사본에서 되살리지 않는다
        readonly object _gate = new object();
        readonly List<ConfirmAllowEntry> _entries = new List<ConfirmAllowEntry>();

        /// <summary>파일 경로를 받아 즉시 읽어 들인다(없거나 깨졌으면 빈 목록 — 깨진 원본은 .corrupt 사본으로 옮긴다). file이 null이면 메모리 전용.</summary>
        public JarvisConfirmAllow(string file) { _file = file; _store = new JarvisStoreFile(file); lock (_gate) Load(); }

        /// <summary>기억한 건수(설정 탭 표시).</summary>
        public int Count { get { lock (_gate) return _entries.Count; } }
        /// <summary>오래된 순 스냅샷(복사본).</summary>
        public IReadOnlyList<ConfirmAllowEntry> All { get { lock (_gate) return _entries.ToArray(); } }

        /// <summary>
        /// 기억할 수 있는 위험 그룹인가 — app_exit(되돌릴 수 없음)·unknown(판정 실패)·없음은 불가.
        /// 전원·강제 종료(power·force_kill)도 기억 대상에서 뺀다(결정 G5): 끄기·절전·프로세스 강제 종료는 한 번
        /// "다시 묻지 않기"로 넘기면 이후 같은 동작이 말없이 실행돼 되돌릴 수 없으므로, 매번 확인한다.
        /// </summary>
        public static bool CanRememberGroup(string group)
            => !string.IsNullOrEmpty(group) && group != JarvisRiskGroups.AppExit && group != "unknown"
               && group != JarvisRiskGroups.Power && group != JarvisRiskGroups.ForceKill;

        /// <summary>
        /// 도구별 "대상" — 같은 대상이면 같은 확인이라고 볼 수 있는 인자. 표에 없는 도구는 "*"(도구 전체).
        /// 스크립트·명령은 공백을 정리한 뒤 SHA-1 — 한 글자만 달라도 다시 묻는다.
        /// </summary>
        public static string TargetOf(string tool, ToolArgs a)
        {
            a = a ?? new ToolArgs(null);
            var t = TargetCore(tool, a);
            return string.IsNullOrEmpty(t) ? Any : t;
        }

        /// <summary>
        /// 위험을 만드는 인자가 전부 키에 들어가야 한다(리뷰 2026-09-11 C1) — launch_app의 위험은 이름이 아니라
        /// 인자(셸 호스트+인자, 탐색기+실행 파일)에서 오므로 인자 해시를 붙이고, open_with는 앱, register_alias는
        /// 대상, routine은 action, 입력 도구는 창+내용/키까지 키에 넣는다. 그래야 "이 대상만"이라는 버튼 문구가 참이다.
        /// </summary>
        static string TargetCore(string tool, ToolArgs a)
        {
            switch (tool)
            {
                case "launch_app":
                {
                    var name = Norm(a.GetString("name_or_path"));
                    var args = a.GetString("args");
                    return string.IsNullOrWhiteSpace(args) ? name : name + "|sha1:" + Hash(args);
                }
                case "open_with": return Norm(a.GetString("path")) + "|" + Norm(a.GetString("app"));
                case "open_path": case "play_file": case "move_to_recycle_bin":
                case "write_text_file": case "set_wallpaper": case "save_screenshot":
                case "view_file":   // 그림 보여 주기(S9) — 파일 단위
                    return Norm(a.GetString("path"));
                case "copy": case "move": case "zip": return Norm(a.GetString("dst"));
                // rename은 부록 S4로 확인 대상이 됐다 — 원래 경로와 새 이름이 함께 위험을 정한다(같은 파일이라도 다른 새 이름이면 다시 묻는다).
                case "rename": return Norm(a.GetString("path")) + "|" + Norm(a.GetString("new_name"));
                case "unzip": return Norm(a.GetString("dst") ?? a.GetString("src"));
                case "close_app": return Norm(a.GetString("name"));
                case "kill_process": return Norm(a.GetString("name_or_pid"));
                case "run_powershell": return "sha1:" + Hash(a.GetString("script"));
                case "run_command": return "sha1:" + Hash(a.GetString("cmd"));
                case "power": return Norm(a.GetString("action"));
                case "mascot":
                {
                    var act = Norm(a.GetString("action"));
                    var val = a.GetString("value");
                    return string.IsNullOrWhiteSpace(val) ? act : act + ":" + Norm(val);
                }
                // 입력 보조 — 창만으로는 "무엇을 치는지"가 빠진다. 창 + 정확한 내용/키.
                case "type_text": return WindowKey(a) + "|sha1:" + Hash(a.GetString("text"));
                case "send_hotkey": return WindowKey(a) + "|" + Norm(a.GetString("keys")).ToLowerInvariant();
                case "press_key": return Norm(a.GetString("key")).ToLowerInvariant();
                case "register_alias": return Norm(a.GetString("name")) + "|" + Norm(a.GetString("target"));
                case "routine": return Norm(a.GetString("action")).ToLowerInvariant() + ":" + Norm(a.GetString("name"));
                default: return Any;
            }
        }

        /// <summary>입력 도구의 창 부분 키 — window 인자가 없으면 "*"(활성 창).</summary>
        static string WindowKey(ToolArgs a) => string.IsNullOrWhiteSpace(a.GetString("window")) ? Any : Norm(a.GetString("window"));

        /// <summary>이 (도구, 인자의 대상)이 기억돼 있는가 — 디스패처가 확인 패널을 띄우기 전에 본다. 대소문자 무시.</summary>
        public bool IsAllowed(string tool, ToolArgs args)
        {
            if (string.IsNullOrEmpty(tool)) return false;
            var target = TargetOf(tool, args);
            lock (_gate)
                return _entries.Exists(e => string.Equals(e.Tool, tool, StringComparison.OrdinalIgnoreCase)
                                            && string.Equals(e.Target, target, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>기억 추가(같은 도구·대상은 갱신). 상한을 넘으면 가장 오래된 것부터 지운다.</summary>
        public ConfirmAllowEntry Add(string tool, ToolArgs args, string group)
        {
            if (string.IsNullOrEmpty(tool)) return null;
            var e = new ConfirmAllowEntry { Tool = tool, Target = TargetOf(tool, args), Group = group ?? "", Added = DateTime.Now };
            lock (_gate)
            {
                // 기동 때 못 읽었으면(잠김) 첫 변경 직전에 한 번 다시 읽어 그 위에 더한다(검토 사소 5).
                if (_store.TakeRetryRead()) Load();
                _entries.RemoveAll(x => string.Equals(x.Tool, tool, StringComparison.OrdinalIgnoreCase)
                                        && string.Equals(x.Target, e.Target, StringComparison.OrdinalIgnoreCase));
                _entries.Add(e);
                while (_entries.Count > Max) _entries.RemoveAt(0);
                Save();
            }
            return e;
        }

        /// <summary>전부 잊고 파일도 비운다(설정 탭 "지우기").</summary>
        public void Clear()
        {
            lock (_gate)
            {
                // 기동 때 못 읽었으면(잠김) 한 번 다시 읽어 둔다 — 읽히면 원본을 .bak으로 남기지 않고 바로 비운다(검토 사소 5와 같은 규칙).
                if (_store.TakeRetryRead()) Load();
                _entries.Clear();
                Save();
            }
        }

        /// <summary>탭·로그 표시용 — "launch_app(chrome)", "run_powershell(sha1:3f2a…)".</summary>
        public static string Describe(ConfirmAllowEntry e)
        {
            if (e == null) return "";
            var t = e.Target ?? "";
            if (t.Length > 24) t = t.Substring(0, 24) + "…";
            return e.Tool + "(" + t + ")";
        }

        /// <summary>null 방어 + 앞뒤 공백 제거(대상 키의 기본 정규화).</summary>
        static string Norm(string s) => (s ?? "").Trim();

        /// <summary>연속 공백을 한 칸으로, 앞뒤 공백 제거 — 들여쓰기·줄 끝 공백 차이로 다시 묻지 않게.</summary>
        public static string NormalizeScript(string script)
        {
            var s = (script ?? "").Trim();
            var sb = new StringBuilder(s.Length);
            bool ws = false;
            foreach (var ch in s)
            {
                if (char.IsWhiteSpace(ch)) { if (!ws) sb.Append(' '); ws = true; }
                else { sb.Append(ch); ws = false; }
            }
            return sb.ToString();
        }

        /// <summary>스크립트·명령의 식별 해시 — NormalizeScript 뒤 SHA-1 앞 8바이트(16 hex). 보안용이 아니라 "같은 내용인가" 대조용.</summary>
        public static string Hash(string script)
        {
            var bytes = Encoding.UTF8.GetBytes(NormalizeScript(script));
            using (var sha = SHA1.Create())
            {
                var h = sha.ComputeHash(bytes);
                var sb = new StringBuilder(16);
                for (int i = 0; i < 8; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }

        // ── 영속 ────────────────────────────────────────────────────────────
        /// <summary>파일에서 읽는다(락을 잡은 채로만 부른다). 항목 하나가 이상하면 그 항목만 건너뛰고, 파일 전체가 깨졌으면 빈 목록으로 시작한다
        /// (원본은 JarvisStoreFile이 .corrupt 사본으로 옮긴다 — 묻는 쪽으로 돌아가는 것이 안전하므로 되살리지 않는다).</summary>
        void Load()
        {
            _entries.Clear();
            try
            {
                if (!(_store.ReadList() is List<object> root)) return;
                foreach (var item in root)
                {
                    if (!(item is Dictionary<string, object> o)) continue;
                    if (!(o.TryGetValue("tool", out var tv) && tv is string tool) || tool.Length == 0) continue;
                    if (!(o.TryGetValue("target", out var gv) && gv is string target)) continue;
                    var e = new ConfirmAllowEntry { Tool = tool, Target = target, Group = o.TryGetValue("group", out var grp) ? grp as string ?? "" : "" };
                    if (o.TryGetValue("added", out var av) && av is string s
                        && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var added)) e.Added = added;
                    _entries.Add(e);
                }
                while (_entries.Count > Max) _entries.RemoveAt(0);
            }
            catch (Exception) { _entries.Clear(); }
        }

        /// <summary>락을 잡은 채로만 부른다. 쓰기는 임시 파일 → 교체(원자적). 실패해도 메모리 상태는 살려둔다(JarvisStoreFile이 예외를 삼킨다).</summary>
        void Save()
        {
            if (string.IsNullOrEmpty(_file)) return;
            var list = new List<object>();
            foreach (var e in _entries)
                list.Add(new Dictionary<string, object>
                {
                    ["tool"] = e.Tool, ["target"] = e.Target, ["group"] = e.Group ?? "",
                    ["added"] = e.Added.ToString("o", CultureInfo.InvariantCulture),
                });
            _store.WriteList(list);
        }
    }
}

// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/IJarvisTool.cs
// 클라이언트 도구 계약 — 도구 인터페이스(IJarvisTool)·인자 읽기 헬퍼(ToolArgs)·실행 결과(ToolOutcome).
// 구현체는 Tools/ 폴더(ToolBase 파생), 호출자는 JarvisDispatcher(ExecuteAsync)와 루틴 러너.
// EN: Contract for client-side Jarvis tools: the IJarvisTool interface, lenient argument reader (ToolArgs)
//     and the result type (ToolOutcome, with optional undo). Implemented under Tools/, driven by JarvisDispatcher.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis
{
    /// <summary>도구 인자(서버 args_json 파싱 결과) 읽기 헬퍼 — 모델이 타입을 섞어 보내도(숫자 문자열 등) 관대하게 읽는다.</summary>
    public sealed class ToolArgs
    {
        readonly Dictionary<string, object> _d;
        /// <summary>파싱된 인자 딕셔너리를 감싼다. null이면 빈 인자로 취급한다.</summary>
        public ToolArgs(Dictionary<string, object> d) { _d = d ?? new Dictionary<string, object>(); }
        /// <summary>인자 키 개수.</summary>
        public int Count => _d.Count;
        /// <summary>키가 있고 값이 null이 아닌가.</summary>
        public bool Has(string key) => _d.TryGetValue(key, out var v) && v != null;
        /// <summary>변환 없이 원본 값(Dictionary/List/string/double/bool) — 없으면 null.</summary>
        public object Raw(string key) => _d.TryGetValue(key, out var v) ? v : null;
        /// <summary>인자 키 열거(요약·확인 문구 생성용).</summary>
        public IEnumerable<string> Keys => _d.Keys;
        /// <summary>원본 인자의 얕은 사본. 저장 경계(JarvisRecentCalls·RoutineStore)에서 JSON 왕복으로 깊은 복사를 다시 하므로 여기서는 얕아도 된다.</summary>
        public Dictionary<string, object> ToDictionary() => new Dictionary<string, object>(_d);

        /// <summary>문자열 인자 — 숫자·불리언은 문자열로 바꾸고, 객체·배열은 JSON 텍스트로 준다. 없거나 null이면 def.</summary>
        public string GetString(string key, string def = null)
        {
            if (!_d.TryGetValue(key, out var v) || v == null) return def;
            if (v is string s) return s;
            if (v is double d) return NumberToString(d);
            if (v is bool b) return b ? "true" : "false";
            return JarvisJson.Write(v);
        }

        /// <summary>정수 인자 — 숫자 또는 숫자 문자열을 반올림해 읽는다. NaN·타입 불일치는 def, int 범위를 넘으면 포화.</summary>
        public int GetInt(string key, int def = 0)
        {
            if (!_d.TryGetValue(key, out var v) || v == null) return def;
            double d;
            if (v is double dd) d = dd;
            else if (v is string s && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var p)) d = p;
            else return def;
            if (double.IsNaN(d)) return def;
            if (d >= int.MaxValue) return int.MaxValue;
            if (d <= int.MinValue) return int.MinValue;
            return (int)Math.Round(d);
        }

        /// <summary>불리언 인자 — "true"/"false" 문자열과 숫자(0이 아니면 true)도 받는다.</summary>
        public bool GetBool(string key, bool def = false)
        {
            if (!_d.TryGetValue(key, out var v) || v == null) return def;
            if (v is bool b) return b;
            if (v is string s) return bool.TryParse(s, out var pb) ? pb : def;
            if (v is double d) return d != 0;
            return def;
        }

        /// <summary>문자열 배열 인자 — 배열이면 요소를 문자열화하고, 문자열 하나면 1개짜리 목록으로. 없으면 빈 목록.</summary>
        public List<string> GetStringList(string key)
        {
            var list = new List<string>();
            if (!_d.TryGetValue(key, out var v) || v == null) return list;
            if (v is List<object> items)
            {
                foreach (var it in items)
                    list.Add(it is string s ? s : it == null ? "" : it is double d ? NumberToString(d) : it is bool b ? (b ? "true" : "false") : it.ToString());
            }
            else if (v is string one) list.Add(one);
            return list;
        }

        /// <summary>정수값 double은 "3"처럼(소수점 없이), 그 외는 불변 문화권 표기로.</summary>
        static string NumberToString(double d)
            => Math.Abs(d) < 1e15 && d == Math.Floor(d) ? ((long)d).ToString(CultureInfo.InvariantCulture) : d.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>도구 실행 결과. Output은 모델이 읽을 텍스트(≤2000자 — 디스패처가 자른다).
    /// Undo가 있으면 디스패처가 JarvisUndoJournal에 넣어 undo_last가 되돌릴 수 있다(성공 결과에만 의미 있음).</summary>
    public sealed class ToolOutcome
    {
        /// <summary>성공 여부 · 모델이 읽을 출력 텍스트 · 실패 시 오류 코드(not_supported, timeout 등 — 서버가 분기한다).</summary>
        public bool Ok; public string Output; public string Error;
        /// <summary>사람이 읽을 되돌리기 설명("이름 변경: a.txt → b.txt"). list_undo·undo_last 보고에 쓴다.</summary>
        public string UndoDescription;
        /// <summary>역연산. 전제 조건이 어긋나면 Failure("undo_stale", …)를 돌려준다. null = 되돌릴 수 없는 작업.</summary>
        public Func<Task<ToolOutcome>> Undo;
        /// <summary>성공 결과(null 출력은 빈 문자열로).</summary>
        public static ToolOutcome Success(string output) => new ToolOutcome { Ok = true, Output = output ?? "" };
        /// <summary>실패 결과 — error는 코드, output은 사람이 읽을 상세(선택).</summary>
        public static ToolOutcome Failure(string error, string output = null) => new ToolOutcome { Ok = false, Error = error, Output = output };
        /// <summary>이 환경에서 지원하지 않는 동작(코드 not_supported) — 되는 척하지 않고 이유를 모델에 알린다.</summary>
        public static ToolOutcome NotSupported(string why) => Failure("not_supported", why);
        /// <summary>되돌리기 정보를 붙여 자기 자신을 돌려준다(체이닝용).</summary>
        public ToolOutcome WithUndo(string description, Func<Task<ToolOutcome>> undo) { UndoDescription = description; Undo = undo; return this; }
    }

    /// <summary>클라이언트 도구 1개. 이름은 서버 카탈로그(Core/ai/jarvis_tools.py)와 같아야 한다.</summary>
    public interface IJarvisTool
    {
        /// <summary>도구 이름 — 서버 tool_request.name과 레지스트리 키. 카탈로그와 글자 그대로 같아야 한다.</summary>
        string Name { get; }
        /// <summary>서버 카테고리(app/window/system/display/file/web/shell/media/input/timer/clipboard/notes/screen/self/network) — 설정의 allow_* 대조용.</summary>
        string Category { get; }
        /// <summary>
        /// 인자에 따른 로컬 위험 그룹(null=안전). 예: write_text_file은 대상이 존재하면 "file_overwrite".
        /// 예외를 던지면 안 된다 — I/O 오류 등은 구현 내부에서 잡아, 안전 쪽이 아니라 위험 그룹 쪽으로
        /// 판정한다(확인을 건너뛰는 것보다 한 번 더 묻는 편이 낫다). 디스패처 호출 스레드(메인스레드일 수 있음)에서
        /// 동기 호출되므로 파일 존재 확인 정도로 빠르게 끝나야 한다.
        /// </summary>
        string RiskGroup(ToolArgs args);
        /// <summary>Unity 메인스레드에서 실행해야 하는가(UI·Texture·Application API 등). false면 스레드풀.</summary>
        bool NeedsMainThread { get; }
        /// <summary>
        /// 실행 본체. 디스패처가 NeedsMainThread에 따라 메인스레드 또는 스레드풀에서 부르고 타임아웃을 건다.
        /// ct는 타임아웃·새 채팅 인터럽트로 취소된다 — 예외를 던지면 디스패처가 "exception: …"로 보고하므로
        /// 예상 가능한 실패는 Failure로 돌려주는 편이 낫다.
        /// </summary>
        Task<ToolOutcome> RunAsync(ToolArgs args, IJarvisHost host, CancellationToken ct);
    }
}

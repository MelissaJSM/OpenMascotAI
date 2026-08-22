using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace OpenMascotAI.Jarvis
{
    /// <summary>
    /// <see cref="JarvisJson"/> 파싱·직렬화 중 발생하는 오류(문법 오류, 중첩 깊이 초과 등)를 나타낸다.
    /// </summary>
    public sealed class JarvisJsonException : Exception
    {
        public JarvisJsonException(string message) : base(message) { }
    }

    /// <summary>
    /// 의존성 없는 소형 JSON 리더/라이터. JsonUtility는 Dictionary·자유 형식 객체를 못 읽으므로
    /// 서버의 tool_request.args_json(자유 형식 인자)과 도구 출력(객체/배열)을 여기로 다룬다.
    /// Parse 결과: object → Dictionary&lt;string,object&gt;, array → List&lt;object&gt;, string, double, bool, null.
    /// </summary>
    public static class JarvisJson
    {
        /// <summary>
        /// 읽기/쓰기 모두에 적용되는 최대 중첩 깊이(객체/배열). 이 값을 넘으면
        /// <see cref="JarvisJsonException"/>을 던져 스택 오버플로우를 방지한다.
        /// </summary>
        public const int MaxDepth = 64;

        /// <summary>
        /// JSON 문자열을 파싱한다. 객체는 <see cref="Dictionary{TKey, TValue}"/>(string, object),
        /// 배열은 <see cref="List{T}"/>(object), 그 외 string/double/bool/null로 반환한다.
        /// 문법 오류이거나 중첩 깊이가 <see cref="MaxDepth"/>를 초과하면 <see cref="JarvisJsonException"/>을 던진다.
        /// </summary>
        public static object Parse(string json)
        {
            if (json == null) throw new JarvisJsonException("null");
            var r = new Reader(json);
            r.SkipWs();
            var v = r.ReadValue();
            r.SkipWs();
            if (!r.End) throw new JarvisJsonException($"trailing characters at {r.Pos}");
            return v;
        }

        /// <summary>
        /// JSON 문자열을 파싱해 최상위 값이 객체일 때만 <paramref name="obj"/>에 담아 true를 반환한다.
        /// 파싱 실패이거나 최상위 값이 객체가 아니면 false를 반환하며 예외를 던지지 않는다.
        /// </summary>
        public static bool TryParseObject(string json, out Dictionary<string, object> obj)
        {
            obj = null;
            try { obj = Parse(json) as Dictionary<string, object>; } catch (JarvisJsonException) { }
            return obj != null;
        }

        /// <summary>
        /// 값을 JSON 문자열로 직렬화한다. 중첩 깊이가 <see cref="MaxDepth"/>를 초과하면
        /// <see cref="JarvisJsonException"/>을 던진다.
        /// </summary>
        public static string Write(object value)
        {
            var sb = new StringBuilder();
            // depth 1부터 시작 — Reader가 최상위 컨테이너 진입 시 _depth를 1로 올리는 것과 대칭.
            // 그래야 읽기/쓰기 모두 정확히 MaxDepth(64)단계까지 허용하고 65에서 던진다.
            WriteValue(sb, value, 1);
            return sb.ToString();
        }

        // ── Writer ──────────────────────────────────────────────────────────
        static void WriteValue(StringBuilder sb, object v, int depth)
        {
            if (depth > MaxDepth) throw new JarvisJsonException("nesting too deep");
            switch (v)
            {
                case null: sb.Append("null"); break;
                case string s: WriteString(sb, s); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case int i: sb.Append(i.ToString(CultureInfo.InvariantCulture)); break;
                case long l: sb.Append(l.ToString(CultureInfo.InvariantCulture)); break;
                case float f: WriteFloat(sb, f); break;
                case double d: WriteNumber(sb, d); break;
                case Dictionary<string, object> o:
                    sb.Append('{'); bool first = true;
                    foreach (var kv in o)
                    {
                        if (!first) sb.Append(','); first = false;
                        WriteString(sb, kv.Key); sb.Append(':'); WriteValue(sb, kv.Value, depth + 1);
                    }
                    sb.Append('}'); break;
                case IEnumerable<object> list:
                    sb.Append('['); bool f1 = true;
                    foreach (var item in list) { if (!f1) sb.Append(','); f1 = false; WriteValue(sb, item, depth + 1); }
                    sb.Append(']'); break;
                default: WriteString(sb, v.ToString()); break;
            }
        }

        // -0.0 → "0"으로 부호가 사라지는 것은 의도된 동작이다(도구 인자·응답에서 음수 0을 구분할 필요가 없음).
        static void WriteFloat(StringBuilder sb, float f)
        {
            if (float.IsNaN(f) || float.IsInfinity(f)) { sb.Append("null"); return; }
            if (Math.Abs(f) < 1e15f && f == MathF.Floor(f)) sb.Append(((long)f).ToString(CultureInfo.InvariantCulture));
            else sb.Append(f.ToString("R", CultureInfo.InvariantCulture));
        }

        static void WriteNumber(StringBuilder sb, double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) { sb.Append("null"); return; }
            if (Math.Abs(d) < 1e15 && d == Math.Floor(d)) sb.Append(((long)d).ToString(CultureInfo.InvariantCulture));
            else sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
        }

        static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        // ── Reader ──────────────────────────────────────────────────────────
        sealed class Reader
        {
            readonly string _s; public int Pos;
            int _depth;
            public Reader(string s) { _s = s; }
            public bool End => Pos >= _s.Length;
            char Cur => _s[Pos];

            public void SkipWs() { while (!End && (Cur == ' ' || Cur == '\t' || Cur == '\n' || Cur == '\r')) Pos++; }

            public object ReadValue()
            {
                if (End) throw new JarvisJsonException("unexpected end");
                char c = Cur;
                if (c == '{') return ReadObject();
                if (c == '[') return ReadArray();
                if (c == '"') return ReadString();
                if (c == 't') { Expect("true"); return true; }
                if (c == 'f') { Expect("false"); return false; }
                if (c == 'n') { Expect("null"); return null; }
                if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber();
                throw new JarvisJsonException($"unexpected '{c}' at {Pos}");
            }

            void Expect(string word)
            {
                if (Pos + word.Length > _s.Length || string.CompareOrdinal(_s, Pos, word, 0, word.Length) != 0) throw new JarvisJsonException($"bad literal at {Pos}");
                Pos += word.Length;
            }

            Dictionary<string, object> ReadObject()
            {
                if (++_depth > MaxDepth) throw new JarvisJsonException("nesting too deep");
                try
                {
                    var o = new Dictionary<string, object>();
                    Pos++; SkipWs();
                    if (!End && Cur == '}') { Pos++; return o; }
                    while (true)
                    {
                        SkipWs();
                        if (End || Cur != '"') throw new JarvisJsonException($"expected key at {Pos}");
                        var key = ReadString();
                        SkipWs();
                        if (End || Cur != ':') throw new JarvisJsonException($"expected ':' at {Pos}");
                        Pos++; SkipWs();
                        o[key] = ReadValue();
                        SkipWs();
                        if (End) throw new JarvisJsonException("unterminated object");
                        if (Cur == ',') { Pos++; continue; }
                        if (Cur == '}') { Pos++; return o; }
                        throw new JarvisJsonException($"expected ',' or '}}' at {Pos}");
                    }
                }
                finally { _depth--; }
            }

            List<object> ReadArray()
            {
                if (++_depth > MaxDepth) throw new JarvisJsonException("nesting too deep");
                try
                {
                    var a = new List<object>();
                    Pos++; SkipWs();
                    if (!End && Cur == ']') { Pos++; return a; }
                    while (true)
                    {
                        SkipWs();
                        a.Add(ReadValue());
                        SkipWs();
                        if (End) throw new JarvisJsonException("unterminated array");
                        if (Cur == ',') { Pos++; continue; }
                        if (Cur == ']') { Pos++; return a; }
                        throw new JarvisJsonException($"expected ',' or ']' at {Pos}");
                    }
                }
                finally { _depth--; }
            }

            string ReadString()
            {
                Pos++; // opening quote
                var sb = new StringBuilder();
                while (true)
                {
                    if (End) throw new JarvisJsonException("unterminated string");
                    char c = Cur; Pos++;
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (End) throw new JarvisJsonException("bad escape");
                    char e = Cur; Pos++;
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (Pos + 4 > _s.Length) throw new JarvisJsonException("bad \\u escape");
                            try
                            {
                                sb.Append((char)int.Parse(_s.Substring(Pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            }
                            catch (FormatException)
                            {
                                throw new JarvisJsonException($"bad \\u escape at {Pos}");
                            }
                            Pos += 4; break;
                        default: throw new JarvisJsonException($"bad escape '\\{e}'");
                    }
                }
            }

            double ReadNumber()
            {
                int start = Pos;
                if (Cur == '-') Pos++;
                while (!End && ((Cur >= '0' && Cur <= '9') || Cur == '.' || Cur == 'e' || Cur == 'E' || Cur == '+' || Cur == '-')) Pos++;
                var text = _s.Substring(start, Pos - start);
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
                    throw new JarvisJsonException($"bad number '{text}' at {start}");
                return d;
            }
        }
    }
}

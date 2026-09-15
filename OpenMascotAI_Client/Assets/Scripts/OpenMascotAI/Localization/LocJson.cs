using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace OpenMascotAI.Localization
{
    /// <summary>번역 표 JSON(<c>{"entries":[{"ko","en","ctx"}]}</c>) 최소 파서. 이 어셈블리는 UnityEngine을 참조하지 않아
    /// JsonUtility를 못 쓴다(엔진 비참조 어셈블리 Intro·Audio도 Loc를 쓴다). 일반 JSON 문법을 받고 entries만 꺼낸다.</summary>
    internal static class LocJson
    {
        internal readonly struct Entry
        {
            public readonly string Ko, En, Ctx;
            public Entry(string ko, string en, string ctx) { Ko = ko; En = en; Ctx = ctx; }
        }

        public static bool TryParseEntries(string json, out List<Entry> entries, out string error)
        {
            entries = new List<Entry>();
            error = null;
            if (string.IsNullOrEmpty(json)) { error = "empty table"; return false; }
            try
            {
                var p = new Parser(json);
                object root = p.ReadValue();
                p.SkipWhitespace();
                if (!p.AtEnd) throw new FormatException("값 뒤에 남은 문자 @" + p.Position);
                if (!(root is Dictionary<string, object> obj) || !obj.TryGetValue("entries", out var raw)
                    || !(raw is List<object> list))
                {
                    error = "no entries array";   // 진단 문자열은 영어 — 화면 문구가 아니고, 한국어면 감싸기 게이트가 잡는다
                    return false;
                }
                foreach (var item in list)
                    if (item is Dictionary<string, object> e)
                        entries.Add(new Entry(Str(e, "ko"), Str(e, "en"), Str(e, "ctx")));
                return true;
            }
            catch (Exception ex) when (ex is FormatException || ex is OverflowException)
            {
                entries.Clear();
                error = ex.Message;
                return false;
            }
        }

        static string Str(Dictionary<string, object> o, string key)
            => o.TryGetValue(key, out var v) && v is string s ? s : "";

        sealed class Parser
        {
            readonly string _s;
            int _i;

            public Parser(string s) { _s = s; }
            public bool AtEnd => _i >= _s.Length;
            public int Position => _i;

            public void SkipWhitespace()
            {
                while (_i < _s.Length && (_s[_i] == ' ' || _s[_i] == '\t' || _s[_i] == '\n' || _s[_i] == '\r' || _s[_i] == '\uFEFF'))
                    _i++;
            }

            public object ReadValue()
            {
                SkipWhitespace();
                if (AtEnd) throw new FormatException("값이 필요함");
                switch (_s[_i])
                {
                    case '{': return ReadObject();
                    case '[': return ReadArray();
                    case '"': return ReadString();
                    case 't': Expect("true"); return true;
                    case 'f': Expect("false"); return false;
                    case 'n': Expect("null"); return null;
                    default: return ReadNumber();
                }
            }

            Dictionary<string, object> ReadObject()
            {
                var obj = new Dictionary<string, object>();
                _i++;
                SkipWhitespace();
                if (Peek('}')) { _i++; return obj; }
                while (true)
                {
                    SkipWhitespace();
                    if (!Peek('"')) throw new FormatException("키 문자열이 필요함 @" + _i);
                    string key = ReadString();
                    SkipWhitespace();
                    if (!Peek(':')) throw new FormatException("':' 필요 @" + _i);
                    _i++;
                    obj[key] = ReadValue();
                    SkipWhitespace();
                    if (Peek(',')) { _i++; continue; }
                    if (Peek('}')) { _i++; return obj; }
                    throw new FormatException("',' 또는 '}' 필요 @" + _i);
                }
            }

            List<object> ReadArray()
            {
                var list = new List<object>();
                _i++;
                SkipWhitespace();
                if (Peek(']')) { _i++; return list; }
                while (true)
                {
                    list.Add(ReadValue());
                    SkipWhitespace();
                    if (Peek(',')) { _i++; continue; }
                    if (Peek(']')) { _i++; return list; }
                    throw new FormatException("',' 또는 ']' 필요 @" + _i);
                }
            }

            string ReadString()
            {
                _i++;   // 여는 따옴표
                var sb = new StringBuilder();
                while (true)
                {
                    if (AtEnd) throw new FormatException("닫히지 않은 문자열");
                    char c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (AtEnd) throw new FormatException("잘린 이스케이프");
                    char e = _s[_i++];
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
                            if (_i + 4 > _s.Length) throw new FormatException("잘린 \\u 이스케이프");
                            sb.Append((char)int.Parse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            _i += 4;
                            break;
                        default: throw new FormatException("알 수 없는 이스케이프 \\" + e);
                    }
                }
            }

            object ReadNumber()
            {
                int start = _i;
                while (_i < _s.Length && "+-0123456789.eE".IndexOf(_s[_i]) >= 0) _i++;
                if (_i == start) throw new FormatException("알 수 없는 문자 '" + _s[_i] + "' @" + _i);
                return double.Parse(_s.Substring(start, _i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
            }

            void Expect(string word)
            {
                if (_i + word.Length > _s.Length || string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0)
                    throw new FormatException("'" + word + "' 필요 @" + _i);
                _i += word.Length;
            }

            bool Peek(char c) => _i < _s.Length && _s[_i] == c;
        }
    }
}

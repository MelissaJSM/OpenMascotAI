// ──────────────────────────────────────────────────────────────────────────────
// Localization/LocJson.cs
// 번역 표 JSON의 자체 파서 — LocTable.TryParse만 부른다. 엔진 비참조 어셈블리라 JsonUtility를 못 써서
// 일반 JSON 문법(객체·배열·문자열·수·리터럴)을 재귀 하강으로 읽고 entries 배열만 꺼낸다.
// EN: Minimal recursive-descent JSON parser for the translation table; used only by LocTable.TryParse
//     because this engine-free assembly cannot reference JsonUtility.
// ──────────────────────────────────────────────────────────────────────────────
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
        /// <summary>표의 한 항목 — 원문(Ko)·번역(En)·문맥(Ctx). 없는 필드는 빈 문자열.</summary>
        internal readonly struct Entry
        {
            /// <summary>원문·번역·문맥 — JSON 키 "ko"/"en"/"ctx" 그대로.</summary>
            public readonly string Ko, En, Ctx;
            /// <summary>세 필드를 그대로 담는다.</summary>
            public Entry(string ko, string en, string ctx) { Ko = ko; En = en; Ctx = ctx; }
        }

        /// <summary>표 JSON 전체를 읽어 entries 배열의 객체들을 Entry로 모은다. 빈 입력·문법 오류·entries 누락이면 false에
        /// error(영어 진단 문자열 또는 예외 메시지). 항목 안에 문자열이 아닌 값은 빈 문자열로 취급한다.</summary>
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

        /// <summary>객체의 key 값이 문자열이면 그 값, 없거나 다른 형이면 "".</summary>
        static string Str(Dictionary<string, object> o, string key)
            => o.TryGetValue(key, out var v) && v is string s ? s : "";

        /// <summary>재귀 하강 JSON 리더 — 객체는 Dictionary, 배열은 List, 수는 double, 리터럴은 bool/null로 돌려준다.
        /// 문법 오류는 FormatException(위치 포함)으로 던지고 TryParseEntries가 받는다. 인스턴스는 입력 하나에 1회용.</summary>
        sealed class Parser
        {
            readonly string _s;
            int _i;   // 현재 읽기 위치(다음에 볼 문자의 인덱스)

            /// <summary>입력 문자열 위치 0에서 시작한다.</summary>
            public Parser(string s) { _s = s; }
            /// <summary>입력을 다 읽었는가.</summary>
            public bool AtEnd => _i >= _s.Length;
            /// <summary>현재 읽기 위치 — 오류 메시지의 "@인덱스"용.</summary>
            public int Position => _i;

            /// <summary>공백·탭·줄바꿈·BOM을 건너뛴다.</summary>
            public void SkipWhitespace()
            {
                while (_i < _s.Length && (_s[_i] == ' ' || _s[_i] == '\t' || _s[_i] == '\n' || _s[_i] == '\r' || _s[_i] == '\uFEFF'))
                    _i++;
            }

            /// <summary>현재 위치의 값 하나를 읽는다 — 첫 글자로 형을 정해 객체/배열/문자열/리터럴/수로 분기.</summary>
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

            /// <summary>'{'에서 시작해 "키": 값 쌍을 닫는 '}'까지 읽는다. 같은 키가 겹치면 뒤의 값이 이긴다.</summary>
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

            /// <summary>'['에서 시작해 값들을 닫는 ']'까지 읽는다.</summary>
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

            /// <summary>'"'에서 시작하는 문자열을 이스케이프(\" \\ \/ \b \f \n \r \t, 4자리 hex)까지 풀어 읽는다. 닫는 따옴표가 없으면 예외.</summary>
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

            /// <summary>수 리터럴을 double로 읽는다(부호·소수·지수 허용). 수 문자가 하나도 없으면 "알 수 없는 문자" 예외.</summary>
            object ReadNumber()
            {
                int start = _i;
                while (_i < _s.Length && "+-0123456789.eE".IndexOf(_s[_i]) >= 0) _i++;
                if (_i == start) throw new FormatException("알 수 없는 문자 '" + _s[_i] + "' @" + _i);
                return double.Parse(_s.Substring(start, _i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
            }

            /// <summary>현재 위치에 word(true/false/null)가 그대로 있어야 한다 — 있으면 건너뛰고, 아니면 예외.</summary>
            void Expect(string word)
            {
                if (_i + word.Length > _s.Length || string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0)
                    throw new FormatException("'" + word + "' 필요 @" + _i);
                _i += word.Length;
            }

            /// <summary>현재 문자가 c인가(소비하지 않음). 끝이면 false.</summary>
            bool Peek(char c) => _i < _s.Length && _s[_i] == c;
        }
    }
}

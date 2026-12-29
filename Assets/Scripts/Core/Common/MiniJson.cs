using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DesktopSchedule.Core.Common
{
    /// <summary>
    /// 엔진 없이 쓰는 작은 JSON 읽기·쓰기. 모양이 정해지지 않은 응답(AI 답, 외부 API)을 읽을 때 씁니다.
    /// </summary>
    /// <remarks>
    /// 읽은 결과는 객체 → Dictionary&lt;string, object&gt;, 배열 → List&lt;object&gt;, 숫자 → double, 문자열, bool, null 입니다.
    /// 잘못된 JSON 이면 FormatException 을 던집니다. TryParse 는 던지지 않습니다.
    /// </remarks>
    public static class MiniJson
    {
        #region Public API - Read

        public static object Parse(string json)
        {
            if (json == null)
            {
                throw new ArgumentNullException(nameof(json));
            }

            Reader reader = new Reader(json);
            object value = reader.ReadValue();
            reader.SkipSpaces();
            if (reader.IsEnd == false)
            {
                throw new FormatException("JSON 뒤에 남은 글자가 있다.");
            }

            return value;
        }

        public static bool TryParse(string json, out object value)
        {
            try
            {
                value = Parse(json);
                return true;
            }
            catch (Exception)
            {
                value = null;
                return false;
            }
        }

        /// <summary>
        /// 글 안에서 첫 JSON 객체({ … })를 찾아 읽습니다. AI 답처럼 앞뒤에 설명이나 ```json 울타리가 붙은 글에 씁니다.
        /// </summary>
        public static bool TryParseEmbeddedObject(string text, out Dictionary<string, object> value)
        {
            value = null;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            int start = text.IndexOf('{');
            while (start >= 0)
            {
                int end = FindObjectEnd(text, start);
                if (end > start && TryParse(text.Substring(start, end - start + 1), out object parsed) && parsed is Dictionary<string, object> map)
                {
                    value = map;
                    return true;
                }

                start = text.IndexOf('{', start + 1);
            }

            return false;
        }

        /// <summary>경로를 따라 값을 꺼냅니다. 문자열은 키, 정수는 배열 위치. 없으면 null.</summary>
        public static object Get(object root, params object[] path)
        {
            object current = root;
            for (int i = 0; i < path.Length && current != null; i++)
            {
                if (path[i] is string key)
                {
                    current = current is Dictionary<string, object> map && map.TryGetValue(key, out object next) ? next : null;
                }
                else if (path[i] is int index)
                {
                    current = current is List<object> list && index >= 0 && index < list.Count ? list[index] : null;
                }
                else
                {
                    return null;
                }
            }

            return current;
        }

        #endregion

        #region Public API - Write

        /// <summary>문자열을 따옴표로 감싼 JSON 문자열로.</summary>
        public static string Quote(string text)
        {
            if (text == null)
            {
                return "null";
            }

            StringBuilder builder = new StringBuilder(text.Length + 2);
            AppendQuoted(builder, text);
            return builder.ToString();
        }

        /// <summary>
        /// 문자열을 따옴표로 감싼 JSON 문자열로 builder 에 붙인다(null 이면 null). 따옴표·역슬래시·제어 문자만 바꾸고 한글 등은 그대로 둔다.
        /// </summary>
        public static void AppendQuoted(StringBuilder builder, string text)
        {
            if (text == null)
            {
                builder.Append("null");
                return;
            }

            builder.Append('"');
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                switch (c)
                {
                    case '"':
                        builder.Append("\\\"");
                        break;
                    case '\\':
                        builder.Append("\\\\");
                        break;
                    case '\n':
                        builder.Append("\\n");
                        break;
                    case '\r':
                        builder.Append("\\r");
                        break;
                    case '\t':
                        builder.Append("\\t");
                        break;
                    case '\b':
                        builder.Append("\\b");
                        break;
                    case '\f':
                        builder.Append("\\f");
                        break;
                    default:
                        if (c < 0x20)
                        {
                            builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            builder.Append(c);
                        }

                        break;
                }
            }

            builder.Append('"');
        }

        #endregion

        #region Private Helpers

        //== 문자열 안의 괄호는 세지 않고 짝이 맞는 '}' 위치를 찾는다. 없으면 -1
        private static int FindObjectEnd(string text, int start)
        {
            int depth = 0;
            bool isInString = false;
            for (int i = start; i < text.Length; i++)
            {
                char c = text[i];
                if (isInString)
                {
                    if (c == '\\')
                    {
                        i++;
                    }
                    else if (c == '"')
                    {
                        isInString = false;
                    }

                    continue;
                }

                if (c == '"')
                {
                    isInString = true;
                }
                else if (c == '{')
                {
                    depth++;
                }
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return i;
                    }
                }
            }

            return -1;
        }

        private sealed class Reader
        {
            private readonly string _json;
            private int _index;

            public Reader(string json)
            {
                _json = json;
            }

            public bool IsEnd
            {
                get { return _index >= _json.Length; }
            }

            public void SkipSpaces()
            {
                while (_index < _json.Length && char.IsWhiteSpace(_json[_index]))
                {
                    _index++;
                }
            }

            public object ReadValue()
            {
                SkipSpaces();
                if (IsEnd)
                {
                    throw new FormatException("값이 없다.");
                }

                char c = _json[_index];
                switch (c)
                {
                    case '{':
                        return ReadObject();
                    case '[':
                        return ReadArray();
                    case '"':
                        return ReadString();
                    case 't':
                        Expect("true");
                        return true;
                    case 'f':
                        Expect("false");
                        return false;
                    case 'n':
                        Expect("null");
                        return null;
                    default:
                        return ReadNumber();
                }
            }

            private Dictionary<string, object> ReadObject()
            {
                Dictionary<string, object> map = new Dictionary<string, object>();
                _index++;
                SkipSpaces();
                if (Peek() == '}')
                {
                    _index++;
                    return map;
                }

                while (true)
                {
                    SkipSpaces();
                    if (Peek() != '"')
                    {
                        throw new FormatException("키는 문자열이어야 한다.");
                    }

                    string key = ReadString();
                    SkipSpaces();
                    if (Next() != ':')
                    {
                        throw new FormatException("':' 가 없다.");
                    }

                    map[key] = ReadValue();
                    SkipSpaces();
                    char c = Next();
                    if (c == '}')
                    {
                        return map;
                    }

                    if (c != ',')
                    {
                        throw new FormatException("',' 나 '}' 가 없다.");
                    }
                }
            }

            private List<object> ReadArray()
            {
                List<object> list = new List<object>();
                _index++;
                SkipSpaces();
                if (Peek() == ']')
                {
                    _index++;
                    return list;
                }

                while (true)
                {
                    list.Add(ReadValue());
                    SkipSpaces();
                    char c = Next();
                    if (c == ']')
                    {
                        return list;
                    }

                    if (c != ',')
                    {
                        throw new FormatException("',' 나 ']' 가 없다.");
                    }
                }
            }

            private string ReadString()
            {
                _index++;
                StringBuilder builder = new StringBuilder();
                while (true)
                {
                    char c = Next();
                    if (c == '"')
                    {
                        return builder.ToString();
                    }

                    if (c != '\\')
                    {
                        builder.Append(c);
                        continue;
                    }

                    char escape = Next();
                    switch (escape)
                    {
                        case '"':
                        case '\\':
                        case '/':
                            builder.Append(escape);
                            break;
                        case 'n':
                            builder.Append('\n');
                            break;
                        case 'r':
                            builder.Append('\r');
                            break;
                        case 't':
                            builder.Append('\t');
                            break;
                        case 'b':
                            builder.Append('\b');
                            break;
                        case 'f':
                            builder.Append('\f');
                            break;
                        case 'u':
                            if (_index + 4 > _json.Length)
                            {
                                throw new FormatException("\\u 뒤가 짧다.");
                            }

                            builder.Append((char)int.Parse(_json.Substring(_index, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            _index += 4;
                            break;
                        default:
                            throw new FormatException("알 수 없는 이스케이프.");
                    }
                }
            }

            private double ReadNumber()
            {
                int start = _index;
                while (_index < _json.Length && "+-0123456789.eE".IndexOf(_json[_index]) >= 0)
                {
                    _index++;
                }

                if (_index == start)
                {
                    throw new FormatException("알 수 없는 값.");
                }

                return double.Parse(_json.Substring(start, _index - start), NumberStyles.Float, CultureInfo.InvariantCulture);
            }

            private void Expect(string word)
            {
                if (string.CompareOrdinal(_json, _index, word, 0, word.Length) != 0)
                {
                    throw new FormatException("알 수 없는 값.");
                }

                _index += word.Length;
            }

            private char Peek()
            {
                return _index < _json.Length ? _json[_index] : '\0';
            }

            private char Next()
            {
                if (_index >= _json.Length)
                {
                    throw new FormatException("JSON 이 중간에 끝났다.");
                }

                return _json[_index++];
            }
        }

        #endregion
    }
}

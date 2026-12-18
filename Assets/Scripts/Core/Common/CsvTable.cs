using System;
using System.Collections.Generic;
using System.Text;

namespace DesktopSchedule.Core.Common
{
    /// <summary>
    /// 문자열 원본 CSV(첫 줄 머리글: key, 언어 코드…)를 읽은 표.
    /// </summary>
    /// <remarks>
    /// RFC 4180 규칙을 따릅니다. 따옴표 안의 쉼표·줄바꿈과 "" 를 받고, 맨 앞 BOM 과 빈 줄은 무시합니다.
    /// key 칸이 비었거나 // 로 시작하는 줄은 주석으로 보고 Rows 에 넣지 않습니다.
    /// 에디터의 테이블 동기화 도구와 테스트가 같은 읽기 규칙을 쓰려고 Core 에 둡니다.
    /// </remarks>
    public sealed class CsvTable
    {
        #region Nested Types

        public sealed class Row
        {
            public string Key;

            //== 1부터 Header 와 같은 순서. 0 은 Key 와 같다
            public string[] Cells;

            //== 원본 줄 번호(1부터). 오류 안내에 쓴다
            public int LineNumber;

            public string Get(int column)
            {
                return column >= 0 && column < Cells.Length ? Cells[column] : string.Empty;
            }
        }

        #endregion

        #region Fields

        private readonly List<Row> _rows = new List<Row>();

        #endregion

        #region Properties

        /// <summary>머리글. [0] 은 "key", 그 뒤는 언어 코드.</summary>
        public string[] Header { get; private set; } = Array.Empty<string>();

        public IReadOnlyList<Row> Rows
        {
            get { return _rows; }
        }

        #endregion

        #region Public API

        public static CsvTable Parse(string text)
        {
            CsvTable table = new CsvTable();
            List<KeyValuePair<int, string[]>> lines = ParseLines(text ?? string.Empty);
            if (lines.Count == 0)
            {
                return table;
            }

            string[] header = lines[0].Value;
            for (int i = 0; i < header.Length; i++)
            {
                header[i] = header[i].Trim();
            }

            table.Header = header;
            for (int i = 1; i < lines.Count; i++)
            {
                string[] cells = lines[i].Value;
                string key = cells.Length > 0 ? cells[0].Trim() : string.Empty;
                if (key.Length == 0 || key.StartsWith("//", StringComparison.Ordinal))
                {
                    continue;
                }

                cells[0] = key;
                table._rows.Add(new Row { Key = key, Cells = cells, LineNumber = lines[i].Key });
            }

            return table;
        }

        /// <summary>머리글에서 언어 열 번호. 없으면 -1.</summary>
        public int FindColumn(string code)
        {
            for (int i = 1; i < Header.Length; i++)
            {
                if (string.Equals(Header[i], code, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return -1;
        }

        #endregion

        #region Private Helpers

        //== (시작 줄 번호, 칸들). 따옴표 안 줄바꿈은 한 줄로 본다
        private static List<KeyValuePair<int, string[]>> ParseLines(string text)
        {
            List<KeyValuePair<int, string[]>> result = new List<KeyValuePair<int, string[]>>();
            List<string> cells = new List<string>();
            StringBuilder cell = new StringBuilder();
            bool isQuoted = false;
            int line = 1;
            int rowStartLine = 1;
            int start = text.Length > 0 && text[0] == '\uFEFF' ? 1 : 0;

            for (int i = start; i < text.Length; i++)
            {
                char c = text[i];
                if (isQuoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            cell.Append('"');
                            i++;
                        }
                        else
                        {
                            isQuoted = false;
                        }
                    }
                    else
                    {
                        if (c == '\n')
                        {
                            line++;
                        }

                        if (c != '\r')
                        {
                            cell.Append(c);
                        }
                    }

                    continue;
                }

                switch (c)
                {
                    case '"':
                        isQuoted = true;
                        break;
                    case ',':
                        cells.Add(cell.ToString());
                        cell.Clear();
                        break;
                    case '\r':
                        break;
                    case '\n':
                        cells.Add(cell.ToString());
                        cell.Clear();
                        AddLine(result, cells, rowStartLine);
                        cells = new List<string>();
                        line++;
                        rowStartLine = line;
                        break;
                    default:
                        cell.Append(c);
                        break;
                }
            }

            cells.Add(cell.ToString());
            AddLine(result, cells, rowStartLine);
            return result;
        }

        private static void AddLine(List<KeyValuePair<int, string[]>> result, List<string> cells, int lineNumber)
        {
            if (cells.Count == 1 && cells[0].Length == 0)
            {
                return;
            }

            result.Add(new KeyValuePair<int, string[]>(lineNumber, cells.ToArray()));
        }

        #endregion
    }
}

using System;
using DesktopSchedule.Core.Common;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 목록 줄 글(리치 텍스트 등)을 OnGUI 마다 새로 만들지 않도록 줄 번호별로 들고 있는 캐시.
    /// </summary>
    /// <remarks>
    /// <para>
    /// IMGUI 는 한 프레임에 OnGUI 를 여러 번(Layout, Repaint, 입력) 부르므로, 줄마다 문자열을 이어 붙이면 그때마다 쓰레기가 생깁니다.
    /// 그리기 전에 Validate 에 줄 수와 '글을 바꾸는 값'(목록 버전, 고른 항목, 날짜 등)을 넘기면, 하나라도 바뀌었거나 언어(Texts.Version)가 바뀌었을 때만 비웁니다.
    /// </para>
    /// <para>
    /// 열쇠에는 줄 글을 만드는 데 쓰는 값을 빠짐없이 넣습니다. 빠진 값이 있으면 화면이 늦게 바뀝니다.
    /// </para>
    /// </remarks>
    public sealed class RowTextCache
    {
        #region Fields

        private string[] _texts = Array.Empty<string>();
        private int _count = -1;
        private int _textVersion = -1;
        private long _key1;
        private long _key2;
        private long _key3;
        private long _key4;

        #endregion

        #region Public API

        /// <summary>줄 수나 열쇠, 언어가 바뀌었으면 모든 줄을 비웁니다. 그리기 전에 한 번 부릅니다.</summary>
        public void Validate(int count, long key1, long key2 = 0L, long key3 = 0L, long key4 = 0L)
        {
            if (count == _count && key1 == _key1 && key2 == _key2 && key3 == _key3 && key4 == _key4 && _textVersion == Texts.Version)
            {
                return;
            }

            _count = count;
            _key1 = key1;
            _key2 = key2;
            _key3 = key3;
            _key4 = key4;
            _textVersion = Texts.Version;
            if (_texts.Length < count)
            {
                _texts = new string[Math.Max(count, _texts.Length * 2)];
            }
            else
            {
                Array.Clear(_texts, 0, _texts.Length);
            }
        }

        /// <summary>index 번째 줄 글이 있으면 true.</summary>
        public bool TryGet(int index, out string text)
        {
            text = index >= 0 && index < _count ? _texts[index] : null;
            return text != null;
        }

        /// <summary>index 번째 줄 글을 넣습니다(Validate 로 정한 줄 수 안).</summary>
        public void Set(int index, string text)
        {
            if (index >= 0 && index < _count)
            {
                _texts[index] = text;
            }
        }

        #endregion
    }
}

using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Memo;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 메모 탭. 검색, 태그로 거르기, 메모 쓰기·고치기·지우기를 합니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 검색 칸: "회의 #업무" 처럼 낱말과 #태그를 섞어 씁니다(모두 만족). 태그 버튼을 누르면 검색 칸에 그 태그를 넣거나 뺍니다.
    /// 본문에 #태그를 쓰면 자동으로 태그가 붙고, 태그 칸에는 본문에 쓰지 않을 태그를 따로 적습니다(쉼표·공백으로 구분).
    /// </para>
    /// <para>
    /// 편집 중인 내용은 저장을 눌러야 남습니다. 저장하지 않고 다른 메모를 고르면 고치던 내용은 버립니다(제목 옆에 '저장 안 됨' 표시).
    /// </para>
    /// </remarks>
    public sealed class MemoTab
    {
        #region Constants

        private const int MaxTagButtons = 12;

        #endregion

        #region Fields

        private readonly IMemoRepository _repository;
        private readonly DeferredActions _deferred = new DeferredActions();

        private string _query = string.Empty;
        private string _appliedQuery;
        private IReadOnlyList<MemoEntry> _results = Array.Empty<MemoEntry>();
        private IReadOnlyList<KeyValuePair<string, int>> _tagCounts = Array.Empty<KeyValuePair<string, int>>();
        private bool _isDirty = true;
        private Vector2 _listScroll;
        private Vector2 _textScroll;

        //== 편집 칸. 선택한 메모가 없으면 새 메모
        private long _selectedId;
        private string _text = string.Empty;
        private string _tags = string.Empty;
        private bool _isPinned;
        private bool _isEdited;
        private bool _isConfirmingDelete;
        private string _error;

        #endregion

        #region Initialization

        public MemoTab(IMemoRepository repository)
        {
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
            _repository.Changed += MarkDirty;
        }

        #endregion

        #region Public API

        public void Dispose()
        {
            _repository.Changed -= MarkDirty;
        }

        /// <summary>새 메모 쓰기를 바로 엽니다(메뉴의 '메모 쓰기').</summary>
        public void BeginNew()
        {
            _deferred.Add(() => Select(null));
        }

        /// <param name="contentWidth">탭 안쪽 너비. 태그 버튼 줄바꿈에 씁니다.</param>
        public void Draw(DashboardStyles styles, float contentWidth)
        {
            _deferred.RunOnLayout();
            if (Event.current.type == EventType.Layout && (_isDirty || _appliedQuery != _query))
            {
                _results = _repository.Search(_query);
                _tagCounts = _repository.GetTagCounts();
                _appliedQuery = _query;
                _isDirty = false;
            }

            DrawSearch(styles);
            DrawTagButtons(styles, contentWidth);
            GUILayout.Space(4f);
            DrawList(styles);
            GUILayout.Space(6f);
            DrawEditor(styles);
        }

        #endregion

        #region Private Helpers - Draw

        private void DrawSearch(DashboardStyles styles)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("검색", styles.Label, GUILayout.Width(40f));
            _query = GUILayout.TextField(_query ?? string.Empty, styles.TextField, GUILayout.ExpandWidth(true));
            //== 글자를 치는 이벤트 안에서 버튼이 생기지 않도록 Layout 때 반영한 검색어로 판단한다
            if (string.IsNullOrEmpty(_appliedQuery) == false && GUILayout.Button("지우기", styles.SmallButton, GUILayout.Width(52f)))
            {
                _deferred.Add(() => _query = string.Empty);
            }

            GUILayout.EndHorizontal();
        }

        //== 많이 쓴 태그 몇 개를 버튼으로. 한 줄에 넘치면 다음 줄로
        private void DrawTagButtons(DashboardStyles styles, float contentWidth)
        {
            if (_tagCounts.Count == 0)
            {
                return;
            }

            MemoQuery query = MemoQuery.Parse(_appliedQuery);
            int count = Math.Min(MaxTagButtons, _tagCounts.Count);
            float maxWidth = Mathf.Max(120f, contentWidth);
            float lineWidth = 0f;

            GUILayout.BeginHorizontal();
            for (int i = 0; i < count; i++)
            {
                string tag = _tagCounts[i].Key;
                string label = $"#{tag} {_tagCounts[i].Value}";
                bool isSelected = ContainsTag(query, tag);
                GUIStyle style = isSelected ? styles.SelectedChip : styles.Chip;
                float width = style.CalcSize(new GUIContent(label)).x;

                if (lineWidth > 0f && lineWidth + width > maxWidth)
                {
                    GUILayout.FlexibleSpace();
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                    lineWidth = 0f;
                }

                lineWidth += width + 4f;
                if (GUILayout.Button(label, style, GUILayout.Width(width)))
                {
                    string captured = tag;
                    bool wasSelected = isSelected;
                    _deferred.Add(() => _query = ToggleTagInQuery(_query, captured, wasSelected));
                }
            }

            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void DrawList(DashboardStyles styles)
        {
            _listScroll = GUILayout.BeginScrollView(_listScroll, GUILayout.Height(150f));
            if (_results.Count == 0)
            {
                GUILayout.Label(string.IsNullOrWhiteSpace(_query) ? "아직 메모가 없어요." : "찾는 메모가 없어요.", styles.MutedLabel);
            }

            for (int i = 0; i < _results.Count; i++)
            {
                MemoEntry entry = _results[i];
                string pin = entry.IsPinned ? "[고정] " : string.Empty;
                string tags = MemoTags.Format(entry.AllTags);
                string label = $"{pin}{entry.Title}   {entry.UpdatedAt:MM-dd HH:mm}" + (tags.Length > 0 ? "   " + tags : string.Empty);
                if (GUILayout.Button(label, entry.Id == _selectedId ? styles.SelectedRow : styles.Row))
                {
                    _deferred.Add(() => Select(entry));
                }
            }

            GUILayout.EndScrollView();
        }

        private void DrawEditor(DashboardStyles styles)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(_selectedId == 0 ? "새 메모" : "메모 수정", styles.Label);
            GUILayout.FlexibleSpace();
            GUILayout.Label(_isEdited ? "저장 안 됨" : string.Empty, styles.MutedLabel);
            if (GUILayout.Button("+ 새 메모", styles.SmallButton))
            {
                _deferred.Add(() => Select(null));
            }

            GUILayout.EndHorizontal();

            _textScroll = GUILayout.BeginScrollView(_textScroll, GUILayout.Height(110f));
            string text = GUILayout.TextArea(_text, styles.TextArea, GUILayout.ExpandHeight(true));
            GUILayout.EndScrollView();

            GUILayout.BeginHorizontal();
            GUILayout.Label("태그", styles.Label, GUILayout.Width(40f));
            string tags = GUILayout.TextField(_tags, styles.TextField, GUILayout.ExpandWidth(true));
            bool isPinned = GUILayout.Toggle(_isPinned, " 고정", styles.Toggle, GUILayout.Width(64f));
            GUILayout.EndHorizontal();

            if (text != _text || tags != _tags || isPinned != _isPinned)
            {
                _text = text;
                _tags = tags;
                _isPinned = isPinned;
                _isEdited = true;
            }

            GUILayout.Label(_error ?? "본문에 #태그를 쓰면 자동으로 태그가 붙어요.", _error != null ? styles.ErrorLabel : styles.MutedLabel);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("저장", styles.Button))
            {
                _deferred.Add(Save);
            }

            if (_selectedId != 0)
            {
                if (_isConfirmingDelete)
                {
                    if (GUILayout.Button("정말 삭제", styles.Button))
                    {
                        _deferred.Add(Delete);
                    }

                    if (GUILayout.Button("취소", styles.Button))
                    {
                        _deferred.Add(() => _isConfirmingDelete = false);
                    }
                }
                else if (GUILayout.Button("삭제", styles.Button))
                {
                    _deferred.Add(() => _isConfirmingDelete = true);
                }
            }

            GUILayout.EndHorizontal();
        }

        #endregion

        #region Private Helpers - Edit

        private void Select(MemoEntry entry)
        {
            _selectedId = entry != null ? entry.Id : 0;
            _text = entry != null ? entry.Text ?? string.Empty : string.Empty;
            _tags = entry != null ? string.Join(", ", entry.Tags) : string.Empty;
            _isPinned = entry != null && entry.IsPinned;
            _isEdited = false;
            _isConfirmingDelete = false;
            _error = null;
            _textScroll = Vector2.zero;
            GUIUtility.keyboardControl = 0;
        }

        private void Save()
        {
            if (string.IsNullOrWhiteSpace(_text))
            {
                _error = "내용을 입력하세요.";
                return;
            }

            MemoEntry entry;
            if (_selectedId != 0 && _repository.TryGet(_selectedId, out MemoEntry existing))
            {
                entry = existing.Clone();
            }
            else
            {
                entry = new MemoEntry();
            }

            entry.Text = _text;
            entry.Tags = MemoTags.ParseInput(_tags);
            entry.IsPinned = _isPinned;

            long id = _repository.Upsert(entry);
            if (id <= 0)
            {
                _error = "저장하지 못했어요. 메모 파일을 읽지 못한 상태일 수 있어요.";
                return;
            }

            _selectedId = id;
            _tags = string.Join(", ", entry.Tags);
            _isEdited = false;
            _error = null;
        }

        private void Delete()
        {
            if (_selectedId != 0)
            {
                _repository.Remove(_selectedId);
            }

            Select(null);
        }

        private void MarkDirty()
        {
            _isDirty = true;
        }

        private static bool ContainsTag(MemoQuery query, string tag)
        {
            for (int i = 0; i < query.Tags.Count; i++)
            {
                if (string.Equals(query.Tags[i], tag, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        //== 검색 칸에 #태그 를 넣거나 뺀다. 낱말은 그대로 둔다
        private static string ToggleTagInQuery(string query, string tag, bool isSelected)
        {
            string[] tokens = (query ?? string.Empty).Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            List<string> kept = new List<string>(tokens.Length + 1);
            for (int i = 0; i < tokens.Length; i++)
            {
                bool isThisTag = tokens[i].StartsWith("#", StringComparison.Ordinal)
                    && string.Equals(MemoTags.Normalize(tokens[i]), tag, StringComparison.OrdinalIgnoreCase);
                if (isThisTag == false)
                {
                    kept.Add(tokens[i]);
                }
            }

            if (isSelected == false)
            {
                kept.Add("#" + tag);
            }

            return string.Join(" ", kept);
        }

        #endregion
    }
}

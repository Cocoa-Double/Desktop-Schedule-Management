using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Memo;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 메모 탭. 검색, 태그로 거르기, 메모 쓰기·고치기·지우기, 지금 목록 내보내기(MD·TXT)를 합니다.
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

        //== 이번 그리기의 탭 안쪽 너비. 목록 줄을 이 너비에 맞춘다
        private float _contentWidth;
        private Vector2 _textScroll;

        //== 편집 칸. 선택한 메모가 없으면 새 메모
        private long _selectedId;
        private string _text = string.Empty;
        private string _tags = string.Empty;
        private bool _isPinned;
        private bool _isEdited;
        private bool _isConfirmingDelete;
        private string _errorKey;

        #endregion

        #region Events

        /// <summary>지금 목록을 내보내 달라(MD·TXT 단추). 파일 쓰기는 앱이 합니다.</summary>
        public event Action<IReadOnlyList<MemoEntry>, MemoExportFormat> ExportRequested;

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

        /// <summary>메모 하나를 골라 엽니다(찾기 결과). 검색 칸은 비워 목록에 보이게 합니다.</summary>
        public void SelectById(long id)
        {
            _deferred.Add(() =>
            {
                if (_repository.TryGet(id, out MemoEntry entry))
                {
                    _query = string.Empty;
                    Select(entry);
                }
            });
        }

        /// <param name="contentWidth">탭 안쪽 너비. 태그 버튼 줄바꿈에 씁니다.</param>
        public void Draw(UiStyles styles, float contentWidth)
        {
            _contentWidth = contentWidth;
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
            DrawExport(styles);
            GUILayout.Space(styles.Px(4f));
            DrawList(styles);
            GUILayout.Space(styles.Px(6f));
            DrawEditor(styles);
        }

        #endregion

        #region Private Helpers - Draw

        private void DrawSearch(UiStyles styles)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Texts.Get("memo.search"), styles.Label, GUILayout.ExpandWidth(false));
            _query = GUILayout.TextField(_query ?? string.Empty, styles.TextField, GUILayout.ExpandWidth(true));
            //== 글자를 치는 이벤트 안에서 버튼이 생기지 않도록 Layout 때 반영한 검색어로 판단한다
            if (string.IsNullOrEmpty(_appliedQuery) == false && UiControls.LayoutButton(Texts.Get("memo.clear"), styles.SmallButton, GUILayout.ExpandWidth(false)))
            {
                _deferred.Add(() => _query = string.Empty);
            }

            GUILayout.EndHorizontal();
        }

        //== 지금 목록(검색·태그로 거른 것)을 파일로. 목록이 비면 숨긴다
        private void DrawExport(UiStyles styles)
        {
            if (_results.Count == 0)
            {
                return;
            }

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.Label(Texts.Format("memo.export", _results.Count), styles.SmallLabel, GUILayout.ExpandWidth(false));
            if (UiControls.LayoutButton("MD", styles.SmallButton, GUILayout.ExpandWidth(false)))
            {
                IReadOnlyList<MemoEntry> memos = _results;
                _deferred.Add(() => ExportRequested?.Invoke(memos, MemoExportFormat.Markdown));
            }

            if (UiControls.LayoutButton("TXT", styles.SmallButton, GUILayout.ExpandWidth(false)))
            {
                IReadOnlyList<MemoEntry> memos = _results;
                _deferred.Add(() => ExportRequested?.Invoke(memos, MemoExportFormat.PlainText));
            }

            GUILayout.EndHorizontal();
        }

        //== 많이 쓴 태그 몇 개를 버튼으로. 한 줄에 넘치면 다음 줄로
        private void DrawTagButtons(UiStyles styles, float contentWidth)
        {
            if (_tagCounts.Count == 0)
            {
                return;
            }

            MemoQuery query = MemoQuery.Parse(_appliedQuery);
            int count = Math.Min(MaxTagButtons, _tagCounts.Count);
            float maxWidth = Mathf.Max(styles.Px(120f), contentWidth);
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

                lineWidth += width + style.margin.horizontal;
                if (UiControls.LayoutButton(label, style, GUILayout.Width(width)))
                {
                    string captured = tag;
                    bool wasSelected = isSelected;
                    _deferred.Add(() => _query = ToggleTagInQuery(_query, captured, wasSelected));
                }
            }

            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void DrawList(UiStyles styles)
        {
            _listScroll = UiControls.BeginVerticalScroll(_listScroll, GUILayout.Height(styles.Px(150f)));
            GUILayout.BeginVertical(GUILayout.Width(UiControls.ListWidth(_contentWidth, styles)));
            if (_results.Count == 0)
            {
                GUILayout.Label(Texts.Get(string.IsNullOrWhiteSpace(_query) ? "memo.empty" : "memo.not_found"), styles.MutedLabel);
            }

            for (int i = 0; i < _results.Count; i++)
            {
                MemoEntry entry = _results[i];
                string pin = entry.IsPinned ? Texts.Get("memo.pinned_mark") + " " : string.Empty;
                string tags = MemoTags.Format(entry.AllTags);
                string label = $"{pin}{entry.Title}   {Texts.FormatDate(entry.UpdatedAt, "format.memo_time")}" + (tags.Length > 0 ? "   " + tags : string.Empty);
                if (UiControls.LayoutButton(label, entry.Id == _selectedId ? styles.SelectedRow : styles.Row, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true), GUILayout.Height(styles.Px(32f))))
                {
                    _deferred.Add(() => Select(entry));
                }
            }

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
        }

        private void DrawEditor(UiStyles styles)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Texts.Get(_selectedId == 0 ? "memo.edit.new" : "memo.edit.existing"), styles.SectionHeader, GUILayout.ExpandWidth(false));
            GUILayout.FlexibleSpace();
            GUILayout.Label(_isEdited ? Texts.Get("memo.unsaved") : string.Empty, styles.SmallLabel, GUILayout.ExpandWidth(false));
            if (UiControls.LayoutButton(Texts.Get("memo.new_button"), styles.SmallButton, GUILayout.ExpandWidth(false)))
            {
                _deferred.Add(() => Select(null));
            }

            GUILayout.EndHorizontal();

            _textScroll = UiControls.BeginVerticalScroll(_textScroll, GUILayout.Height(styles.Px(110f)));
            string text = GUILayout.TextArea(_text, styles.TextArea, GUILayout.ExpandHeight(true));
            GUILayout.EndScrollView();

            GUILayout.BeginHorizontal();
            GUILayout.Label(Texts.Get("memo.field.tags"), styles.Label, GUILayout.ExpandWidth(false));
            string tags = GUILayout.TextField(_tags, styles.TextField, GUILayout.ExpandWidth(true));
            GUILayout.Space(styles.Px(8f));
            GUILayout.Label(Texts.Get("memo.field.pin"), styles.Label, GUILayout.ExpandWidth(false));
            Rect pinRect = GUILayoutUtility.GetRect(styles.Px(64f), styles.Px(26f), GUILayout.Width(styles.Px(64f)), GUILayout.Height(styles.Px(26f)));
            bool isPinned = UiControls.Switch(pinRect, _isPinned, styles);
            GUILayout.EndHorizontal();

            if (text != _text || tags != _tags || isPinned != _isPinned)
            {
                _text = text;
                _tags = tags;
                _isPinned = isPinned;
                _isEdited = true;
            }

            GUILayout.Label(_errorKey != null ? Texts.Get(_errorKey) : Texts.Get("memo.hashtag_hint"), _errorKey != null ? styles.ErrorLabel : styles.SmallLabel);

            GUILayout.BeginHorizontal();
            float buttonHeight = styles.Px(36f);
            if (UiControls.LayoutButton(Texts.Get("common.save"), styles.Button, GUILayout.Height(buttonHeight)))
            {
                _deferred.Add(Save);
            }

            if (_selectedId != 0)
            {
                if (_isConfirmingDelete)
                {
                    if (UiControls.LayoutButton(Texts.Get("memo.delete_confirm"), styles.Button, GUILayout.Height(buttonHeight)))
                    {
                        _deferred.Add(Delete);
                    }

                    if (UiControls.LayoutButton(Texts.Get("common.cancel"), styles.SecondaryButton, GUILayout.Height(buttonHeight)))
                    {
                        _deferred.Add(() => _isConfirmingDelete = false);
                    }
                }
                else if (UiControls.LayoutButton(Texts.Get("common.delete"), styles.SecondaryButton, GUILayout.Height(buttonHeight)))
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
            _errorKey = null;
            _textScroll = Vector2.zero;
            GUIUtility.keyboardControl = 0;
        }

        private void Save()
        {
            if (string.IsNullOrWhiteSpace(_text))
            {
                _errorKey = "memo.error.empty";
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
                _errorKey = "memo.error.save";
                return;
            }

            _selectedId = id;
            _tags = string.Join(", ", entry.Tags);
            _isEdited = false;
            _errorKey = null;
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

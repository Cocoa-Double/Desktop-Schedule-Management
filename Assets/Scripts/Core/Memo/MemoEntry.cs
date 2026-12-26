using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;

namespace DesktopSchedule.Core.Memo
{
    /// <summary>
    /// 메모 하나. 저장 직렬화를 위해 필드는 public 으로 둔다.
    /// </summary>
    /// <remarks>
    /// 저장소에서 받은 메모를 고쳤으면 IMemoRepository.Upsert 로 다시 넣는다. 그래야 태그가 정리되고 저장된다.
    /// 태그는 직접 단 것(Tags)과 본문의 #해시태그 두 가지다. 따로 두어서 본문에서 #태그를 지우면 그 태그도 빠진다.
    /// 검색과 태그 집계는 둘을 합친 AllTags 를 쓴다.
    /// </remarks>
    [Serializable]
    public sealed class MemoEntry
    {
        #region Static

        private static readonly char[] LineBreaks = { '\r', '\n' };

        #endregion

        #region Fields

        public long Id;

        //== 기기 사이에서 같은 항목을 찾는 전역 ID(SyncIds.NewItemId). 한 번 정하면 바뀌지 않고, 비어 있으면 저장소가 채운다
        public string SyncId;

        public string Text;

        //== 직접 단 태그(앞의 # 없이, 대소문자 무시 중복 없이). 본문 해시태그는 넣지 않는다
        public List<string> Tags = new List<string>();

        //== 위에 고정. 목록과 검색 결과에서 먼저 보인다
        public bool IsPinned;

        public long CreatedTicks;

        public long UpdatedTicks;

        #endregion

        #region Properties

        /// <summary>목록에 보일 제목. 본문 첫 줄, 비어 있으면 memo.untitled 글(예: "(빈 메모)").</summary>
        public string Title
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Text))
                {
                    return Texts.Get("memo.untitled");
                }

                string trimmed = Text.TrimStart();
                int lineEnd = trimmed.IndexOfAny(LineBreaks);
                return lineEnd >= 0 ? trimmed.Substring(0, lineEnd).TrimEnd() : trimmed.TrimEnd();
            }
        }

        public DateTime UpdatedAt
        {
            get { return new DateTime(UpdatedTicks); }
        }

        /// <summary>직접 단 태그와 본문 #해시태그를 합친 목록. 부를 때마다 새로 만든다.</summary>
        public List<string> AllTags
        {
            get { return MemoTags.Merge(Tags, MemoTags.ExtractHashtags(Text)); }
        }

        #endregion

        #region Public API

        /// <summary>필드를 모두 복사한 새 메모. 태그 목록도 새로 만든다.</summary>
        public MemoEntry Clone()
        {
            MemoEntry clone = (MemoEntry)MemberwiseClone();
            clone.Tags = Tags != null ? new List<string>(Tags) : new List<string>();
            return clone;
        }

        /// <summary>태그가 있는지(직접 단 태그 또는 본문 해시태그). 대소문자를 무시한다. 앞의 # 는 있어도 된다.</summary>
        public bool HasTag(string tag)
        {
            string normalized = MemoTags.Normalize(tag);
            if (normalized.Length == 0)
            {
                return false;
            }

            List<string> tags = AllTags;
            for (int i = 0; i < tags.Count; i++)
            {
                if (string.Equals(tags[i], normalized, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        #endregion
    }
}

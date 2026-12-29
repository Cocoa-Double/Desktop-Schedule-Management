using System.Collections.Generic;
using Cocoa.Lib.Save;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Memo;
using DesktopSchedule.Core.Sync;

namespace DesktopSchedule.Data
{
    /// <summary>
    /// 메모를 PC 로컬 파일에 저장하는 저장소. CocoaLib SaveManager(기본은 persistentDataPath/saves 의 파일)를 씁니다.
    /// </summary>
    /// <remarks>
    /// 목록 로직은 Core 의 MemoBook 이 맡고, 읽어 오기·바로 기록하기·읽기 전용 규칙은 JsonRepositoryBase 가 맡습니다.
    /// 파일이 없으면 빈 목록으로 시작하고, 파일은 있는데 읽지 못했으면 덮어쓰지 않도록 읽기 전용이 되어 변경을 거절합니다.
    /// </remarks>
    public sealed class JsonMemoRepository : JsonRepositoryBase<MemoSaveData>, IMemoRepository
    {
        #region Constants

        public const string DefaultSaveKey = "memos";

        #endregion

        #region Fields

        private readonly MemoBook _book;

        #endregion

        #region Properties

        protected override MemoSaveData BookData
        {
            get { return _book.SaveData; }
        }

        protected override int BookCount
        {
            get { return _book.GetAll().Count; }
        }

        #endregion

        #region Initialization

        /// <param name="clock">수정 시각을 찍을 시계. null 이면 SystemClock.</param>
        /// <param name="saveManager">저장에 쓸 SaveManager. null 이면 SaveManager.Default(파일 저장).</param>
        /// <param name="saveKey">저장 키. 파일 이름이 되므로 문자, 숫자, '_', '-', '.' 만 씁니다.</param>
        public JsonMemoRepository(IClock clock = null, SaveManager saveManager = null, string saveKey = DefaultSaveKey)
            : base(saveManager, saveKey, "Memo", "메모")
        {
            _book = new MemoBook(clock ?? SystemClock.Default);

            Reload();
            _book.Changed += OnBookChanged;
        }

        #endregion

        #region Public API

        public IReadOnlyList<MemoEntry> GetAll()
        {
            return _book.GetAll();
        }

        public bool TryGet(long id, out MemoEntry entry)
        {
            return _book.TryGet(id, out entry);
        }

        public IReadOnlyList<MemoEntry> Search(string queryText)
        {
            return _book.Search(queryText);
        }

        public IReadOnlyList<KeyValuePair<string, int>> GetTagCounts()
        {
            return _book.GetTagCounts();
        }

        /// <returns>발급된 Id. 읽기 전용이면 0.</returns>
        public long Upsert(MemoEntry entry)
        {
            if (RejectIfReadOnly())
            {
                return 0;
            }

            return _book.Upsert(entry);
        }

        public bool Remove(long id)
        {
            return RejectIfReadOnly() == false && _book.Remove(id);
        }

        /// <summary>다른 기기와 합친 결과(SyncEngine)를 반영하고 바뀐 수를 돌려줍니다. 파일을 읽지 못한 상태면 반영하지 않고 -1.</summary>
        public int ApplySync(IReadOnlyList<MemoEntry> merged, IReadOnlyList<SyncTombstone> deleted)
        {
            return RejectIfReadOnly() ? -1 : _book.ApplySync(merged, deleted);
        }

        #endregion

        #region Protected Methods

        protected override void LoadBook(MemoSaveData data)
        {
            _book.Load(data);
        }

        #endregion
    }
}

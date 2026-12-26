using System;
using System.Collections.Generic;
using Cocoa.Lib.Save;
using Cocoa.Lib.Util;
using UnityEngine;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.Core.Sync;

namespace DesktopSchedule.Data
{
    /// <summary>
    /// 할 일을 PC 로컬 파일에 저장하는 저장소. CocoaLib SaveManager(기본은 persistentDataPath/saves 의 파일)를 씁니다.
    /// </summary>
    /// <remarks>
    /// 목록 로직은 Core 의 TodoBook 이 맡고, 이 클래스는 읽어 오기와 바뀔 때마다 바로 기록하기만 합니다.
    /// 파일이 없으면 빈 목록으로 시작하고, 파일은 있는데 읽지 못했으면 덮어쓰지 않도록 읽기 전용이 되어 변경을 거절합니다.
    /// </remarks>
    public sealed class JsonTodoRepository : ITodoRepository
    {
        #region Constants

        public const string DefaultSaveKey = "todos";

        #endregion

        #region Fields

        private readonly SaveManager _saveManager;
        private readonly string _saveKey;
        private readonly TodoBook _book;
        private SaveStatus _loadStatus;

        #endregion

        #region Events

        public event Action Changed;

        #endregion

        #region Properties

        /// <summary>시작할 때 읽어 온 결과. Success 또는 NotFound 가 아니면 읽기 전용입니다.</summary>
        public SaveStatus LoadStatus
        {
            get { return _loadStatus; }
        }

        /// <summary>파일을 읽지 못해 추가·수정·삭제를 막은 상태인지.</summary>
        public bool IsReadOnly
        {
            get { return _loadStatus != SaveStatus.Success && _loadStatus != SaveStatus.NotFound; }
        }

        #endregion

        #region Initialization

        /// <param name="clock">수정 시각을 찍을 시계. null 이면 SystemClock.</param>
        /// <param name="saveManager">저장에 쓸 SaveManager. null 이면 SaveManager.Default(파일 저장).</param>
        /// <param name="saveKey">저장 키. 파일 이름이 되므로 문자, 숫자, '_', '-', '.' 만 씁니다.</param>
        public JsonTodoRepository(IClock clock = null, SaveManager saveManager = null, string saveKey = DefaultSaveKey)
        {
            _saveManager = saveManager ?? SaveManager.Default;
            _saveKey = saveKey;
            _book = new TodoBook(clock ?? SystemClock.Default);

            Reload();
            _book.Changed += OnBookChanged;
        }

        #endregion

        #region Public API

        /// <summary>파일에서 다시 읽습니다. 읽은 뒤 Changed 를 보냅니다.</summary>
        public void Reload()
        {
            LoadResult<TodoSaveData> result = _saveManager.Load<TodoSaveData>(_saveKey);
            _loadStatus = result.Status;

            if (result.IsSuccess)
            {
                _book.Load(result.Value);
                Log.Info($"[Todo] 할 일 {_book.GetAll().Count}개를 읽었다.");
            }
            else
            {
                _book.Load(null);
                if (IsReadOnly)
                {
                    Log.Error($"[Todo] 할 일 파일을 읽지 못했다({_loadStatus}). 덮어쓰지 않도록 읽기 전용으로 시작한다.");
                }
            }

            Changed?.Invoke();
        }

        public IReadOnlyList<TodoEntry> GetAll()
        {
            return _book.GetAll();
        }

        public bool TryGet(long id, out TodoEntry entry)
        {
            return _book.TryGet(id, out entry);
        }

        public int RemainingCount
        {
            get { return _book.RemainingCount; }
        }

        /// <returns>발급된 Id. 읽기 전용이면 0.</returns>
        public long Upsert(TodoEntry entry)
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

        public int RemoveDone()
        {
            return RejectIfReadOnly() ? 0 : _book.RemoveDone();
        }

        public int ArchiveDone()
        {
            return RejectIfReadOnly() ? 0 : _book.ArchiveDone();
        }

        /// <summary>다른 기기와 합친 결과(SyncEngine)를 반영하고 바뀐 수를 돌려줍니다. 파일을 읽지 못한 상태면 반영하지 않고 -1.</summary>
        public int ApplySync(IReadOnlyList<TodoEntry> merged, IReadOnlyList<SyncTombstone> deleted)
        {
            return RejectIfReadOnly() ? -1 : _book.ApplySync(merged, deleted);
        }

        /// <summary>지금 내용의 깊은 복사본. 백업에 씁니다.</summary>
        public TodoSaveData Export()
        {
            return JsonUtility.FromJson<TodoSaveData>(JsonUtility.ToJson(_book.SaveData));
        }

        /// <summary>
        /// 내용을 통째로 바꾸고 바로 기록합니다(백업 되돌리기). 읽기 전용 상태도 풀립니다.
        /// </summary>
        /// <returns>기록했는지. 실패하면 메모리 내용만 바뀐 상태입니다.</returns>
        public bool Replace(TodoSaveData data)
        {
            TodoSaveData copy = JsonUtility.FromJson<TodoSaveData>(JsonUtility.ToJson(data ?? new TodoSaveData()));
            _book.Load(copy);
            _loadStatus = SaveStatus.Success;
            SaveResult result = _saveManager.Save(_saveKey, _book.SaveData);
            if (result.IsSuccess == false)
            {
                Log.Error($"[Todo] 되돌린 내용을 저장하지 못했다({result.Status}).");
            }

            Changed?.Invoke();
            return result.IsSuccess;
        }

        #endregion

        #region Private Helpers

        private bool RejectIfReadOnly()
        {
            if (IsReadOnly)
            {
                Log.Warning($"[Todo] 할 일 파일을 읽지 못한 상태({_loadStatus})라 변경을 저장하지 않는다.");
                return true;
            }

            return false;
        }

        private void OnBookChanged()
        {
            SaveResult result = _saveManager.Save(_saveKey, _book.SaveData);
            if (result.IsSuccess == false)
            {
                Log.Error($"[Todo] 할 일 저장 실패({result.Status}).");
            }

            Changed?.Invoke();
        }

        #endregion
    }
}

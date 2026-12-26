using System;
using System.Collections.Generic;
using Cocoa.Lib.Save;
using Cocoa.Lib.Util;
using UnityEngine;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Sync;

namespace DesktopSchedule.Data
{
    /// <summary>
    /// 일정을 PC 로컬 파일에 저장하는 저장소. CocoaLib SaveManager(기본은 persistentDataPath/saves 의 파일)를 씁니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 목록 로직은 Core 의 ScheduleBook 이 맡고, 이 클래스는 읽어 오기와 바뀔 때마다 바로 기록하기만 합니다.
    /// 일정은 자주 바뀌지 않고 잃으면 안 되므로 자동 저장(MarkDirty)으로 미루지 않고 즉시 기록합니다.
    /// </para>
    /// <para>
    /// 파일이 없으면(처음 실행) 빈 목록으로 시작합니다. 파일은 있는데 읽지 못했으면(손상, 더 새 버전) 빈 목록으로 덮어쓰지 않도록
    /// 읽기 전용이 되어 추가·수정·삭제를 거절합니다. LoadStatus 로 확인해 사용자에게 알립니다.
    /// </para>
    /// </remarks>
    public sealed class JsonScheduleRepository : IScheduleRepository
    {
        #region Constants

        public const string DefaultSaveKey = "schedules";

        #endregion

        #region Fields

        private readonly SaveManager _saveManager;
        private readonly string _saveKey;
        private readonly ScheduleBook _book;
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

        public IReadOnlyList<string> PendingGoogleDeleteIds
        {
            get { return _book.PendingGoogleDeleteIds; }
        }

        public IReadOnlyList<string> PendingSharedDeleteIds
        {
            get { return _book.PendingSharedDeleteIds; }
        }

        #endregion

        #region Initialization

        /// <param name="clock">수정 시각을 찍을 시계. null 이면 SystemClock.</param>
        /// <param name="saveManager">저장에 쓸 SaveManager. null 이면 SaveManager.Default(파일 저장).</param>
        /// <param name="saveKey">저장 키. 파일 이름이 되므로 문자, 숫자, '_', '-', '.' 만 씁니다.</param>
        public JsonScheduleRepository(IClock clock = null, SaveManager saveManager = null, string saveKey = DefaultSaveKey)
        {
            _saveManager = saveManager ?? SaveManager.Default;
            _saveKey = saveKey;
            _book = new ScheduleBook(clock ?? new SystemClock());

            Reload();
            _book.Changed += OnBookChanged;
        }

        #endregion

        #region Public API

        /// <summary>파일에서 다시 읽습니다. 읽은 뒤 Changed 를 보냅니다.</summary>
        public void Reload()
        {
            LoadResult<ScheduleSaveData> result = _saveManager.Load<ScheduleSaveData>(_saveKey);
            _loadStatus = result.Status;

            if (result.IsSuccess)
            {
                _book.Load(result.Value);
                Log.Info($"[Schedule] 일정 {_book.GetAll().Count}개를 읽었다.");
            }
            else
            {
                _book.Load(null);
                if (IsReadOnly)
                {
                    Log.Error($"[Schedule] 일정 파일을 읽지 못했다({_loadStatus}). 덮어쓰지 않도록 읽기 전용으로 시작한다.");
                }
            }

            Changed?.Invoke();
        }

        public IReadOnlyList<ScheduleEntry> GetAll()
        {
            return _book.GetAll();
        }

        public IReadOnlyList<ScheduleEntry> GetRange(DateTime from, DateTime to)
        {
            return _book.GetRange(from, to);
        }

        public bool TryGet(long id, out ScheduleEntry entry)
        {
            return _book.TryGet(id, out entry);
        }

        /// <returns>발급된 Id. 읽기 전용이면 0.</returns>
        public long Upsert(ScheduleEntry entry)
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

        public bool MarkGooglePushed(long id, string googleEventId, long pushedUpdatedTicks)
        {
            return RejectIfReadOnly() == false && _book.MarkGooglePushed(id, googleEventId, pushedUpdatedTicks);
        }

        public bool MarkGoogleDeleted(string googleEventId)
        {
            return RejectIfReadOnly() == false && _book.MarkGoogleDeleted(googleEventId);
        }

        public bool MarkSharedPushed(long id, string sharedEventId, long pushedUpdatedTicks)
        {
            return RejectIfReadOnly() == false && _book.MarkSharedPushed(id, sharedEventId, pushedUpdatedTicks);
        }

        public bool MarkSharedDeleted(string sharedEventId)
        {
            return RejectIfReadOnly() == false && _book.MarkSharedDeleted(sharedEventId);
        }

        /// <summary>다른 기기와 합친 결과(SyncEngine)를 반영하고 바뀐 수를 돌려줍니다. 파일을 읽지 못한 상태면 반영하지 않고 -1.</summary>
        public int ApplySync(IReadOnlyList<ScheduleEntry> merged, IReadOnlyList<SyncTombstone> deleted)
        {
            return RejectIfReadOnly() ? -1 : _book.ApplySync(merged, deleted);
        }

        /// <summary>지금 내용의 깊은 복사본. 백업에 씁니다.</summary>
        public ScheduleSaveData Export()
        {
            return JsonUtility.FromJson<ScheduleSaveData>(JsonUtility.ToJson(_book.SaveData));
        }

        /// <summary>
        /// 내용을 통째로 바꾸고 바로 기록합니다(백업 되돌리기). 읽기 전용 상태도 풀립니다.
        /// </summary>
        /// <returns>기록했는지. 실패하면 메모리 내용만 바뀐 상태입니다.</returns>
        public bool Replace(ScheduleSaveData data)
        {
            ScheduleSaveData copy = JsonUtility.FromJson<ScheduleSaveData>(JsonUtility.ToJson(data ?? new ScheduleSaveData()));

            //== 지금 구글·공유 캘린더에 올라가 있는데 되돌릴 내용에 없는 일정은 다음에 올릴 때 거기서도 지운다
            if (copy.PendingGoogleDeleteIds == null)
            {
                copy.PendingGoogleDeleteIds = new List<string>();
            }

            if (copy.PendingSharedDeleteIds == null)
            {
                copy.PendingSharedDeleteIds = new List<string>();
            }

            KeepPendingDeletes(copy.Entries, copy.PendingGoogleDeleteIds, _book.PendingGoogleDeleteIds, e => e.GoogleEventId);
            KeepPendingDeletes(copy.Entries, copy.PendingSharedDeleteIds, _book.PendingSharedDeleteIds, e => e.SharedEventId);

            _book.Load(copy);
            _loadStatus = SaveStatus.Success;
            SaveResult result = _saveManager.Save(_saveKey, _book.SaveData);
            if (result.IsSuccess == false)
            {
                Log.Error($"[Schedule] 되돌린 내용을 저장하지 못했다({result.Status}).");
            }

            Changed?.Invoke();
            return result.IsSuccess;
        }

        #endregion

        #region Private Helpers

        //== 지금 올라가 있거나 지울 대기 중인 캘린더 일정 가운데 되돌릴 내용에 없는 것을 pending 에 더한다
        private void KeepPendingDeletes(List<ScheduleEntry> restored, List<string> pending, IReadOnlyList<string> currentPending, Func<ScheduleEntry, string> getEventId)
        {
            HashSet<string> kept = new HashSet<string>();
            for (int i = 0; i < restored.Count; i++)
            {
                string eventId = restored[i] != null ? getEventId(restored[i]) : null;
                if (string.IsNullOrEmpty(eventId) == false)
                {
                    kept.Add(eventId);
                }
            }

            IReadOnlyList<ScheduleEntry> current = _book.GetAll();
            for (int i = 0; i < current.Count; i++)
            {
                AddIfDropped(getEventId(current[i]), kept, pending);
            }

            for (int i = 0; i < currentPending.Count; i++)
            {
                AddIfDropped(currentPending[i], kept, pending);
            }
        }

        private static void AddIfDropped(string eventId, HashSet<string> kept, List<string> pending)
        {
            if (string.IsNullOrEmpty(eventId) == false && kept.Contains(eventId) == false && pending.Contains(eventId) == false)
            {
                pending.Add(eventId);
            }
        }

        private bool RejectIfReadOnly()
        {
            if (IsReadOnly)
            {
                Log.Warning($"[Schedule] 일정 파일을 읽지 못한 상태({_loadStatus})라 변경을 저장하지 않는다.");
                return true;
            }

            return false;
        }

        private void OnBookChanged()
        {
            SaveResult result = _saveManager.Save(_saveKey, _book.SaveData);
            if (result.IsSuccess == false)
            {
                Log.Error($"[Schedule] 일정 저장 실패({result.Status}).");
            }

            Changed?.Invoke();
        }

        #endregion
    }
}

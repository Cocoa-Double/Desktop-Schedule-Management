using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Backup;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Memo;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Sync;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.Data.Secret;
using UnityEngine;

namespace DesktopSchedule.Data.Backup
{
    /// <summary>
    /// 일정·할 일·메모를 한 JSON 파일로 백업하고 되돌린다. 파일은 문서\Neko Schedule\Backups 에 둔다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 파일 이름: 직접 만든 것 backup_yyyyMMdd_HHmmss.json, 자동 백업 auto_yyyyMMdd_HHmmss.json. 자동 백업은 최근 AutoKeepCount 개만 남긴다.
    /// 문서 폴더에 두는 것은 앱을 지우거나 persistentDataPath 가 바뀌어도 남고, 사용자가 탐색기에서 바로 찾을 수 있게 하기 위해서다.
    /// </para>
    /// <para>
    /// 되돌리기 전에는 지금 상태를 자동 백업으로 한 번 남겨, 잘못 되돌려도 다시 돌아올 수 있게 한다.
    /// 되돌릴 내용은 수정 시각을 지금으로 올리고, 백업에 없는 지금 항목에는 지운 표시를 남겨 드라이브 동기화가 다른 기기의 옛 내용으로 덮어쓰지 않게 한다(SyncRestore).
    /// </para>
    /// <para>
    /// 비밀 모드에서는 파일 내용을 비밀번호 키로 암호화한다(SecretVault.ProtectBackup). 암호화된 백업은 잠금을 푼 같은 비밀번호로만 되돌릴 수 있다.
    /// 비밀 모드를 켜고 끄거나 비밀번호를 바꿀 때는 ReadAllPlain → (키 바꾸기) → WriteAll 로 기존 백업도 새 상태에 맞춰 다시 쓴다.
    /// </para>
    /// </remarks>
    public sealed class BackupService
    {
        #region Constants

        public const int AutoKeepCount = 7;

        private const string ManualPrefix = "backup_";
        private const string AutoPrefix = "auto_";
        private const string Extension = ".json";
        private const string TimeFormat = "yyyyMMdd_HHmmss";

        #endregion

        #region Fields

        private readonly JsonScheduleRepository _schedules;
        private readonly JsonTodoRepository _todos;
        private readonly JsonMemoRepository _memos;
        private readonly IClock _clock;
        private readonly string _folder;

        #endregion

        #region Properties

        /// <summary>백업 폴더 경로. 아직 없을 수 있다.</summary>
        public string Folder
        {
            get { return _folder; }
        }

        #endregion

        #region Initialization

        /// <param name="folder">백업 폴더. null 이면 문서\Neko Schedule\Backups.</param>
        public BackupService(JsonScheduleRepository schedules, JsonTodoRepository todos, JsonMemoRepository memos, IClock clock = null, string folder = null)
        {
            _schedules = schedules ?? throw new ArgumentNullException(nameof(schedules));
            _todos = todos ?? throw new ArgumentNullException(nameof(todos));
            _memos = memos ?? throw new ArgumentNullException(nameof(memos));
            _clock = clock ?? SystemClock.Default;
            _folder = folder ?? GetDefaultFolder();
        }

        #endregion

        #region Public API

        public static string GetDefaultFolder()
        {
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrEmpty(documents))
            {
                documents = Application.persistentDataPath;
            }

            return Path.Combine(documents, AppIdentity.DocumentsFolderName, "Backups");
        }

        /// <summary>백업 목록. 최근 것이 먼저.</summary>
        public List<BackupInfo> List()
        {
            List<BackupInfo> results = new List<BackupInfo>();
            if (Directory.Exists(_folder) == false)
            {
                return results;
            }

            try
            {
                string[] files = Directory.GetFiles(_folder, "*" + Extension);
                for (int i = 0; i < files.Length; i++)
                {
                    if (TryParseName(Path.GetFileName(files[i]), out DateTime createdAt, out bool isAuto))
                    {
                        results.Add(new BackupInfo(files[i], createdAt, isAuto));
                    }
                }
            }
            catch (Exception exception)
            {
                Log.Warning($"[Backup] 백업 폴더를 읽지 못했다: {exception.Message}");
            }

            results.Sort((a, b) => b.CreatedAt.CompareTo(a.CreatedAt));
            return results;
        }

        /// <summary>가장 최근 자동 백업 시각. 없으면 null.</summary>
        public DateTime? GetLastAutoBackupAt()
        {
            List<BackupInfo> backups = List();
            for (int i = 0; i < backups.Count; i++)
            {
                if (backups[i].IsAuto)
                {
                    return backups[i].CreatedAt;
                }
            }

            return null;
        }

        /// <summary>지금 내용을 백업 파일로 남긴다. 자동 백업이면 오래된 자동 백업을 정리한다.</summary>
        public bool TryCreate(bool isAuto, out BackupInfo info)
        {
            DateTime now = _clock.Now;
            string path = Path.Combine(_folder, (isAuto ? AutoPrefix : ManualPrefix) + now.ToString(TimeFormat, CultureInfo.InvariantCulture) + Extension);
            info = new BackupInfo(path, now, isAuto);

            BackupData data = new BackupData();
            data.CreatedTicks = now.Ticks;
            data.Schedules = _schedules.Export();
            data.Todos = _todos.Export();
            data.Memos = _memos.Export();

            try
            {
                Directory.CreateDirectory(_folder);
                string temp = path + ".tmp";
                File.WriteAllText(temp, SecretVault.ProtectBackup(JsonUtility.ToJson(data, true)));
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                File.Move(temp, path);
            }
            catch (Exception exception)
            {
                Log.Error($"[Backup] 백업을 쓰지 못했다: {exception.Message}");
                return false;
            }

            if (isAuto)
            {
                PruneAuto();
            }

            Log.Info($"[Backup] 백업을 만들었다: {path}");
            return true;
        }

        /// <summary>백업 파일로 되돌린다. 먼저 지금 상태를 자동 백업으로 남긴다.</summary>
        public bool TryRestore(string path)
        {
            BackupData data;
            try
            {
                if (SecretVault.TryUnprotectBackup(File.ReadAllText(path), out string json) == false)
                {
                    Log.Error("[Backup] 암호화된 백업인데 풀 수 없다(다른 비밀번호로 만든 백업이거나 손상됨).");
                    return false;
                }

                data = JsonUtility.FromJson<BackupData>(json);
            }
            catch (Exception exception)
            {
                Log.Error($"[Backup] 백업 파일을 읽지 못했다: {exception.Message}");
                return false;
            }

            if (data == null || data.IsRestorable == false)
            {
                Log.Error($"[Backup] 되돌릴 수 없는 백업 파일이다(버전 {data?.Version}).");
                return false;
            }

            if (TryCreate(true, out _) == false)
            {
                Log.Error("[Backup] 지금 상태를 먼저 백업하지 못해 되돌리지 않는다.");
                return false;
            }

            PrepareForSync(data, _clock.Now.Ticks);
            bool isSaved = _schedules.Replace(data.Schedules);
            isSaved &= _todos.Replace(data.Todos);
            isSaved &= _memos.Replace(data.Memos);
            Log.Info($"[Backup] 백업으로 되돌렸다: {path}");
            return isSaved;
        }

        /// <summary>모든 백업 파일을 풀어 읽습니다(경로 → JSON). 풀 수 없는 파일은 빼고 경고합니다.</summary>
        public Dictionary<string, string> ReadAllPlain()
        {
            Dictionary<string, string> results = new Dictionary<string, string>();
            List<BackupInfo> backups = List();
            for (int i = 0; i < backups.Count; i++)
            {
                try
                {
                    if (SecretVault.TryUnprotectBackup(File.ReadAllText(backups[i].Path), out string json))
                    {
                        results[backups[i].Path] = json;
                    }
                    else
                    {
                        Log.Warning($"[Backup] 풀 수 없는 백업은 그대로 둔다: {Path.GetFileName(backups[i].Path)}");
                    }
                }
                catch (Exception exception)
                {
                    Log.Warning($"[Backup] 백업을 읽지 못했다: {exception.Message}");
                }
            }

            return results;
        }

        /// <summary>ReadAllPlain 으로 읽은 내용을 지금 상태(비밀 모드면 암호화)로 다시 씁니다. 다 썼으면 true.</summary>
        public bool WriteAll(Dictionary<string, string> plainByPath)
        {
            bool isAllWritten = true;
            foreach (KeyValuePair<string, string> pair in plainByPath)
            {
                try
                {
                    string temp = pair.Key + ".tmp";
                    File.WriteAllText(temp, SecretVault.ProtectBackup(pair.Value));
                    File.Delete(pair.Key);
                    File.Move(temp, pair.Key);
                }
                catch (Exception exception)
                {
                    isAllWritten = false;
                    Log.Warning($"[Backup] 백업을 다시 쓰지 못했다: {exception.Message}");
                }
            }

            return isAllWritten;
        }

        #endregion

        #region Private Helpers

        //== 드라이브 동기화가 다른 기기에 남은 옛 내용으로 되돌린 것을 다시 덮어쓰지 않게, 되돌릴 내용이 이기도록 고친다(SyncRestore)
        private void PrepareForSync(BackupData data, long nowTicks)
        {
            data.Schedules.Entries = data.Schedules.Entries ?? new List<ScheduleEntry>();
            data.Schedules.Deleted = data.Schedules.Deleted ?? new List<SyncTombstone>();
            data.Todos.Entries = data.Todos.Entries ?? new List<TodoEntry>();
            data.Todos.Deleted = data.Todos.Deleted ?? new List<SyncTombstone>();
            data.Memos.Entries = data.Memos.Entries ?? new List<MemoEntry>();
            data.Memos.Deleted = data.Memos.Deleted ?? new List<SyncTombstone>();

            SyncRestore.Prepare(_schedules.GetAll(), data.Schedules.Entries, data.Schedules.Deleted, e => e.SyncId, (e, id) => e.SyncId = id, e => e.UpdatedTicks, (e, t) => e.UpdatedTicks = t, nowTicks);
            SyncRestore.Prepare(_todos.GetAll(), data.Todos.Entries, data.Todos.Deleted, e => e.SyncId, (e, id) => e.SyncId = id, e => e.UpdatedTicks, (e, t) => e.UpdatedTicks = t, nowTicks);
            SyncRestore.Prepare(_memos.GetAll(), data.Memos.Entries, data.Memos.Deleted, e => e.SyncId, (e, id) => e.SyncId = id, e => e.UpdatedTicks, (e, t) => e.UpdatedTicks = t, nowTicks);
        }

        private void PruneAuto()
        {
            List<BackupInfo> backups = List();
            int autoCount = 0;
            for (int i = 0; i < backups.Count; i++)
            {
                if (backups[i].IsAuto == false || ++autoCount <= AutoKeepCount)
                {
                    continue;
                }

                try
                {
                    File.Delete(backups[i].Path);
                }
                catch (Exception exception)
                {
                    Log.Warning($"[Backup] 오래된 자동 백업을 지우지 못했다: {exception.Message}");
                }
            }
        }

        private static bool TryParseName(string fileName, out DateTime createdAt, out bool isAuto)
        {
            createdAt = default;
            isAuto = fileName.StartsWith(AutoPrefix, StringComparison.Ordinal);
            string prefix = isAuto ? AutoPrefix : ManualPrefix;
            if (fileName.StartsWith(prefix, StringComparison.Ordinal) == false || fileName.EndsWith(Extension, StringComparison.Ordinal) == false)
            {
                return false;
            }

            string stamp = fileName.Substring(prefix.Length, fileName.Length - prefix.Length - Extension.Length);
            return DateTime.TryParseExact(stamp, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out createdAt);
        }

        #endregion
    }
}

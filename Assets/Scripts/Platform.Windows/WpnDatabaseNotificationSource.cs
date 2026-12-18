using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using DesktopSchedule.Core.Notification;
using UnityEngine;

namespace DesktopSchedule.Platform.Windows
{
    /// <summary>
    /// Windows 알림 센터 저장소(wpndatabase.db)를 읽기 전용으로 열어 토스트 알림을 가져옵니다. 알림 수집 B안입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 파일: %LocalAppData%\Microsoft\Windows\Notifications\wpndatabase.db (SQLite, WAL). Windows 가 계속 쓰고 있으므로 읽기 전용으로 열고 잠겨 있으면 잠깐 기다립니다.
    /// SQLite 는 Windows 10 이상에 들어 있는 winsqlite3.dll 을 씁니다(따로 넣을 DLL 없음).
    /// </para>
    /// <para>
    /// 표: Notification(Id, HandlerId, Type, Payload, ArrivalTime …), NotificationHandler(RecordId, PrimaryId = 앱 식별자 AUMID).
    /// 토스트(Type = 'toast')만 읽고, Id 는 새 알림마다 커지므로 증분 수집 기준으로 씁니다. 알림 센터에서 지운 알림은 표에서 사라집니다.
    /// 공개된 형식이 아니라 Windows 업데이트로 바뀔 수 있습니다. 쿼리가 실패하면 오류를 한 번 남기고 IsAvailable 을 끕니다(앱은 계속 동작).
    /// </para>
    /// <para>
    /// 앱이 Windows 알림을 써야 잡힙니다. Slack 은 설정의 알림 방식이 Windows 알림 센터여야 하고, 자체 팝업만 띄우는 앱은 잡히지 않습니다.
    /// Windows 가 아닌 환경에서는 IsAvailable 이 false 입니다(에디터도 Windows 면 동작).
    /// </para>
    /// </remarks>
    public sealed class WpnDatabaseNotificationSource : INotificationSource, IDisposable
    {
        #region Constants

        private const int BusyTimeoutMilliseconds = 200;

        private const string FetchSql =
            "SELECT n.Id, h.PrimaryId, n.Payload, n.ArrivalTime FROM Notification n " +
            "LEFT JOIN NotificationHandler h ON n.HandlerId = h.RecordId " +
            "WHERE n.Type = 'toast' AND n.Id > ?1 ORDER BY n.Id LIMIT 200";

        private const string ActiveSql = "SELECT Id FROM Notification WHERE Type = 'toast' AND Id >= ?1";

        private const string MaxIdSql = "SELECT IFNULL(MAX(Id), 0) FROM Notification";

        //== 진단: 알림 앱으로 등록된 앱마다 지금 남아 있는 토스트 수
        private const string SummarySql =
            "SELECT h.PrimaryId, COUNT(n.Id) FROM NotificationHandler h " +
            "LEFT JOIN Notification n ON n.HandlerId = h.RecordId AND n.Type = 'toast' " +
            "GROUP BY h.RecordId ORDER BY COUNT(n.Id) DESC";

        #endregion

        #region Fields

        private readonly NotificationAppResolver _resolver;
        private readonly string _path;

        private IntPtr _db;
        private bool _isBroken;

        #endregion

        #region Initialization

        public WpnDatabaseNotificationSource(NotificationAppResolver resolver = null)
        {
            _resolver = resolver ?? NotificationAppResolver.Default;
            _path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Notifications", "wpndatabase.db");
        }

        #endregion

        #region Properties

        public bool IsAvailable
        {
            get { return IsSupportedPlatform && _isBroken == false && File.Exists(_path); }
        }

        /// <summary>읽는 파일 경로.</summary>
        public string DatabasePath
        {
            get { return _path; }
        }

        private static bool IsSupportedPlatform
        {
            get
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                return true;
#else
                return false;
#endif
            }
        }

        #endregion

        #region Public API

        public int Fetch(long sinceId, List<NotificationItem> results)
        {
            if (IsAvailable == false || EnsureOpen() == false)
            {
                return 0;
            }

            int count = 0;
            IntPtr statement = Prepare(FetchSql);
            if (statement == IntPtr.Zero)
            {
                return 0;
            }

            try
            {
                Sqlite.sqlite3_bind_int64(statement, 1, sinceId);
                DateTime now = DateTime.Now;
                int step;
                while ((step = Sqlite.sqlite3_step(statement)) == Sqlite.Row)
                {
                    long id = Sqlite.sqlite3_column_int64(statement, 0);
                    string appId = ReadText(statement, 1);
                    string payload = ReadText(statement, 2);
                    DateTime arrivedAt = ToastPayload.FromFileTime(Sqlite.sqlite3_column_int64(statement, 3), now);

                    ToastPayload.TryParse(payload, out string title, out string body);
                    results.Add(new NotificationItem(id, appId, _resolver.Resolve(appId), title, body, arrivedAt));
                    count++;
                }

                if (step != Sqlite.Done)
                {
                    ReportStepError(step);
                }
            }
            finally
            {
                Sqlite.sqlite3_finalize(statement);
            }

            return count;
        }

        public bool CollectActiveIds(long fromId, ICollection<long> results)
        {
            if (IsAvailable == false || EnsureOpen() == false)
            {
                return false;
            }

            IntPtr statement = Prepare(ActiveSql);
            if (statement == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                Sqlite.sqlite3_bind_int64(statement, 1, fromId);
                int step;
                while ((step = Sqlite.sqlite3_step(statement)) == Sqlite.Row)
                {
                    results.Add(Sqlite.sqlite3_column_int64(statement, 0));
                }

                if (step != Sqlite.Done)
                {
                    ReportStepError(step);
                    return false;
                }

                return true;
            }
            finally
            {
                Sqlite.sqlite3_finalize(statement);
            }
        }

        /// <summary>지금 저장소에서 가장 큰 알림 ID. 읽지 못하면 -1.</summary>
        public long GetLatestId()
        {
            if (IsAvailable == false || EnsureOpen() == false)
            {
                return -1;
            }

            IntPtr statement = Prepare(MaxIdSql);
            if (statement == IntPtr.Zero)
            {
                return -1;
            }

            try
            {
                return Sqlite.sqlite3_step(statement) == Sqlite.Row ? Sqlite.sqlite3_column_int64(statement, 0) : -1;
            }
            finally
            {
                Sqlite.sqlite3_finalize(statement);
            }
        }

        /// <summary>
        /// 진단용. Windows 에 알림 앱으로 등록된 앱과, 지금 알림 센터에 남은 그 앱의 토스트 수를 채웁니다. 알림 내용은 읽지 않습니다.
        /// </summary>
        /// <returns>읽었으면 true.</returns>
        public bool CollectSummary(List<NotificationSourceSummary> results)
        {
            results.Clear();
            if (IsAvailable == false || EnsureOpen() == false)
            {
                return false;
            }

            IntPtr statement = Prepare(SummarySql);
            if (statement == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                int step;
                while ((step = Sqlite.sqlite3_step(statement)) == Sqlite.Row)
                {
                    string appId = ReadText(statement, 0);
                    int count = (int)Sqlite.sqlite3_column_int64(statement, 1);
                    results.Add(new NotificationSourceSummary(appId, _resolver.Resolve(appId), count));
                }

                if (step != Sqlite.Done)
                {
                    ReportStepError(step);
                    return false;
                }

                return true;
            }
            finally
            {
                Sqlite.sqlite3_finalize(statement);
            }
        }

        public void Dispose()
        {
            Close();
        }

        #endregion

        #region Private Helpers

        private bool EnsureOpen()
        {
            if (_db != IntPtr.Zero)
            {
                return true;
            }

            try
            {
                int result = Sqlite.sqlite3_open_v2(Utf8(_path), out _db, Sqlite.OpenReadOnly, IntPtr.Zero);
                if (result != Sqlite.Ok)
                {
                    Debug.LogError($"[Notification] 알림 저장소를 열지 못했다({result}): {_path}");
                    Close();
                    _isBroken = true;
                    return false;
                }

                Sqlite.sqlite3_busy_timeout(_db, BusyTimeoutMilliseconds);
                return true;
            }
            catch (Exception exception) when (exception is DllNotFoundException || exception is EntryPointNotFoundException)
            {
                Debug.LogError($"[Notification] winsqlite3.dll 을 쓸 수 없어 알림 수집을 끈다.\n{exception.Message}");
                _db = IntPtr.Zero;
                _isBroken = true;
                return false;
            }
        }

        private IntPtr Prepare(string sql)
        {
            int result = Sqlite.sqlite3_prepare_v2(_db, Utf8(sql), -1, out IntPtr statement, IntPtr.Zero);
            if (result == Sqlite.Ok)
            {
                return statement;
            }

            //== 표나 열 이름이 바뀐 경우(Windows 업데이트). 반복해서 오류를 남기지 않도록 끈다
            Debug.LogError($"[Notification] 알림 저장소 형식을 읽지 못해 알림 수집을 끈다({result}): {ErrorMessage()}");
            if (statement != IntPtr.Zero)
            {
                Sqlite.sqlite3_finalize(statement);
            }

            _isBroken = true;
            Close();
            return IntPtr.Zero;
        }

        //== 잠김·바쁨은 다음 폴링에서 다시 한다. 그 밖의 오류는 연결을 닫고 다음에 다시 연다
        private void ReportStepError(int step)
        {
            if (step == Sqlite.Busy || step == Sqlite.Locked)
            {
                return;
            }

            Debug.LogWarning($"[Notification] 알림 저장소 읽기 오류({step}): {ErrorMessage()}");
            Close();
        }

        private void Close()
        {
            if (_db == IntPtr.Zero)
            {
                return;
            }

            Sqlite.sqlite3_close_v2(_db);
            _db = IntPtr.Zero;
        }

        private string ErrorMessage()
        {
            if (_db == IntPtr.Zero)
            {
                return string.Empty;
            }

            IntPtr message = Sqlite.sqlite3_errmsg(_db);
            return message == IntPtr.Zero ? string.Empty : PtrToUtf8(message, -1);
        }

        //== TEXT 든 BLOB 이든 UTF-8 글로 읽는다. 알림 XML 은 BLOB 으로 저장되어 있다
        private static string ReadText(IntPtr statement, int column)
        {
            if (Sqlite.sqlite3_column_type(statement, column) == Sqlite.Null)
            {
                return string.Empty;
            }

            IntPtr data = Sqlite.sqlite3_column_blob(statement, column);
            int length = Sqlite.sqlite3_column_bytes(statement, column);
            return data == IntPtr.Zero || length <= 0 ? string.Empty : PtrToUtf8(data, length);
        }

        private static string PtrToUtf8(IntPtr pointer, int length)
        {
            if (length < 0)
            {
                length = 0;
                while (Marshal.ReadByte(pointer, length) != 0)
                {
                    length++;
                }
            }

            byte[] bytes = new byte[length];
            Marshal.Copy(pointer, bytes, 0, length);
            return Encoding.UTF8.GetString(bytes);
        }

        private static byte[] Utf8(string text)
        {
            byte[] encoded = Encoding.UTF8.GetBytes(text);
            byte[] terminated = new byte[encoded.Length + 1];
            Buffer.BlockCopy(encoded, 0, terminated, 0, encoded.Length);
            return terminated;
        }

        #endregion

        #region Native

        //== Windows 내장 SQLite(winsqlite3.dll). 64비트에서는 호출 규약이 하나라 StdCall 표기는 32비트용이다
        private static class Sqlite
        {
            public const int Ok = 0;
            public const int Busy = 5;
            public const int Locked = 6;
            public const int Row = 100;
            public const int Done = 101;
            public const int Null = 5;
            public const int OpenReadOnly = 0x00000001;

            private const string Library = "winsqlite3";

            [DllImport(Library, CallingConvention = CallingConvention.StdCall)]
            public static extern int sqlite3_open_v2(byte[] filename, out IntPtr db, int flags, IntPtr vfs);

            [DllImport(Library, CallingConvention = CallingConvention.StdCall)]
            public static extern int sqlite3_close_v2(IntPtr db);

            [DllImport(Library, CallingConvention = CallingConvention.StdCall)]
            public static extern int sqlite3_busy_timeout(IntPtr db, int milliseconds);

            [DllImport(Library, CallingConvention = CallingConvention.StdCall)]
            public static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int length, out IntPtr statement, IntPtr tail);

            [DllImport(Library, CallingConvention = CallingConvention.StdCall)]
            public static extern int sqlite3_bind_int64(IntPtr statement, int index, long value);

            [DllImport(Library, CallingConvention = CallingConvention.StdCall)]
            public static extern int sqlite3_step(IntPtr statement);

            [DllImport(Library, CallingConvention = CallingConvention.StdCall)]
            public static extern int sqlite3_finalize(IntPtr statement);

            [DllImport(Library, CallingConvention = CallingConvention.StdCall)]
            public static extern long sqlite3_column_int64(IntPtr statement, int column);

            [DllImport(Library, CallingConvention = CallingConvention.StdCall)]
            public static extern IntPtr sqlite3_column_blob(IntPtr statement, int column);

            [DllImport(Library, CallingConvention = CallingConvention.StdCall)]
            public static extern int sqlite3_column_bytes(IntPtr statement, int column);

            [DllImport(Library, CallingConvention = CallingConvention.StdCall)]
            public static extern int sqlite3_column_type(IntPtr statement, int column);

            [DllImport(Library, CallingConvention = CallingConvention.StdCall)]
            public static extern IntPtr sqlite3_errmsg(IntPtr db);
        }

        #endregion
    }
}

using System;
using System.Collections.Generic;
using System.Text;
using Cocoa.Lib.Save;
using Cocoa.Lib.Security;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Secret;

namespace DesktopSchedule.Data.Secret
{
    /// <summary>
    /// 비밀 모드의 저장소 쪽 일. 잠금 기록 읽고 쓰기, 앱 데이터 저장소(SaveManager.Default)를 비밀번호 키로 암호화된 저장소로 바꾸기, 이미 있는 데이터 옮기기, 백업 파일 암호화.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 잠금 기록(SecretRecord: 소금, 반복 횟수, 확인값)은 persistentDataPath/secret 에 평문으로 둡니다. 비밀번호도 키도 들어 있지 않아 읽혀도 괜찮습니다.
    /// 데이터 키는 잠금을 푼 동안 메모리(CurrentKey)에만 있고 파일에 쓰지 않습니다.
    /// </para>
    /// <para>
    /// 켜면 Default 저장소를 EncryptedSaveStorage(같은 폴더, 비밀번호 키)로 바꾸고 모든 키를 다시 써서 암호화합니다. 파일 저장소는 쓸 때 이전 파일을 .bak 로 남기므로
    /// 두 번 써서 평문 .bak 가 남지 않게 합니다. 끄면 반대로 평문으로 되돌립니다. 백업 파일(문서 폴더)도 같은 키로 암호화합니다(ProtectBackup).
    /// </para>
    /// <para>
    /// 비밀번호를 바꿀 때는 새 기록을 lock_next 에 먼저 쓰고 데이터를 옮긴 뒤 lock 으로 바꿉니다. 중간에 꺼지면 잠금 화면이 두 기록을 모두 시도합니다.
    /// 메인 스레드에서만 다룹니다.
    /// </para>
    /// </remarks>
    public static class SecretVault
    {
        #region Constants

        private const string RecordKey = "lock";
        private const string NextRecordKey = "lock_next";

        //== 암호화한 백업 파일의 첫 줄
        public const string BackupMarker = "DSENC1";
        private static readonly byte[] BackupAssociatedData = Encoding.UTF8.GetBytes("DesktopSchedule.Backup");
        private static readonly byte[] SyncAssociatedData = Encoding.UTF8.GetBytes("DesktopSchedule.Sync");

        #endregion

        #region Fields

        private static SaveManager _records;
        private static byte[] _currentKey;
        private static AuthenticatedCipher _backupCipher;

        #endregion

        #region Properties

        /// <summary>비밀 모드가 켜져 있는지(잠금 기록이 있는지).</summary>
        public static bool IsEnabled
        {
            get { return Records.Exists(RecordKey) || Records.Exists(NextRecordKey); }
        }

        /// <summary>지금 잠금을 푼 상태인지(데이터 키를 들고 있는지).</summary>
        public static bool IsUnlocked
        {
            get { return _currentKey != null; }
        }

        private static SaveManager Records
        {
            get
            {
                if (_records == null)
                {
                    _records = new SaveManager(new FileSaveStorage("secret", ".json"));
                }

                return _records;
            }
        }

        #endregion

        #region Public API - Records

        public static SecretRecord LoadRecord()
        {
            return Load(RecordKey);
        }

        /// <summary>비밀번호를 바꾸다 끊긴 경우의 새 기록. 없으면 null.</summary>
        public static SecretRecord LoadPendingRecord()
        {
            return Load(NextRecordKey);
        }

        #endregion

        #region Public API - Storage

        /// <summary>잠금을 풀었습니다. 앱 데이터를 이 키로 읽고 쓰게 합니다. 앱의 다른 부분이 데이터를 읽기 전에 불러야 합니다.</summary>
        public static void Unlock(byte[] key)
        {
            SetCurrentKey(key);
            SaveManager.Default.Configure(storage: CreateEncryptedStorage(key));
            Log.Info("[Secret] 잠금을 풀었다.");
        }

        /// <summary>비밀 모드를 켭니다. 기록을 먼저 쓰고, 지금 데이터를 모두 키로 암호화해 다시 씁니다.</summary>
        public static bool Enable(SecretRecord record, byte[] key)
        {
            if (SaveRecord(RecordKey, record) == false)
            {
                return false;
            }

            ISaveStorage from = SaveManager.Default.Storage;
            ISaveStorage to = CreateEncryptedStorage(key);
            bool isMoved = Move(from, to);
            SaveManager.Default.Configure(storage: to);
            SetCurrentKey(key);
            Log.Info("[Secret] 비밀 모드를 켰다.");
            return isMoved;
        }

        /// <summary>비밀번호를 바꿉니다. 지금 잠금을 푼 상태여야 합니다.</summary>
        public static bool ChangeKey(SecretRecord record, byte[] key)
        {
            if (IsUnlocked == false || SaveRecord(NextRecordKey, record) == false)
            {
                return false;
            }

            byte[] oldKey = _currentKey;
            ISaveStorage from = SaveManager.Default.Storage;
            ISaveStorage to = CreateEncryptedStorage(key);
            bool isMoved = Move(from, to);
            SaveManager.Default.Configure(storage: to);
            SetCurrentKey(key);
            SaveRecord(RecordKey, record);
            Records.Delete(NextRecordKey);
            Array.Clear(oldKey, 0, oldKey.Length);
            Log.Info("[Secret] 비밀번호를 바꿨다.");
            return isMoved;
        }

        /// <summary>비밀 모드를 끕니다. 데이터를 평문으로 되돌린 뒤 기록을 지웁니다.</summary>
        public static bool Disable()
        {
            if (IsUnlocked == false)
            {
                return false;
            }

            ISaveStorage from = SaveManager.Default.Storage;
            ISaveStorage to = new FileSaveStorage();
            bool isMoved = Move(from, to);
            SaveManager.Default.Configure(storage: to);
            if (isMoved)
            {
                Records.Delete(RecordKey);
                Records.Delete(NextRecordKey);
            }

            SetCurrentKey(null);
            Log.Info("[Secret] 비밀 모드를 껐다.");
            return isMoved;
        }

        /// <summary>
        /// 비밀번호를 잊었을 때: 암호화된 앱 데이터와 잠금 기록을 지우고 처음부터 시작합니다. 되돌릴 수 없습니다. 문서 폴더의 백업 파일은 남깁니다.
        /// </summary>
        public static void ResetEverything()
        {
            new FileSaveStorage().DeleteAll();
            Records.Delete(RecordKey);
            Records.Delete(NextRecordKey);
            SetCurrentKey(null);
            Log.Warning("[Secret] 비밀번호를 잊어 앱 데이터를 지웠다.");
        }

        #endregion

        #region Public API - Backup

        /// <summary>백업 파일에 쓸 글. 잠금을 푼 비밀 모드면 암호화하고, 아니면 그대로.</summary>
        public static string ProtectBackup(string json)
        {
            return Seal(json, BackupAssociatedData);
        }

        /// <summary>백업 파일 글을 JSON 으로. 암호화된 것을 풀 키가 없거나 맞지 않으면 false.</summary>
        public static bool TryUnprotectBackup(string text, out string json)
        {
            return TryOpen(text, BackupAssociatedData, out json);
        }

        /// <summary>드라이브에 올릴 동기화 파일 글. 잠금을 푼 비밀 모드면 백업과 같은 키로 암호화하고, 아니면 그대로.</summary>
        public static string ProtectSync(string json)
        {
            return Seal(json, SyncAssociatedData);
        }

        /// <summary>받은 동기화 파일 글을 JSON 으로. 암호화된 것을 풀 키가 없거나 맞지 않으면(다른 비밀번호·다른 PC 의 키) false.</summary>
        public static bool TryUnprotectSync(string text, out string json)
        {
            return TryOpen(text, SyncAssociatedData, out json);
        }

        /// <summary>백업 파일 글이 암호화된 것인지.</summary>
        public static bool IsProtectedBackup(string text)
        {
            return text != null && text.StartsWith(BackupMarker, StringComparison.Ordinal);
        }

        #endregion

        #region Private Helpers

        private static string Seal(string json, byte[] associatedData)
        {
            if (_backupCipher == null)
            {
                return json;
            }

            byte[] sealedData = _backupCipher.Encrypt(Encoding.UTF8.GetBytes(json), associatedData);
            return BackupMarker + "\n" + Convert.ToBase64String(sealedData);
        }

        private static bool TryOpen(string text, byte[] associatedData, out string json)
        {
            json = null;
            if (text == null)
            {
                return false;
            }

            if (text.StartsWith(BackupMarker, StringComparison.Ordinal) == false)
            {
                json = text;
                return true;
            }

            if (_backupCipher == null)
            {
                return false;
            }

            try
            {
                byte[] sealedData = Convert.FromBase64String(text.Substring(BackupMarker.Length).Trim());
                if (_backupCipher.TryDecrypt(sealedData, out byte[] plain, associatedData) == false)
                {
                    return false;
                }

                json = Encoding.UTF8.GetString(plain);
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private static SecretRecord Load(string key)
        {
            LoadResult<SecretRecord> result = Records.Load<SecretRecord>(key);
            return result.IsSuccess ? result.Value : null;
        }

        private static bool SaveRecord(string key, SecretRecord record)
        {
            SaveResult result = Records.Save(key, record);
            if (result.IsSuccess == false)
            {
                Log.Error($"[Secret] 잠금 기록을 쓰지 못했다({result.Status}).");
            }

            return result.IsSuccess;
        }

        private static EncryptedSaveStorage CreateEncryptedStorage(byte[] key)
        {
            //== 비밀 모드 전의 평문 데이터도 읽어(다음 저장부터 암호화) 옮기다 끊긴 경우에도 열리게 한다
            return new EncryptedSaveStorage(new FileSaveStorage(), new FixedSaveKeyProvider(key), true);
        }

        //== 모든 키를 from 에서 읽어 to 에 두 번 쓴다(두 번째 쓰기로 이전 내용이 담긴 .bak 도 같은 형식이 된다)
        private static bool Move(ISaveStorage from, ISaveStorage to)
        {
            SaveManager.Default.FlushPending();
            IReadOnlyList<string> keys = from.GetAllKeys();
            bool isAllMoved = true;
            for (int i = 0; i < keys.Count; i++)
            {
                if (from.TryRead(keys[i], out string raw) == false)
                {
                    Log.Warning($"[Secret] {keys[i]} 를 읽지 못해 옮기지 못했다.");
                    isAllMoved = false;
                    continue;
                }

                isAllMoved &= to.Write(keys[i], raw) && to.Write(keys[i], raw);
            }

            return isAllMoved;
        }

        private static void SetCurrentKey(byte[] key)
        {
            if (_currentKey != null && _currentKey != key)
            {
                Array.Clear(_currentKey, 0, _currentKey.Length);
            }

            _currentKey = key;
            _backupCipher = key != null ? new AuthenticatedCipher(key) : null;
        }

        #endregion

        #region Nested Types

        //== 메모리에 든 키를 그대로 주는 공급자
        private sealed class FixedSaveKeyProvider : ISaveKeyProvider
        {
            private readonly byte[] _key;

            public FixedSaveKeyProvider(byte[] key)
            {
                _key = key ?? throw new ArgumentNullException(nameof(key));
            }

            public bool TryGetKey(out byte[] key)
            {
                key = _key;
                return true;
            }
        }

        #endregion
    }
}

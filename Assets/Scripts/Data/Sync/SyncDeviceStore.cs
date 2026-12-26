using Cocoa.Lib.Save;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Sync;

namespace DesktopSchedule.Data.Sync
{
    /// <summary>
    /// 이 PC 의 동기화 기기 ID 를 persistentDataPath/sync 에 한 번 만들어 둡니다.
    /// </summary>
    /// <remarks>
    /// ID 는 무작위 GUID 라 사용자·PC 이름을 담지 않아 평문으로 둡니다. 비밀 모드로 잠겨 있어도 읽을 수 있게 앱 데이터 저장소(SaveManager.Default)와 따로 둡니다.
    /// 지우면 다음 동기화 때 새 기기로 올라가고, 드라이브의 예전 파일은 다른 기기 것으로 합쳐집니다(내용이 같아 해가 없음).
    /// </remarks>
    public static class SyncDeviceStore
    {
        #region Constants

        private const string DeviceKey = "device";

        #endregion

        #region Fields

        private static SaveManager _store;
        private static string _deviceId;

        #endregion

        #region Public API

        /// <summary>이 PC 의 기기 ID. 처음 부를 때 만들고 저장합니다.</summary>
        public static string GetOrCreate()
        {
            if (string.IsNullOrEmpty(_deviceId) == false)
            {
                return _deviceId;
            }

            if (_store == null)
            {
                _store = new SaveManager(new FileSaveStorage("sync", ".json"));
            }

            LoadResult<string> result = _store.Load<string>(DeviceKey);
            if (result.IsSuccess && string.IsNullOrEmpty(result.Value) == false)
            {
                _deviceId = result.Value;
                return _deviceId;
            }

            _deviceId = SyncIds.NewDeviceId();
            SaveResult saved = _store.Save(DeviceKey, _deviceId);
            if (saved.IsSuccess == false)
            {
                Log.Warning($"[Sync] 기기 ID 를 저장하지 못했다({saved.Status}). 이번 실행 동안만 쓴다.");
            }

            return _deviceId;
        }

        #endregion
    }
}

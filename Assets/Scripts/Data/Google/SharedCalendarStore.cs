using Cocoa.Lib.Save;
using Cocoa.Lib.Util;

namespace DesktopSchedule.Data.Google
{
    /// <summary>
    /// 앱이 만든 공유 캘린더의 구글 캘린더 ID 를 persistentDataPath/share 에 둡니다.
    /// </summary>
    /// <remarks>
    /// ID 는 구글이 정한 무작위 값(...@group.calendar.google.com)이라 평문으로 둡니다. 이 기기에서 공유 캘린더를 만든 기록이라 동기화하지 않습니다.
    /// 공유 캘린더는 PC 한 대가 올리는 것을 전제로 합니다(다른 PC 에서 올리면 그 PC 계정에 공유 캘린더가 따로 생김).
    /// </remarks>
    public static class SharedCalendarStore
    {
        #region Constants

        private const string CalendarKey = "calendar";

        #endregion

        #region Fields

        private static SaveManager _store;
        private static string _calendarId;
        private static bool _isLoaded;

        #endregion

        #region Public API

        /// <summary>공유 캘린더 ID. 아직 만들지 않았으면 null.</summary>
        public static string Load()
        {
            if (_isLoaded)
            {
                return _calendarId;
            }

            _isLoaded = true;
            LoadResult<string> result = Store.Load<string>(CalendarKey);
            _calendarId = result.IsSuccess && string.IsNullOrEmpty(result.Value) == false ? result.Value : null;
            return _calendarId;
        }

        /// <summary>공유 캘린더를 만들었는지(한 번이라도 올렸는지).</summary>
        public static bool Exists()
        {
            return string.IsNullOrEmpty(Load()) == false;
        }

        public static void Save(string calendarId)
        {
            _calendarId = calendarId;
            _isLoaded = true;
            SaveResult saved = Store.Save(CalendarKey, calendarId);
            if (saved.IsSuccess == false)
            {
                Log.Warning($"[Google] 공유 캘린더 ID 를 저장하지 못했다({saved.Status}). 이번 실행 동안만 쓴다.");
            }
        }

        #endregion

        #region Private Helpers

        private static SaveManager Store
        {
            get
            {
                if (_store == null)
                {
                    _store = new SaveManager(new FileSaveStorage("share", ".json"));
                }

                return _store;
            }
        }

        #endregion
    }
}

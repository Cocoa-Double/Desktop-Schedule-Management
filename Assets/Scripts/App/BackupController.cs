using System;
using System.Collections.Generic;
using System.IO;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Data;
using DesktopSchedule.Data.Backup;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 백업을 다룹니다. 하루 한 번 자동 백업, 설정 창의 '지금 백업'·'되돌리기'·'폴더 열기', 결과를 말풍선으로 알리기. 씬에 하나만 둡니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 자동 백업은 설정(AppSettings.IsAutoBackup)이 켜져 있을 때, 시작할 때와 한 시간마다 마지막 자동 백업이 AutoInterval 보다 오래됐으면 만듭니다.
    /// 자동 백업은 최근 7개만 남깁니다(BackupService.AutoKeepCount). 직접 만든 백업은 지우지 않습니다.
    /// </para>
    /// <para>
    /// 되돌리기는 실수로 누르지 않도록 ConfirmSeconds 안에 한 번 더 눌러야 합니다. 되돌리기 전 상태도 자동 백업으로 남으므로 다시 돌아올 수 있습니다.
    /// 백업 목록은 폴더를 읽어야 해서 설정 창이 매 프레임 묻더라도 몇 초에 한 번만 다시 읽습니다.
    /// </para>
    /// <para>
    /// 캘린더 파일(.ics): 모든 일정을 내보내고, 가져오기 폴더·다운로드의 .ics 를 골라 가져옵니다(ScheduleIcsService). 결과는 말풍선으로 알립니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class BackupController : MonoBehaviour
    {
        #region Constants

        private static readonly TimeSpan AutoInterval = TimeSpan.FromHours(20);
        private const float CheckIntervalSeconds = 3600f;
        private const float ListRefreshSeconds = 3f;
        private const float ConfirmSeconds = 5f;

        #endregion

        #region Fields

        [SerializeField]
        private AppBootstrap _app;

        [Tooltip("자동 백업 설정을 읽을 곳.")]
        [SerializeField]
        private SettingsController _settings;

        [Tooltip("결과를 알릴 말풍선. 비우면 로그로만 남습니다.")]
        [SerializeField]
        private BubblePresenter _bubbles;

        private readonly List<BackupInfo> _backups = new List<BackupInfo>();
        private readonly List<string> _options = new List<string>();
        private readonly List<string> _icsPaths = new List<string>();
        private readonly List<string> _icsOptions = new List<string>();
        private float _icsRefreshedAt = float.NegativeInfinity;
        private int _icsIndex;
        private float _listRefreshedAt = float.NegativeInfinity;
        private int _optionsVersion = -1;
        private int _selectedIndex;
        private float _restoreArmedUntil = float.NegativeInfinity;

        #endregion

        #region Properties

        /// <summary>설정 창 드롭다운에 보일 백업 목록(최근 것이 먼저).</summary>
        public IReadOnlyList<string> Options
        {
            get
            {
                RefreshListIfStale();
                return _options;
            }
        }

        /// <summary>가져올 .ics 파일 목록(이름). 몇 초에 한 번만 다시 읽습니다.</summary>
        public IReadOnlyList<string> IcsOptions
        {
            get
            {
                RefreshIcsIfStale();
                return _icsOptions;
            }
        }

        public bool HasIcsFiles
        {
            get
            {
                RefreshIcsIfStale();
                return _icsPaths.Count > 0;
            }
        }

        public int SelectedIcsIndex
        {
            get { return _icsIndex; }
            set { _icsIndex = Mathf.Clamp(value, 0, Mathf.Max(0, _icsPaths.Count - 1)); }
        }

        public bool HasBackups
        {
            get
            {
                RefreshListIfStale();
                return _backups.Count > 0;
            }
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                _selectedIndex = Mathf.Clamp(value, 0, Mathf.Max(0, _backups.Count - 1));
                _restoreArmedUntil = float.NegativeInfinity;
            }
        }

        private BackupService Service
        {
            get { return _app != null ? _app.Backup : null; }
        }

        #endregion

        #region Initialization

        //== AppBootstrap 의 Awake 에서 저장소가 만들어진 뒤
        private void Start()
        {
            if (Service == null)
            {
                Log.Warning("[Backup] AppBootstrap 이 연결되지 않아 백업을 쓸 수 없다.");
                enabled = false;
                return;
            }

            InvokeRepeating(nameof(AutoBackupIfDue), 0f, CheckIntervalSeconds);
        }

        #endregion

        #region Public API

        /// <summary>지금 내용을 백업합니다(설정 창의 '지금 백업').</summary>
        public void CreateNow()
        {
            BackupService service = Service;
            if (service == null)
            {
                return;
            }

            bool isCreated = service.TryCreate(false, out BackupInfo info);
            ForceRefreshList();
            _selectedIndex = 0;
            Say(isCreated ? Texts.Format("bubble.backup.done", Path.GetFileName(info.Path)) : Texts.Get("bubble.backup.failed"));
        }

        /// <summary>고른 백업으로 되돌립니다. 처음 누르면 확인을 묻고, ConfirmSeconds 안에 다시 누르면 되돌립니다.</summary>
        public void RestoreSelected()
        {
            BackupService service = Service;
            RefreshListIfStale();
            if (service == null || _backups.Count == 0)
            {
                return;
            }

            BackupInfo target = _backups[Mathf.Clamp(_selectedIndex, 0, _backups.Count - 1)];
            if (Time.unscaledTime > _restoreArmedUntil)
            {
                _restoreArmedUntil = Time.unscaledTime + ConfirmSeconds;
                Say(Texts.Format("bubble.backup.confirm", FormatBackup(target)));
                return;
            }

            _restoreArmedUntil = float.NegativeInfinity;
            bool isRestored = service.TryRestore(target.Path);
            ForceRefreshList();
            Say(Texts.Get(isRestored ? "bubble.backup.restored" : "bubble.backup.restore_failed"));
        }

        /// <summary>백업 폴더를 탐색기로 엽니다. 없으면 만듭니다.</summary>
        public void OpenFolder()
        {
            BackupService service = Service;
            if (service == null)
            {
                return;
            }

            try
            {
                Directory.CreateDirectory(service.Folder);
                Application.OpenURL(new Uri(service.Folder).AbsoluteUri);
            }
            catch (Exception exception)
            {
                Log.Warning($"[Backup] 백업 폴더를 열지 못했다: {exception.Message}");
            }
        }

        /// <summary>모든 일정을 .ics 로 내보냅니다.</summary>
        public void ExportIcs()
        {
            if (_app == null || _app.Schedules == null)
            {
                return;
            }

            bool isExported = ScheduleIcsService.TryExport(_app.Schedules.GetAll(), out string path);
            SayIcs(isExported ? Texts.Format("bubble.ics.exported", _app.Schedules.GetAll().Count, Path.GetFileName(path)) : Texts.Get("bubble.ics.failed"), OpenExportFolder);
        }

        /// <summary>공유를 켠 일정을 모두 남에게 보낼 .ics 로 만듭니다(메모·알람 없음).</summary>
        public void SendSharedIcs()
        {
            if (_app == null || _app.Schedules == null)
            {
                return;
            }

            List<ScheduleEntry> shared = new List<ScheduleEntry>();
            IReadOnlyList<ScheduleEntry> all = _app.Schedules.GetAll();
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].IsShared)
                {
                    shared.Add(all[i]);
                }
            }

            IcsSender.Send(shared, _bubbles);
        }

        /// <summary>고른 .ics 를 가져옵니다. 이 앱이 보낸 같은 일정은 고치고, 이미 있는 일정(제목·시작·종일이 같음)은 건너뜁니다.</summary>
        public void ImportSelectedIcs()
        {
            RefreshIcsIfStale();
            if (_app == null || _app.Schedules == null)
            {
                return;
            }

            if (_icsPaths.Count == 0)
            {
                SayIcs(Texts.Get("bubble.ics.no_file"), OpenImportFolder);
                return;
            }

            string path = _icsPaths[Mathf.Clamp(_icsIndex, 0, _icsPaths.Count - 1)];
            if (ScheduleIcsService.TryImport(path, _app.Schedules, out ScheduleIcsService.ImportSummary summary) == false)
            {
                SayIcs(Texts.Get("bubble.ics.failed"), null);
                return;
            }

            string body = Texts.Format("bubble.ics.imported", summary.Added, summary.Duplicates);
            if (summary.Updated > 0)
            {
                body += " " + Texts.Format("bubble.ics.updated", summary.Updated);
            }
            if (summary.Unsupported > 0)
            {
                body += " " + Texts.Format("bubble.ics.unsupported", summary.Unsupported);
            }

            SayIcs(body, null);
        }

        /// <summary>가져오기 폴더를 탐색기로 엽니다. 없으면 만듭니다.</summary>
        public void OpenImportFolder()
        {
            OpenPath(ScheduleIcsService.GetImportFolder());
            _icsRefreshedAt = float.NegativeInfinity;
        }

        #endregion

        #region Private Helpers

        private void RefreshIcsIfStale()
        {
            if (Time.unscaledTime - _icsRefreshedAt < ListRefreshSeconds)
            {
                return;
            }

            _icsRefreshedAt = Time.unscaledTime;
            _icsPaths.Clear();
            _icsOptions.Clear();
            _icsPaths.AddRange(ScheduleIcsService.ListCandidates());
            for (int i = 0; i < _icsPaths.Count; i++)
            {
                _icsOptions.Add(Path.GetFileName(_icsPaths[i]));
            }

            if (_icsOptions.Count == 0)
            {
                _icsOptions.Add(Texts.Get("settings.ics_none"));
            }

            _icsIndex = Mathf.Clamp(_icsIndex, 0, Mathf.Max(0, _icsPaths.Count - 1));
        }

        private void OpenExportFolder()
        {
            OpenPath(MemoExportService.GetFolder());
        }

        private static void OpenPath(string folder)
        {
            try
            {
                Directory.CreateDirectory(folder);
                Application.OpenURL(new Uri(folder).AbsoluteUri);
            }
            catch (Exception exception)
            {
                Log.Warning($"[Backup] 폴더를 열지 못했다: {exception.Message}");
            }
        }

        private void SayIcs(string body, Action onClick)
        {
            Log.Info($"[Ics] {body}");
            if (_bubbles != null)
            {
                _bubbles.Say(Texts.Get("bubble.ics.title"), body, onClick, onClick != null ? Texts.Get("bubble.hint.folder") : null);
            }
        }

        private void AutoBackupIfDue()
        {
            BackupService service = Service;
            bool isEnabled = _settings == null || _settings.Settings == null || _settings.Settings.IsAutoBackup;
            if (service == null || isEnabled == false)
            {
                return;
            }

            DateTime? last = service.GetLastAutoBackupAt();
            if (last.HasValue && DateTime.Now - last.Value < AutoInterval)
            {
                return;
            }

            //== 조용히 만든다. 실패만 로그(서비스가 남김)
            service.TryCreate(true, out _);
            ForceRefreshList();
        }

        private void RefreshListIfStale()
        {
            if (Time.unscaledTime - _listRefreshedAt < ListRefreshSeconds && _optionsVersion == Texts.Version)
            {
                return;
            }

            ForceRefreshList();
        }

        private void ForceRefreshList()
        {
            _listRefreshedAt = Time.unscaledTime;
            _optionsVersion = Texts.Version;
            _backups.Clear();
            _options.Clear();

            BackupService service = Service;
            if (service != null)
            {
                _backups.AddRange(service.List());
            }

            for (int i = 0; i < _backups.Count; i++)
            {
                _options.Add(FormatBackup(_backups[i]));
            }

            if (_options.Count == 0)
            {
                _options.Add(Texts.Get("settings.backup_none"));
            }

            _selectedIndex = Mathf.Clamp(_selectedIndex, 0, Mathf.Max(0, _backups.Count - 1));
        }

        private static string FormatBackup(BackupInfo info)
        {
            string time = Texts.FormatDate(info.CreatedAt, "format.backup_time");
            return info.IsAuto ? Texts.Format("settings.backup_item_auto", time) : time;
        }

        private void Say(string body)
        {
            Log.Info($"[Backup] {body}");
            if (_bubbles != null)
            {
                _bubbles.Say(Texts.Get("bubble.backup.title"), body, OpenFolder, null);
            }
        }

        #endregion
    }
}

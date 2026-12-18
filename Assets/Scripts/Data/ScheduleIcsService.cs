using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Schedule;

namespace DesktopSchedule.Data
{
    /// <summary>
    /// 일정을 .ics 파일로 내보내고 가져온다. 내용 읽기·쓰기는 Core IcsCalendar 가 한다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 내보내기: 문서\Desktop Schedule\Exports\schedules_yyyyMMdd_HHmmss.ics (UTF-8, BOM 없음 — 캘린더 앱들이 BOM 을 싫어한다).
    /// 가져오기 후보: 문서\Desktop Schedule\Imports 와 사용자 다운로드 폴더의 .ics, 최근 것부터 MaxCandidates 개.
    /// </para>
    /// <para>
    /// 가져올 때 제목·시작 시각·종일 여부가 같은 일정이 이미 있으면 건너뛴다(같은 파일을 두 번 가져와도 겹치지 않게).
    /// 가져온 일정은 새 일정으로 저장되며 구글 연동 정보는 없다.
    /// </para>
    /// </remarks>
    public static class ScheduleIcsService
    {
        #region Nested Types

        public struct ImportSummary
        {
            public int Added;
            public int Duplicates;
            public int Unsupported;
            public int Skipped;
        }

        #endregion

        #region Constants

        public const int MaxCandidates = 20;

        #endregion

        #region Public API

        public static string GetImportFolder()
        {
            return Path.Combine(Path.GetDirectoryName(MemoExportService.GetFolder()) ?? string.Empty, "Imports");
        }

        public static bool TryExport(IReadOnlyList<ScheduleEntry> entries, out string path)
        {
            DateTime now = DateTime.Now;
            string folder = MemoExportService.GetFolder();
            path = Path.Combine(folder, "schedules_" + now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".ics");
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(path, IcsCalendar.Export(entries, now), new UTF8Encoding(false));
                Log.Info($"[Ics] 일정 {entries?.Count ?? 0}개를 내보냈다: {path}");
                return true;
            }
            catch (Exception exception)
            {
                Log.Error($"[Ics] 일정을 내보내지 못했다: {exception.Message}");
                return false;
            }
        }

        /// <summary>가져올 수 있는 .ics 파일(가져오기 폴더·다운로드), 최근에 바뀐 것부터.</summary>
        public static List<string> ListCandidates()
        {
            List<FileInfo> files = new List<FileInfo>();
            AddFiles(GetImportFolder(), files);
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (string.IsNullOrEmpty(profile) == false)
            {
                AddFiles(Path.Combine(profile, "Downloads"), files);
            }

            files.Sort((a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
            List<string> paths = new List<string>();
            for (int i = 0; i < files.Count && paths.Count < MaxCandidates; i++)
            {
                paths.Add(files[i].FullName);
            }

            return paths;
        }

        public static bool TryImport(string path, IScheduleRepository repository, out ImportSummary summary)
        {
            summary = default;
            IcsCalendar.ImportResult result;
            try
            {
                result = IcsCalendar.Import(File.ReadAllText(path));
            }
            catch (Exception exception)
            {
                Log.Error($"[Ics] 파일을 읽지 못했다: {exception.Message}");
                return false;
            }

            HashSet<string> existing = new HashSet<string>(StringComparer.Ordinal);
            IReadOnlyList<ScheduleEntry> all = repository.GetAll();
            for (int i = 0; i < all.Count; i++)
            {
                existing.Add(Key(all[i]));
            }

            summary.Unsupported = result.Unsupported;
            summary.Skipped = result.Skipped;
            for (int i = 0; i < result.Entries.Count; i++)
            {
                ScheduleEntry entry = result.Entries[i];
                if (existing.Add(Key(entry)) == false)
                {
                    summary.Duplicates++;
                    continue;
                }

                if (repository.Upsert(entry) > 0)
                {
                    summary.Added++;
                }
                else
                {
                    summary.Skipped++;
                }
            }

            Log.Info($"[Ics] {Path.GetFileName(path)}: 추가 {summary.Added}, 중복 {summary.Duplicates}, 반복 일부 {summary.Unsupported}, 건너뜀 {summary.Skipped}");
            return true;
        }

        #endregion

        #region Private Helpers

        private static string Key(ScheduleEntry entry)
        {
            return (entry.Title ?? string.Empty).Trim() + "\n" + entry.StartTicks.ToString(CultureInfo.InvariantCulture) + "\n" + (entry.IsAllDay ? "1" : "0");
        }

        private static void AddFiles(string folder, List<FileInfo> files)
        {
            try
            {
                if (Directory.Exists(folder) == false)
                {
                    return;
                }

                string[] paths = Directory.GetFiles(folder, "*.ics");
                for (int i = 0; i < paths.Length; i++)
                {
                    files.Add(new FileInfo(paths[i]));
                }
            }
            catch (Exception exception)
            {
                Log.Warning($"[Ics] 폴더를 읽지 못했다({folder}): {exception.Message}");
            }
        }

        #endregion
    }
}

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
    /// 보내기(남에게): 같은 폴더에 일정 하나면 '제목_yyyyMMdd.ics', 여럿이면 shared_yyyyMMdd_HHmmss.ics. 메모·알람·D-Day 는 뺀다(IcsCalendar forSharing).
    /// 가져오기 후보: 문서\Desktop Schedule\Imports, 다운로드, 바탕화면, 카카오톡 받은 파일(문서\카카오톡 받은 파일)의 .ics, 최근 것부터 MaxCandidates 개.
    /// </para>
    /// <para>
    /// 가져올 때 이 앱이 쓴 UID 로 같은 일정(SyncId)이 있으면 그 일정을 고친다(받은 쪽에 없는 메모·알람은 지킴, IcsCalendar.MergeInto). 바뀐 게 없으면 중복으로 센다.
    /// 그 밖에는 제목·시작 시각·종일 여부가 같은 일정이 이미 있으면 건너뛴다(같은 파일을 두 번 가져와도 겹치지 않게). 새 일정에는 구글 연동 정보가 없다.
    /// </para>
    /// </remarks>
    public static class ScheduleIcsService
    {
        #region Nested Types

        public struct ImportSummary
        {
            public int Added;
            public int Updated;
            public int Duplicates;
            public int Unsupported;
            public int Skipped;
        }

        #endregion

        #region Constants

        public const int MaxCandidates = 20;

        private const string KakaoTalkFolderName = "카카오톡 받은 파일";

        #endregion

        #region Public API

        public static string GetImportFolder()
        {
            return Path.Combine(Path.GetDirectoryName(MemoExportService.GetFolder()) ?? string.Empty, "Imports");
        }

        public static bool TryExport(IReadOnlyList<ScheduleEntry> entries, out string path)
        {
            DateTime now = DateTime.Now;
            return TryWrite(entries, now, "schedules_" + now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture), false, out path);
        }

        /// <summary>남에게 보낼 .ics 를 씁니다(메모·알람·D-Day 없음). 하나면 제목을 파일 이름에 씁니다.</summary>
        public static bool TryExportForSharing(IReadOnlyList<ScheduleEntry> entries, out string path)
        {
            DateTime now = DateTime.Now;
            return TryWrite(entries, now, SharingFileName(entries, now), true, out path);
        }

        /// <summary>보낼 파일 이름(확장자 없음). 일정 하나면 '제목_yyyyMMdd', 여럿이면 'shared_yyyyMMdd_HHmmss'. 휴대폰 공유 시트도 씁니다.</summary>
        public static string SharingFileName(IReadOnlyList<ScheduleEntry> entries, DateTime now)
        {
            return entries != null && entries.Count == 1 && entries[0] != null
                ? SafeFileName(entries[0].Title) + "_" + entries[0].StartAt.ToString("yyyyMMdd", CultureInfo.InvariantCulture)
                : "shared_" + now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        }

        private static bool TryWrite(IReadOnlyList<ScheduleEntry> entries, DateTime now, string fileName, bool forSharing, out string path)
        {
            string folder = MemoExportService.GetFolder();
            path = Path.Combine(folder, fileName + ".ics");
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(path, IcsCalendar.Export(entries, now, forSharing), new UTF8Encoding(false));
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

            AddFiles(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), files);

            //== PC 카카오톡이 받은 파일을 두는 기본 폴더
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrEmpty(documents) == false)
            {
                AddFiles(Path.Combine(documents, KakaoTalkFolderName), files);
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
            string text;
            try
            {
                text = File.ReadAllText(path);
            }
            catch (Exception exception)
            {
                Log.Error($"[Ics] 파일을 읽지 못했다: {exception.Message}");
                return false;
            }

            return TryImportText(text, Path.GetFileName(path), repository, out summary);
        }

        /// <summary>.ics 글을 가져옵니다(휴대폰 공유 시트로 받은 파일 등). sourceName 은 로그용.</summary>
        public static bool TryImportText(string text, string sourceName, IScheduleRepository repository, out ImportSummary summary)
        {
            summary = default;
            IcsCalendar.ImportResult result;
            try
            {
                result = IcsCalendar.Import(text);
            }
            catch (Exception exception)
            {
                Log.Error($"[Ics] .ics 를 읽지 못했다({sourceName}): {exception.Message}");
                return false;
            }

            HashSet<string> existing = new HashSet<string>(StringComparer.Ordinal);
            Dictionary<string, long> idBySyncId = new Dictionary<string, long>(StringComparer.Ordinal);
            IReadOnlyList<ScheduleEntry> all = repository.GetAll();
            for (int i = 0; i < all.Count; i++)
            {
                existing.Add(Key(all[i]));
                if (string.IsNullOrEmpty(all[i].SyncId) == false)
                {
                    idBySyncId[all[i].SyncId] = all[i].Id;
                }
            }

            summary.Unsupported = result.Unsupported;
            summary.Skipped = result.Skipped;
            for (int i = 0; i < result.Entries.Count; i++)
            {
                ScheduleEntry entry = result.Entries[i];

                //== 이 앱이 보낸 같은 일정이면 고친다(받은 사람이 다시 보낸 파일, 내 일정을 고친 파일)
                if (string.IsNullOrEmpty(entry.SyncId) == false && idBySyncId.TryGetValue(entry.SyncId, out long id) && repository.TryGet(id, out ScheduleEntry current))
                {
                    if (IcsCalendar.MergeInto(current, entry, out ScheduleEntry merged) == false)
                    {
                        summary.Duplicates++;
                    }
                    else if (repository.Upsert(merged) > 0)
                    {
                        summary.Updated++;
                    }
                    else
                    {
                        summary.Skipped++;
                    }

                    continue;
                }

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

            Log.Info($"[Ics] {sourceName}: 추가 {summary.Added}, 고침 {summary.Updated}, 중복 {summary.Duplicates}, 반복 일부 {summary.Unsupported}, 건너뜀 {summary.Skipped}");
            return true;
        }

        #endregion

        #region Private Helpers

        //== 파일 이름에 못 쓰는 글자를 빼고 길이를 줄인다. 비면 schedule
        private static string SafeFileName(string title)
        {
            StringBuilder builder = new StringBuilder();
            char[] invalid = Path.GetInvalidFileNameChars();
            string text = string.IsNullOrWhiteSpace(title) ? string.Empty : title.Trim();
            for (int i = 0; i < text.Length && builder.Length < 40; i++)
            {
                char c = text[i];
                builder.Append(Array.IndexOf(invalid, c) >= 0 || char.IsControl(c) ? '_' : c);
            }

            string name = builder.ToString().Trim().TrimEnd('.');
            return name.Length == 0 ? "schedule" : name;
        }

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

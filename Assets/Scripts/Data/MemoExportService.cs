using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DesktopSchedule.Core.Common;
using System.Text;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Memo;
using UnityEngine;

namespace DesktopSchedule.Data
{
    /// <summary>
    /// 메모를 파일로 내보낸다. 문서\Neko Schedule\Exports 에 memos_yyyyMMdd_HHmmss.md(.txt) 로 쓴다.
    /// </summary>
    /// <remarks>
    /// 내용은 Core MemoExporter 가 만든다. UTF-8(BOM 포함 — 메모장에서도 한글이 깨지지 않게)로 쓰고, 같은 이름이 있으면 덮어쓴다.
    /// </remarks>
    public static class MemoExportService
    {
        #region Public API

        public static string GetFolder()
        {
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrEmpty(documents))
            {
                documents = Application.persistentDataPath;
            }

            return Path.Combine(documents, AppIdentity.DocumentsFolderName, "Exports");
        }

        /// <param name="title">파일 맨 위 제목(현재 언어).</param>
        /// <param name="untitled">제목 없는 메모에 쓸 글.</param>
        public static bool TryExport(IReadOnlyList<MemoEntry> memos, MemoExportFormat format, string title, string untitled, out string path)
        {
            DateTime now = DateTime.Now;
            string folder = GetFolder();
            path = Path.Combine(folder, "memos_" + now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + MemoExporter.GetExtension(format));

            try
            {
                Directory.CreateDirectory(folder);
                string content = MemoExporter.Export(memos, format, title, untitled, now);
                File.WriteAllText(path, content.Replace("\n", Environment.NewLine), new UTF8Encoding(true));
                Log.Info($"[Memo] 메모 {memos?.Count ?? 0}개를 내보냈다: {path}");
                return true;
            }
            catch (Exception exception)
            {
                Log.Error($"[Memo] 메모를 내보내지 못했다: {exception.Message}");
                return false;
            }
        }

        #endregion
    }
}

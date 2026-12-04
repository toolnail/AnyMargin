using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace AnyMargin
{
    internal sealed class DocumentFile
    {
        private static readonly string[] extensions =
        {
            ".pdf", ".docx", ".doc", ".docm", ".odt", ".rtf", ".pptx", ".ppt", ".pptm", ".odp",
            ".xlsx", ".xls", ".xlsm", ".ods", ".md", ".markdown", ".mdown", ".txt", ".rst", ".adoc", ".csv", ".tsv", ".epub",
            ".json", ".xml", ".yaml", ".yml", ".html", ".log", ".tex", ".png", ".jpg", ".jpeg", ".webp", ".gif", ".bmp", ".tiff"
        };
        private static readonly HashSet<string> accepted = new HashSet<string>(extensions, StringComparer.OrdinalIgnoreCase);
        private static readonly Regex explicitName = new Regex(@"^\s*[*●]?\s*(?<name>[^<>:""/\\|?*]+?\.[a-z0-9]{2,8})(?=\s*[*●]?$|\s*[*●]?\s+[-–—|]\s)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex officeCaption = new Regex(
            @"^(?<name>.+)\s[-–—]\s(?:(?:Microsoft\s+)?(?:Word|PowerPoint|Excel)|LibreOffice\s+(?:Writer|Impress|Calc))\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex officeAnnotation = new Regex(
            @"\s+\[(?:Compatibility Mode|Read[- ]Only|Protected View|兼容模式|只读|受保护的视图)\]$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        [DllImport("kernel32", EntryPoint = "GetBinaryTypeW", CharSet = CharSet.Unicode)]
        private static extern bool GetBinaryType(string path, out uint binaryType);

        internal static string Filter => string.Join(";", extensions.Select(extension => "*" + extension));

        // Some readers only expose a filename. A matching Windows Recent shortcut can
        // prefill the local picker, but only the user can confirm it is the right copy.
        internal static string SuggestedPath(string name)
        {
            if (string.IsNullOrEmpty(name) || System.IO.Path.GetFileName(name) != name) return null;
            object shell = null, link = null;
            try
            {
                string recent = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
                if (string.IsNullOrEmpty(recent)) return null;
                string shortcut = System.IO.Path.Combine(recent, name + ".lnk");
                if (!File.Exists(shortcut)) return null;
                var type = Type.GetTypeFromProgID("WScript.Shell");
                if (type == null) return null;
                shell = Activator.CreateInstance(type);
                link = type.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcut });
                var path = link.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, link, null) as string;
                return string.Equals(System.IO.Path.GetFileName(path), name, StringComparison.OrdinalIgnoreCase)
                    ? ChatAttachment.LocalDocument(path) : null;
            }
            catch (Exception error) when (error is COMException || error is TargetInvocationException ||
                error is MemberAccessException || error is IOException || error is UnauthorizedAccessException ||
                error is ArgumentException || error is System.Security.SecurityException) { return null; }
            finally
            {
                if (link != null && Marshal.IsComObject(link)) Marshal.ReleaseComObject(link);
                if (shell != null && Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell);
            }
        }

        // Only use a full local path supplied by the editor. A filename alone can match
        // unrelated files in multiple folders and must never silently choose an upload.
        internal static string PathFromTitle(string title)
        {
            string value = (title ?? "").TrimStart(' ', '*', '\u25CF').TrimEnd();
            if (value.Length < 4 || value[1] != ':' || value[2] != '\\') return null;
            var matches = Regex.Matches(value, @"\s+[-–—|]\s+");
            for (int i = matches.Count; i >= 0; i--)
            {
                int length = i == matches.Count ? value.Length : matches[i].Index;
                var path = ChatAttachment.LocalDocument(value.Substring(0, length).TrimEnd(' ', '*'));
                if (path != null) return path;
            }
            return null;
        }

        internal static string[] Nearby(string selected, string primary)
        {
            var result = new List<string> { selected };
            if (!string.IsNullOrEmpty(primary)) result.Add(primary);
            try
            {
                // Only enumerate names when requested. Never open siblings or descend into subfolders.
                var directory = new DirectoryInfo(System.IO.Path.GetDirectoryName(selected));
                var excluded = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint;
                result.AddRange(directory.EnumerateFiles()
                    .Where(file => accepted.Contains(file.Extension) && (file.Attributes & excluded) == 0 &&
                        !file.Name.StartsWith("~$", StringComparison.Ordinal) && !file.Name.StartsWith(".", StringComparison.Ordinal))
                    .OrderBy(file => file.Name, StringComparer.CurrentCultureIgnoreCase).Select(file => file.FullName));
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                error is System.Security.SecurityException || error is ArgumentException || error is NotSupportedException) { }
            return result.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }
        internal string Path { get; }
        internal string Name { get; }
        internal string Extension { get; }
        private readonly string stem;

        private DocumentFile(string path)
        {
            Path = path;
            Name = System.IO.Path.GetFileName(path);
            Extension = System.IO.Path.GetExtension(path);
            stem = System.IO.Path.GetFileNameWithoutExtension(path);
        }

        internal static DocumentFile FromSelection(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            try
            {
                string fullPath = System.IO.Path.GetFullPath(path);
                if (!accepted.Contains(System.IO.Path.GetExtension(fullPath)) || !File.Exists(fullPath) ||
                    GetBinaryType(fullPath, out _)) return null;
                return new DocumentFile(fullPath);
            }
            catch (Exception error) when (error is ArgumentException || error is NotSupportedException || error is IOException ||
                error is UnauthorizedAccessException || error is System.Security.SecurityException) { return null; }
        }

        internal static string NameFromTitle(string title)
        {
            var match = explicitName.Match((title ?? "").Replace("\u200e", "").Replace("\u200f", ""));
            if (!match.Success) return null;
            string name = match.Groups["name"].Value;
            return accepted.Contains(System.IO.Path.GetExtension(name)) ? name : null;
        }

        internal bool MatchesTitle(string title)
        {
            string subject = NormalizeTitle(title);
            string explicitFile = NameFromTitle(subject);
            if (explicitFile != null) return string.Equals(explicitFile, Name, StringComparison.OrdinalIgnoreCase);
            var office = officeCaption.Match(subject);
            if (office.Success)
            {
                string label = NormalizeTitle(office.Groups["name"].Value);
                return string.Equals(label, stem, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(label, Name, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(officeAnnotation.Replace(label, ""), stem, StringComparison.OrdinalIgnoreCase);
            }
            return StartsWithTitle(subject, Name) || StartsWithTitle(subject, stem);
        }

        internal bool IsSameTitle(string startingTitle, string currentTitle)
        {
            string currentFile = NameFromTitle(currentTitle);
            return currentFile != null
                ? string.Equals(currentFile, Name, StringComparison.OrdinalIgnoreCase)
                : string.Equals(NormalizeTitle(startingTitle), NormalizeTitle(currentTitle), StringComparison.Ordinal);
        }

        private static string NormalizeTitle(string title) => (title ?? "").Trim().Trim('*', '\u25CF').Trim();

        private static bool StartsWithTitle(string title, string name)
        {
            if (name.Length == 0 || !title.StartsWith(name, StringComparison.OrdinalIgnoreCase)) return false;
            string suffix = title.Substring(name.Length).TrimEnd();
            if (suffix.StartsWith("*", StringComparison.Ordinal)) suffix = suffix.Substring(1).TrimEnd();
            return suffix.Length == 0 || suffix.StartsWith(" - ", StringComparison.Ordinal) ||
                suffix.StartsWith(" – ", StringComparison.Ordinal) || suffix.StartsWith(" — ", StringComparison.Ordinal) ||
                suffix.StartsWith(" | ", StringComparison.Ordinal) || suffix.StartsWith(" [", StringComparison.Ordinal);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace AnyMargin
{
    internal sealed class ReaderApplication
    {
        private readonly string executable;
        private readonly string applicationId;
        internal string Name { get; }
        internal bool Browser { get; }

        internal ReaderApplication(string name, string executable, string applicationId = null, bool browser = false)
        {
            Name = name;
            this.executable = executable;
            this.applicationId = applicationId;
            Browser = browser;
        }

        internal async Task<ReaderWindow> Open(string pdf, CancellationToken cancellation)
        {
            var document = Browser ? DocumentFile.FromSelection(pdf) : null;
            if (Browser && !string.Equals(document?.Extension, ".pdf", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException();
            var before = new HashSet<IntPtr>(Native.Windows());
            uint processId;
            if (applicationId != null)
                processId = ReaderLauncher.StartPackaged(applicationId);
            else
            {
                string arguments = Browser ? "--new-window \"" + new Uri(document.Path).AbsoluteUri + "\"" : "";
                using (var process = Process.Start(new ProcessStartInfo(executable, arguments) { UseShellExecute = true }))
                    processId = process == null ? 0 : (uint)process.Id;
            }

            return await WaitForWindow(processId, before, document, cancellation);
        }

        private async Task<ReaderWindow> WaitForWindow(uint processId, HashSet<IntPtr> before, DocumentFile document,
            CancellationToken cancellation)
        {
            string stem = executable == null ? null : Path.GetFileNameWithoutExtension(executable);
            var duration = Stopwatch.StartNew();
            while (duration.Elapsed < TimeSpan.FromSeconds(15))
            {
                cancellation.ThrowIfCancellationRequested();
                var candidates = new List<ReaderWindow>();
                foreach (var handle in Native.Windows())
                {
                    var choice = ReaderLauncher.InspectWindow(handle);
                    if (choice == null) continue;
                    uint pid = choice.ProcessId;
                    bool sameImage = stem != null && string.Equals(stem, Native.ProcessName(pid), StringComparison.OrdinalIgnoreCase);
                    bool sameGroup = applicationId != null && choice.Adapter.Name == Name;
                    if (Browser && (choice.Adapter.Name != "Browser PDF" ||
                        choice.Title.IndexOf(document.Name, StringComparison.OrdinalIgnoreCase) < 0)) continue;
                    if (sameImage || sameGroup || pid == processId && processId != 0)
                    {
                        var matchedDocument = document?.MatchesTitle(choice.Title) == true ? document : null;
                        candidates.Add(choice.Adapter == ReaderAdapters.Generic || matchedDocument != null
                            ? new ReaderWindow(handle, pid, choice.Title,
                                choice.Adapter == ReaderAdapters.Generic ? ReaderAdapters.Launched : choice.Adapter, matchedDocument)
                            : choice);
                    }
                }
                var match = candidates.FirstOrDefault(choice => !before.Contains(choice.Handle)) ??
                    candidates.FirstOrDefault(choice => choice.IsForeground) ??
                    candidates.FirstOrDefault(choice => choice.ProcessId == processId) ??
                    (candidates.Count == 1 && !Browser ? candidates[0] : null);
                if (match != null) return match;
                await Task.Delay(120, cancellation);
            }
            return null;
        }
    }

    internal static class ReaderLauncher
    {
        private const string DrawboardFamily = "DRAWBOARD.DRAWBOARDPDF_az88965nfbvjc";
        private const string DrawboardId = DrawboardFamily + "!App";
        private const uint AssociatedExecutable = 2, AssociatedAppId = 21;
        [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int GetPackagesByPackageFamily(string family, ref uint count, IntPtr fullNames,
            ref uint bufferLength, IntPtr buffer);
        [DllImport("shlwapi", CharSet = CharSet.Unicode, EntryPoint = "AssocQueryStringW", ExactSpelling = true)]
        private static extern int AssocQueryString(uint flags, uint kind, string association, string verb, StringBuilder value, ref uint length);
        [DllImport("kernel32")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint process);
        [DllImport("kernel32")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int GetApplicationUserModelId(IntPtr process, ref uint length, StringBuilder id);

        internal static async Task<ReaderWindow> OpenDocument(DocumentFile document, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            var before = Native.Windows().ToDictionary(handle => handle, Native.Title);
            var originalForeground = Native.GetForegroundWindow();
            string executable = QueryAssociation(document.Extension, AssociatedExecutable);
            string appId = QueryAssociation(document.Extension, AssociatedAppId);
            uint processId;
            using (var process = Process.Start(new ProcessStartInfo(document.Path) { UseShellExecute = true }))
                processId = process == null ? 0 : (uint)process.Id;
            return await WaitForDocumentWindow(document, before, originalForeground, processId, executable, appId, cancellation);
        }

        internal static async Task<ReaderWindow> WaitForDocumentWindow(DocumentFile document, IReadOnlyDictionary<IntPtr, string> before,
            IntPtr originalForeground, uint processId, string executable, string appId, CancellationToken cancellation)
        {
            bool choosingEditor = string.Equals(Path.GetFileNameWithoutExtension(executable), "OpenWith", StringComparison.OrdinalIgnoreCase);
            var duration = Stopwatch.StartNew();
            while (duration.Elapsed < TimeSpan.FromSeconds(15))
            {
                cancellation.ThrowIfCancellationRequested();
                IntPtr foreground = Native.GetForegroundWindow();
                var candidates = new List<Tuple<ReaderWindow, int>>();
                bool canChooseWindow = false;
                foreach (var handle in Native.Windows())
                {
                    string title = Native.Title(handle);
                    if (!document.MatchesTitle(title)) continue;
                    int rank = !before.TryGetValue(handle, out string previousTitle) ? 3 : title != previousTitle ? 2 :
                        handle == foreground && handle != originalForeground ? 1 : 0;
                    if (rank == 0) continue;

                    var window = InspectWindow(handle);
                    if (window == null || window.Title != title) continue;
                    uint hosted = Native.HostedReaderProcess(handle);
                    uint editor = hosted == 0 ? window.ProcessId : hosted;
                    if (choosingEditor && handle == foreground)
                    {
                        executable = QueryAssociation(document.Extension, AssociatedExecutable);
                        appId = QueryAssociation(document.Extension, AssociatedAppId);
                        choosingEditor = string.Equals(Path.GetFileNameWithoutExtension(executable), "OpenWith", StringComparison.OrdinalIgnoreCase);
                    }
                    if (!IsAssociatedEditor(editor, processId, executable, appId))
                    {
                        canChooseWindow |= choosingEditor && handle == foreground;
                        continue;
                    }
                    var reader = new ReaderWindow(handle, window.ProcessId, title, window.Adapter, document);
                    candidates.Add(Tuple.Create(reader, rank * 2 + (handle == foreground ? 1 : 0)));
                }
                var ranked = candidates.OrderByDescending(item => item.Item2).Take(2).ToArray();
                if (ranked.Length > 0 && (ranked.Length == 1 || ranked[0].Item2 != ranked[1].Item2))
                    return ranked[0].Item1;
                if (canChooseWindow) return null;
                await Task.Delay(120, cancellation);
            }
            return null;
        }

        private static bool IsAssociatedEditor(uint editor, uint started, string executable, string appId)
        {
            string image = Native.ProcessImagePath(editor);
            string name = Path.GetFileNameWithoutExtension(image);
            if (name.Length == 0 || name.Equals("explorer", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("OpenWith", StringComparison.OrdinalIgnoreCase)) return false;
            return editor == started || string.Equals(image, executable, StringComparison.OrdinalIgnoreCase) ||
                appId != null && string.Equals(AppId(editor), appId, StringComparison.OrdinalIgnoreCase);
        }

        private static string QueryAssociation(string extension, uint kind)
        {
            uint length = 0;
            if (AssocQueryString(0, kind, extension, null, null, ref length) != 1 || length == 0) return null;
            var value = new StringBuilder((int)length);
            return AssocQueryString(0, kind, extension, null, value, ref length) == 0 ? value.ToString() : null;
        }

        private static string AppId(uint process)
        {
            IntPtr handle = OpenProcess(0x1000, false, process);
            if (handle == IntPtr.Zero) return null;
            try
            {
                var value = new StringBuilder(256);
                uint length = (uint)value.Capacity;
                return GetApplicationUserModelId(handle, ref length, value) == 0 ? value.ToString() : null;
            }
            finally { CloseHandle(handle); }
        }

        internal static List<ReaderApplication> Installed()
        {
            var readers = new List<ReaderApplication>();
            if (DrawboardInstalled()) readers.Add(new ReaderApplication("Drawboard PDF", null, DrawboardId));
            Add(readers, "Adobe Acrobat", new[] { "Acrobat.exe", "AcroRd32.exe" },
                @"Adobe\Acrobat DC\Acrobat\Acrobat.exe", @"Adobe\Acrobat Reader DC\Reader\AcroRd32.exe",
                @"Adobe\Acrobat DC\Acrobat\AcroRd32.exe");
            Add(readers, "Foxit PDF Reader", new[] { "FoxitPDFReader.exe", "FoxitReader.exe" },
                @"Foxit Software\Foxit PDF Reader\FoxitPDFReader.exe", @"Foxit Software\Foxit Reader\FoxitReader.exe");
            Add(readers, "Foxit PDF Editor", new[] { "FoxitPDFEditor.exe", "FoxitPhantomPDF.exe" },
                @"Foxit Software\Foxit PDF Editor\FoxitPDFEditor.exe", @"Foxit Software\Foxit PhantomPDF\FoxitPhantomPDF.exe");
            Add(readers, "PDF-XChange Editor", new[] { "PDFXEdit.exe" }, @"Tracker Software\PDF Editor\PDFXEdit.exe");
            Add(readers, "SumatraPDF", new[] { "SumatraPDF.exe" }, @"SumatraPDF\SumatraPDF.exe");
            Add(readers, "UPDF", new[] { "UPDF.exe" }, @"UPDF\UPDF.exe");
            var edge = Locate(new[] { "msedge.exe" }, @"Microsoft\Edge\Application\msedge.exe");
            var chrome = Locate(new[] { "chrome.exe" }, @"Google\Chrome\Application\chrome.exe");
            if (edge != null) readers.Add(new ReaderApplication("Microsoft Edge (PDF)", edge, browser: true));
            if (chrome != null) readers.Add(new ReaderApplication("Google Chrome (PDF)", chrome, browser: true));
            return readers;
        }

        private static bool DrawboardInstalled()
        {
            uint count = 0, length = 0;
            int result = GetPackagesByPackageFamily(DrawboardFamily, ref count, IntPtr.Zero, ref length, IntPtr.Zero);
            if ((result == 0 || result == 122) && count != 0) return true;
            string aliases = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft", "WindowsApps");
            return Directory.Exists(Path.Combine(aliases, DrawboardFamily)) ||
                File.Exists(Path.Combine(aliases, "drawboardpdf.exe"));
        }

        private static void Add(List<ReaderApplication> readers, string name, string[] images, params string[] locations)
        {
            var path = Locate(images, locations);
            if (path != null) readers.Add(new ReaderApplication(name, path));
        }

        private static string Locate(string[] images, params string[] locations)
        {
            foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
                foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                    try
                    {
                        using (var root = RegistryKey.OpenBaseKey(hive, view))
                            foreach (var image in images)
                                using (var app = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\" + image))
                                    if (app?.GetValue(null) is string path && File.Exists(path.Trim('"'))) return path.Trim('"');
                    }
                    catch (Exception error) when (error is UnauthorizedAccessException || error is System.Security.SecurityException) { }

            foreach (var folder in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86,
                Environment.SpecialFolder.LocalApplicationData })
                foreach (string location in locations)
                {
                    string root = Environment.GetFolderPath(folder);
                    if (root.Length == 0) continue;
                    string path = Path.Combine(root, location);
                    if (File.Exists(path)) return path;
                }
            return null;
        }

        internal static ReaderWindow InspectWindow(IntPtr hwnd)
        {
            uint pid = Native.ProcessId(hwnd);
            if (pid == 0 || pid == Native.GetCurrentProcessId()) return null;
            string title = Native.Title(hwnd);
            if (string.IsNullOrWhiteSpace(title)) return null;
            string image = Native.ProcessName(pid);
            if (image.Equals("msedgewebview2", StringComparison.OrdinalIgnoreCase)) return null;
            return new ReaderWindow(hwnd, pid, title, ReaderAdapters.Detect(image, title) ?? ReaderAdapters.Generic);
        }

        internal static void Activate(ReaderWindow reader)
        {
            if (reader?.IsCurrent != true) return;
            if (Native.IsIconic(reader.Handle)) Native.ShowWindowAsync(reader.Handle, 9);
            Native.SetForegroundWindow(reader.Handle);
        }

        [ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IApplicationActivationManager
        {
            void ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string appId,
                [MarshalAs(UnmanagedType.LPWStr)] string arguments, uint options, out uint processId);
        }

        internal static uint StartPackaged(string applicationId)
        {
            var type = Type.GetTypeFromCLSID(new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C"), true);
            var activation = (IApplicationActivationManager)Activator.CreateInstance(type);
            try { activation.ActivateApplication(applicationId, null, 0, out uint pid); return pid; }
            finally { Marshal.FinalReleaseComObject(activation); }
        }
    }
}

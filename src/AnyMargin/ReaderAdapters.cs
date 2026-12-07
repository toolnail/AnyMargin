using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace AnyMargin
{
    internal interface IReaderAdapter
    {
        string Name { get; }
        bool Matches(string process, string title);
        bool RequireUnchangedTitle { get; }
    }

    internal sealed class ReaderAdapter : IReaderAdapter
    {
        private readonly HashSet<string> processes;
        private readonly Regex titlePattern;
        private readonly bool requiresDocumentTitle;
        public string Name { get; }
        public bool RequireUnchangedTitle { get; }

        internal ReaderAdapter(string name, string[] images, string titlePattern = null, bool unchanged = false,
            bool requiresDocumentTitle = false)
        {
            Name = name;
            processes = new HashSet<string>(images, StringComparer.OrdinalIgnoreCase);
            this.titlePattern = titlePattern == null ? null : new Regex(titlePattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            RequireUnchangedTitle = unchanged;
            this.requiresDocumentTitle = requiresDocumentTitle;
        }
        public bool Matches(string process, string title) =>
            processes.Contains(process) && (titlePattern == null || titlePattern.IsMatch(title)) &&
            (!requiresDocumentTitle || DocumentFile.NameFromTitle(title) != null);
    }

    internal static class ReaderAdapters
    {
        internal static readonly IReaderAdapter[] Known =
        {
            new ReaderAdapter("Drawboard PDF", new[] { "Drawboard", "DrawboardPDF", "dbpdf" }),
            new ReaderAdapter("Drawboard PDF", new[] { "ApplicationFrameHost" }, @"\bDrawboard PDF\b"),
            new ReaderAdapter("Adobe Acrobat", new[] { "Acrobat", "AcroRd32" }),
            new ReaderAdapter("Foxit PDF", new[] { "FoxitPDFReader", "FoxitReader", "FoxitPDFEditor", "FoxitPhantomPDF" }),
            new ReaderAdapter("PDF-XChange Editor", new[] { "PDFXEdit" }),
            new ReaderAdapter("SumatraPDF", new[] { "SumatraPDF" }),
            new ReaderAdapter("UPDF", new[] { "UPDF" }),
            new ReaderAdapter("Browser PDF", new[] { "msedge", "chrome" }, @"\.pdf(?:$|[ ?#–—-])", true),
            new ReaderAdapter("Microsoft Word", new[] { "WINWORD" }, @"\S.*\s[-–—]\s(?:Microsoft\s+)?Word\b"),
            new ReaderAdapter("Microsoft PowerPoint", new[] { "POWERPNT" }, @"\S.*\s[-–—]\s(?:Microsoft\s+)?PowerPoint\b"),
            new ReaderAdapter("Microsoft Excel", new[] { "EXCEL" }, @"\S.*\s[-–—]\s(?:Microsoft\s+)?Excel\b"),
            new ReaderAdapter("LibreOffice", new[] { "soffice", "soffice.bin" }, @"\S.*\s[-–—]\sLibreOffice\s(?:Writer|Impress|Calc)\b"),
            new ReaderAdapter("Document editor", new[] { "Typora", "MarkText", "Obsidian", "notepad", "notepad++", "Code",
                "Code - Insiders", "VSCodium", "Cursor", "sublime_text", "WPS", "WPP", "ET" }, requiresDocumentTitle: true)
        };

        // Manual bindings protect tabbed readers too. Rebind after switching documents.
        internal static readonly IReaderAdapter Generic = new ReaderAdapter("Manual", new string[0], unchanged: true);
        internal static readonly IReaderAdapter Launched = new ReaderAdapter("Launched reader", new string[0]);

        internal static IReaderAdapter Detect(string process, string title)
        {
            foreach (var adapter in Known)
                if (adapter.Matches(process, title)) return adapter;
            return null;
        }
    }

    internal sealed class ReaderWindow
    {
        internal IntPtr Handle { get; }
        internal uint ProcessId { get; }
        internal string Title { get; }
        internal IReaderAdapter Adapter { get; }
        private DocumentFile document;
        internal string DocumentPath => DocumentPathForTitle(Native.Title(Handle));

        internal string DocumentPathForTitle(string title)
        {
            if (document == null || document.IsSameTitle(Title, title)) return document?.Path;
            // A later tab may reuse the original filename. Forget the path once we see a different document.
            if (!Adapter.RequireUnchangedTitle) document = null;
            return null;
        }

        internal ReaderWindow(IntPtr hwnd, uint process, string title, IReaderAdapter adapter, DocumentFile document = null)
        { Handle = hwnd; ProcessId = process; Title = title; Adapter = adapter; this.document = document; }

        internal bool IsCurrent => Native.IsWindow(Handle) && Native.ProcessId(Handle) == ProcessId &&
            (!Adapter.RequireUnchangedTitle || (document != null ? document.IsSameTitle(Title, Native.Title(Handle)) :
                Native.Title(Handle) == Title));
        internal bool IsForeground => Native.GetForegroundWindow() == Handle && IsCurrent;
        internal bool OwnsClipboardWindow(IntPtr window)
        {
            if (window == IntPtr.Zero) return false;
            uint owner = Native.ProcessId(window);
            return owner != 0 && (owner == ProcessId || Native.GetAncestor(window, 3) == Handle ||
                owner == Native.HostedReaderProcess(Handle));
        }
        public override string ToString() => Title;
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AnyMargin
{
    internal enum ClipboardResult { Captured, NoText, Busy, Protected, Interrupted, SourceMismatch, CopyFailed, RestoreFailed }

    internal static class ClipboardTransfer
    {
        internal static string LastSourceKind { get; private set; }
        private const uint UnicodeText = 13;
        private const uint Bitmap = 2;
        private const int ExplicitCopyWindowMs = 850;
        private static readonly uint IncludeInHistory = RegisterClipboardFormat("CanIncludeInClipboardHistory");
        private static readonly uint UploadToCloud = RegisterClipboardFormat("CanUploadToCloudClipboard");
        private static readonly uint OleObject = RegisterClipboardFormat("DataObject");
        private static readonly uint OleMetadata = RegisterClipboardFormat("Ole Private Data");
        private static readonly uint FileContents = RegisterClipboardFormat("FileContents");
        private static readonly uint ScreenshotMarker = RegisterClipboardFormat("WeChatScreenshotFormat");
        private static readonly uint ScreenshotStatus = RegisterClipboardFormat("application/x-capturer-status");
        // Image tools can publish several full-size encodings of the same screenshot.
        private const int MaxSnapshot = 128 * 1024 * 1024;

        private sealed class Snapshot : IDisposable
        {
            private readonly List<KeyValuePair<uint, IntPtr>> entries = new List<KeyValuePair<uint, IntPtr>>();
            internal uint Sequence { get; set; }
            internal IntPtr Owner { get; set; }

            internal bool Add(uint format, IntPtr data)
            {
                if (data == IntPtr.Zero) return false;
                entries.Add(new KeyValuePair<uint, IntPtr>(format, data));
                return true;
            }

            internal bool Restore()
            {
                if (!EmptyClipboard()) return false;
                bool success = true;
                for (int i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    if (SetClipboardData(entry.Key, entry.Value) == IntPtr.Zero) success = false;
                    else entries[i] = default; // Windows owns successfully published handles.
                }
                return success;
            }

            public void Dispose()
            {
                foreach (var entry in entries)
                {
                    if (entry.Value == IntPtr.Zero) continue;
                    if (entry.Key == Bitmap) DeleteObject(entry.Value);
                    else GlobalFree(entry.Value);
                }
                entries.Clear();
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapInfo
        {
            public int Type, Width, Height, WidthBytes;
            public ushort Planes, BitsPixel;
            public IntPtr Bits;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct GuiThreadInfo
        {
            public uint Size, Flags;
            public IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret;
            public Native.Rect CaretBounds;
        }

        [DllImport("user32", SetLastError = true)] private static extern bool OpenClipboard(IntPtr owner);
        [DllImport("user32")] private static extern bool CloseClipboard();
        [DllImport("user32")] private static extern bool EmptyClipboard();
        [DllImport("user32", SetLastError = true)] private static extern uint EnumClipboardFormats(uint previous);
        [DllImport("user32")] private static extern IntPtr GetClipboardData(uint format);
        [DllImport("user32")] private static extern IntPtr SetClipboardData(uint format, IntPtr value);
        [DllImport("user32")] private static extern IntPtr GetClipboardOwner();
        [DllImport("user32")] internal static extern uint GetClipboardSequenceNumber();
        [DllImport("user32", CharSet = CharSet.Unicode)] private static extern uint RegisterClipboardFormat(string name);
        [DllImport("user32", CharSet = CharSet.Unicode)] private static extern int GetClipboardFormatName(uint format, StringBuilder name, int length);
        [DllImport("user32")] private static extern bool GetGUIThreadInfo(uint threadId, ref GuiThreadInfo info);
        [DllImport("user32", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32")] private static extern IntPtr CopyImage(IntPtr image, uint type, int width, int height, uint flags);
        [DllImport("gdi32", EntryPoint = "GetObjectW")] private static extern int GetBitmapInfo(IntPtr bitmap, int size, out BitmapInfo info);
        [DllImport("gdi32")] private static extern bool DeleteObject(IntPtr handle);
        [DllImport("kernel32")] private static extern IntPtr GlobalAlloc(uint flags, UIntPtr size);
        [DllImport("kernel32")] private static extern IntPtr GlobalLock(IntPtr handle);
        [DllImport("kernel32")] private static extern bool GlobalUnlock(IntPtr handle);
        [DllImport("kernel32")] private static extern UIntPtr GlobalSize(IntPtr handle);
        [DllImport("kernel32")] private static extern IntPtr GlobalFree(IntPtr handle);
        [DllImport("kernel32")] private static extern void SetLastError(uint error);
        [DllImport("ole32")] private static extern int OleInitialize(IntPtr reserved);
        [DllImport("ole32")] private static extern void OleUninitialize();
        [DllImport("ole32")] private static extern int OleGetClipboard(out IDataObject data);
        [DllImport("ole32")] private static extern IntPtr OleDuplicateData(IntPtr source, ushort format, uint flags);

        internal static bool SupportsSnapshotFormat(uint format) =>
            format == 1 || format == Bitmap || format == 7 || format == 8 || format == UnicodeText ||
            format == 15 || format == 16 || format == 17 || format == 0x81 ||
            (format >= 0xC000 && format <= 0xFFFF && !IsOleEnvelope(format) && format != FileContents);

        private static bool IsOleEnvelope(uint format) => format == OleObject || format == OleMetadata;

        internal static bool HasFlatScreenshotFormats(ICollection<uint> formats)
        {
            // This screenshot publisher offers the original image and equivalent encoded copies.
            // Recognize the complete set before dropping its owner-specific OLE wrapper.
            if (!formats.Contains(ScreenshotMarker) || !formats.Contains(ScreenshotStatus) ||
                (!formats.Contains(8) && !formats.Contains(17))) return false;
            var name = new StringBuilder(256);
            foreach (uint format in formats)
            {
                if (format == Bitmap || format == 8 || format == 17 || format == IncludeInHistory ||
                    format == UploadToCloud || format == ScreenshotMarker || format == ScreenshotStatus || IsOleEnvelope(format)) continue;
                name.Clear();
                if (!SupportsSnapshotFormat(format) || GetClipboardFormatName(format, name, name.Capacity) == 0 ||
                    !name.ToString().StartsWith("image/", StringComparison.OrdinalIgnoreCase)) return false;
            }
            return true;
        }

        internal static bool CanFlattenOleFormat(FORMATETC entry)
        {
            uint format = (ushort)entry.cfFormat;
            // Win32 can reconstruct the OLE view of non-indexed, device-independent byte buffers
            // and ordinary bitmaps. Linked/stream data and device-dependent variants need the owner.
            return SupportsSnapshotFormat(format) && entry.dwAspect == DVASPECT.DVASPECT_CONTENT &&
                entry.lindex == -1 && entry.ptd == IntPtr.Zero &&
                entry.tymed == (format == Bitmap ? TYMED.TYMED_GDI : TYMED.TYMED_HGLOBAL);
        }

        private static bool CanFlattenOleClipboard(List<uint> formats)
        {
            if (OleInitialize(IntPtr.Zero) < 0) return false;
            IDataObject data = null;
            IEnumFORMATETC enumeration = null;
            try
            {
                if (OleGetClipboard(out data) < 0 || data == null) return false;
                enumeration = data.EnumFormatEtc(DATADIR.DATADIR_GET);
                if (enumeration == null) return false;
                var next = new FORMATETC[1];
                for (int i = 0; i < 256; i++)
                {
                    int result = enumeration.Next(1, next, null);
                    if (result == 1) return i > 0;
                    if (result != 0) return false;
                    var entry = next[0];
                    try
                    {
                        if (!CanFlattenOleFormat(entry) || !formats.Contains((ushort)entry.cfFormat)) return false;
                    }
                    finally { if (entry.ptd != IntPtr.Zero) Marshal.FreeCoTaskMem(entry.ptd); }
                }
                return false;
            }
            catch (Exception error) when (error is COMException || error is InvalidCastException || error is UnauthorizedAccessException)
            { return false; }
            finally
            {
                if (enumeration != null && Marshal.IsComObject(enumeration)) Marshal.ReleaseComObject(enumeration);
                if (data != null && Marshal.IsComObject(data)) Marshal.ReleaseComObject(data);
                OleUninitialize();
            }
        }

        internal static bool CanCopyFrom(ReaderWindow reader)
        {
            if (!reader.IsForeground) return false;
            var focus = new GuiThreadInfo { Size = (uint)Marshal.SizeOf(typeof(GuiThreadInfo)) };
            // Ignore move/size and menu loops; the focused control must be part of the bound window.
            if (!GetGUIThreadInfo(0, ref focus) || (focus.Flags & 0x1e) != 0 || focus.Focus == IntPtr.Zero ||
                Native.GetAncestor(focus.Focus, 2) != reader.Handle) return false;
            // Native password edits have ES_PASSWORD. UIA handles provider-backed password fields.
            return !string.Equals(Native.ClassName(focus.Focus), "Edit", StringComparison.OrdinalIgnoreCase) ||
                (GetWindowLong(focus.Focus, -16) & 0x20) == 0;
        }

        private static byte[] Read(uint format, int limit, bool prefix = false)
        {
            IntPtr handle = GetClipboardData(format);
            if (handle == IntPtr.Zero) return null;
            ulong length = GlobalSize(handle).ToUInt64();
            if (length == 0 || (!prefix && length > (ulong)limit)) return null;
            IntPtr address = GlobalLock(handle);
            if (address == IntPtr.Zero) return null;
            try
            {
                var bytes = new byte[(int)Math.Min(length, (ulong)limit)];
                Marshal.Copy(address, bytes, 0, bytes.Length);
                return bytes;
            }
            finally { GlobalUnlock(handle); }
        }

        private static IntPtr Allocate(byte[] bytes)
        {
            IntPtr handle = GlobalAlloc(0x42, (UIntPtr)bytes.Length);
            if (handle == IntPtr.Zero) return IntPtr.Zero;
            IntPtr address = GlobalLock(handle);
            if (address == IntPtr.Zero) { GlobalFree(handle); return IntPtr.Zero; }
            try { Marshal.Copy(bytes, 0, address, bytes.Length); }
            finally { GlobalUnlock(handle); }
            return handle;
        }

        internal static bool CopyDraft(IntPtr owner, string text)
        {
            if (string.IsNullOrWhiteSpace(text) || !OpenClipboard(owner)) return false;
            try
            {
                using (var draft = new Snapshot())
                {
                    if (IncludeInHistory != 0 && !draft.Add(IncludeInHistory, Allocate(new byte[4]))) return false;
                    if (UploadToCloud != 0 && !draft.Add(UploadToCloud, Allocate(new byte[4]))) return false;
                    return draft.Add(UnicodeText, Allocate(Encoding.Unicode.GetBytes(text + "\0"))) && draft.Restore();
                }
            }
            finally { CloseClipboard(); }
        }

        private static ClipboardResult TakeSnapshot(Snapshot snapshot)
        {
            // Enumerate before consulting OLE; an OLE provider may need to open the clipboard itself.
            var formats = new List<uint>();
            if (!OpenClipboard(IntPtr.Zero)) return ClipboardResult.Busy;
            uint sequence;
            IntPtr originalOwner;
            try
            {
                uint format = 0;
                do
                {
                    SetLastError(0);
                    format = EnumClipboardFormats(format);
                    if (format == 0 && Marshal.GetLastWin32Error() != 0) return ClipboardResult.Protected;
                    if (format != 0) formats.Add(format);
                } while (format != 0);
                sequence = GetClipboardSequenceNumber();
                originalOwner = GetClipboardOwner();
            }
            finally { CloseClipboard(); }

            if (formats.Exists(format => !IsOleEnvelope(format) && !SupportsSnapshotFormat(format)))
                return ClipboardResult.Protected;
            if (formats.Exists(IsOleEnvelope) && !HasFlatScreenshotFormats(formats) && !CanFlattenOleClipboard(formats))
                return ClipboardResult.Protected;

            if (!OpenClipboard(IntPtr.Zero)) return ClipboardResult.Busy;
            try
            {
                if (GetClipboardSequenceNumber() != sequence || GetClipboardOwner() != originalOwner)
                    return ClipboardResult.Interrupted;
                ulong remaining = MaxSnapshot;
                foreach (uint format in formats)
                {
                    // The OLE wrapper belongs to the original clipboard owner. Windows reconstructs
                    // the flat OLE view from the actual formats after we publish the copied handles.
                    if (IsOleEnvelope(format)) continue;
                    IntPtr source = GetClipboardData(format);
                    if (source == IntPtr.Zero) return ClipboardResult.Protected;
                    if (!snapshot.Add(format, DuplicateFormatData(format, source, ref remaining))) return ClipboardResult.Protected;
                }
                // Requesting delayed formats can legitimately advance the sequence while we hold the lock.
                snapshot.Sequence = GetClipboardSequenceNumber();
                snapshot.Owner = GetClipboardOwner();
                return ClipboardResult.Captured;
            }
            finally { CloseClipboard(); }
        }

        internal static IntPtr DuplicateFormatData(uint format, IntPtr source, ref ulong remaining)
        {
            if (source == IntPtr.Zero || !SupportsSnapshotFormat(format)) return IntPtr.Zero;
            ulong length;
            if (format == Bitmap)
            {
                if (GetBitmapInfo(source, Marshal.SizeOf(typeof(BitmapInfo)), out var info) == 0) return IntPtr.Zero;
                length = (ulong)Math.Abs((long)info.Height * info.WidthBytes);
            }
            else length = GlobalSize(source).ToUInt64();
            if (length == 0 || length > remaining) return IntPtr.Zero;
            IntPtr copy = format == Bitmap ? CopyImage(source, 0, 0, 0, 0x2000) : OleDuplicateData(source, (ushort)format, 2);
            if (copy != IntPtr.Zero) remaining -= length;
            return copy;
        }

        private static Task<ClipboardResult> TakeSnapshotAsync(Snapshot snapshot)
        {
            // Delayed image encodings and OLE providers can take time. Keep their work off the UI thread.
            var completion = new TaskCompletionSource<ClipboardResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread = new Thread(() =>
            {
                try { completion.SetResult(TakeSnapshot(snapshot)); }
                catch (Exception error) { completion.SetException(error); }
            }) { IsBackground = true, Name = "Clipboard snapshot" };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return completion.Task;
        }

        internal static async Task<Tuple<ClipboardResult, string>> Capture(IntPtr owner, ReaderWindow reader, Func<bool> isCurrent = null,
            bool allowExplicitCopyFallback = false)
        {
            LastSourceKind = null;
            // A global Alt shortcut may arrive before the key-up events.
            var clock = Stopwatch.StartNew();
            while (!Native.ModifiersUp() && reader.IsForeground && clock.ElapsedMilliseconds < 1200)
                await Task.Delay(20);
            if (!CanCopyFrom(reader) || !Native.ModifiersUp()) return Result(ClipboardResult.Interrupted);

            using (var snapshot = new Snapshot())
            {
                var saved = await TakeSnapshotAsync(snapshot);
                if (saved != ClipboardResult.Captured) return Result(saved);
                uint sequence = snapshot.Sequence;
                IntPtr originalOwner = snapshot.Owner;

                if (isCurrent?.Invoke() == false || !CanCopyFrom(reader) || !Native.ModifiersUp() || GetClipboardSequenceNumber() != sequence ||
                    GetClipboardOwner() != originalOwner)
                    return Result(ClipboardResult.Interrupted);
                if (!Native.CopyKeystroke()) return Result(ClipboardResult.CopyFailed);

                clock.Restart();
                bool unknownSource = false;
                bool sawForeignOwner = false;
                do
                {
                    // Verify and restore under one clipboard lock, leaving unrelated writes intact.
                    await Task.Delay(25);
                    // A delayed-rendering source can change the owner before its formats
                    // are realized and Windows advances the sequence number.
                    uint observed = GetClipboardSequenceNumber();
                    IntPtr observedOwner = GetClipboardOwner();
                    if (observed == sequence && observedOwner == originalOwner) continue;
                    // Packaged readers can publish via a Windows broker. Query provenance outside
                    // the clipboard lock and require that the same update is still present inside it.
                    bool direct = reader.OwnsClipboardWindow(observedOwner);
                    // Drawboard clears the selection on copy. A second Ctrl+C cannot verify it.
                    // Accept a fresh system-broker update only for an explicit action, while
                    // the same packaged reader continuously owns focus. Never poll old text.
                    bool broker = !direct && allowExplicitCopyFallback && observed != sequence &&
                        clock.ElapsedMilliseconds <= ExplicitCopyWindowMs &&
                        PackagedClipboard.IsDrawboardBroker(reader, observedOwner);
                    // A transient publisher can disappear before the clipboard is read.
                    // Limit ownerless data to an explicit copy with a pinned reader scope.
                    bool ownerless = observedOwner == IntPtr.Zero && CanUseOwnerlessCopy(
                        allowExplicitCopyFallback && isCurrent != null, observed, sequence, sawForeignOwner, clock.ElapsedMilliseconds);
                    if (!direct && !broker && !ownerless)
                    {
                        if (observedOwner != IntPtr.Zero) sawForeignOwner = true;
                        unknownSource = true;
                        LastSourceKind = observedOwner == IntPtr.Zero ? "HWND=0" :
                            Native.ProcessName(Native.ProcessId(observedOwner)) + " / " + Native.ClassName(observedOwner);
                        await Task.Delay(65);
                        continue;
                    }
                    if (!OpenClipboard(owner)) continue;
                    try
                    {
                        IntPtr source = GetClipboardOwner();
                        if (GetClipboardSequenceNumber() == sequence && source == originalOwner) continue;
                        if (source != observedOwner || GetClipboardSequenceNumber() != observed) continue;
                        if (!direct && (!CanCopyFrom(reader) || isCurrent?.Invoke() == false ||
                            (ownerless && !Native.ModifiersUp()))) return Result(ClipboardResult.Interrupted);
                        var bytes = Read(UnicodeText, Selection.MaxText * 2, prefix: true);
                        string text = bytes == null ? null : Encoding.Unicode.GetString(bytes, 0, bytes.Length & ~1).Split('\0')[0];
                        if (!direct && string.IsNullOrWhiteSpace(text)) continue;
                        if (!snapshot.Restore()) return Result(ClipboardResult.RestoreFailed, text);
                        return string.IsNullOrWhiteSpace(text) ? Result(ClipboardResult.NoText) : Result(ClipboardResult.Captured, text);
                    }
                    finally { CloseClipboard(); }
                } while (clock.ElapsedMilliseconds < 1500);
                return Result(unknownSource ? ClipboardResult.SourceMismatch : ClipboardResult.NoText);
            }
        }

        internal static bool CanUseOwnerlessCopy(bool explicitScopePinned, uint observed, uint original,
            bool sawForeignOwner, long elapsedMs) => explicitScopePinned && observed != original &&
            !sawForeignOwner && elapsedMs <= ExplicitCopyWindowMs;

        private static Tuple<ClipboardResult, string> Result(ClipboardResult result, string text = null) => Tuple.Create(result, text);
    }
}

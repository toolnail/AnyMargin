using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace AnyMargin
{
    internal static class Native
    {
        private const int WindowStyle = -16;
        private const int CaptionStyle = 0x00C00000;
        private const int SystemMenuStyle = 0x00080000;
        private const uint RefreshFrame = 0x4237;
        private const int BorderColor = 34; // DWMWA_BORDER_COLOR, Windows 11
        internal const int NoBorder = unchecked((int)0xfffffffe);

        [StructLayout(LayoutKind.Sequential)]
        internal struct Rect : IEquatable<Rect>
        {
            public int Left, Top, Right, Bottom;
            public Rect(int x, int y, int width, int height)
            { Left = x; Top = y; Right = x + width; Bottom = y + height; }
            public int Width => Right - Left;
            public int Height => Bottom - Top;
            public bool Equals(Rect other) => Left == other.Left && Top == other.Top && Right == other.Right && Bottom == other.Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Point { public int X, Y; }
        internal struct FrameInsets
        {
            private readonly int left, top, right, bottom;
            internal int Top => top;
            internal FrameInsets(Rect outer, Rect visible)
            { left = visible.Left - outer.Left; top = visible.Top - outer.Top; right = outer.Right - visible.Right; bottom = outer.Bottom - visible.Bottom; }
            internal Rect Visible(Rect outer) => new Rect(outer.Left + left, outer.Top + top,
                outer.Width - left - right, outer.Height - top - bottom);
            internal Rect Outer(Rect visible) => new Rect(visible.Left - left, visible.Top - top,
                visible.Width + left + right, visible.Height + top + bottom);
            internal Rect Region(Rect outer) => Visible(new Rect(0, 0, outer.Width, outer.Height));
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo { public int Size; public Rect Bounds, Work; public uint Flags; }
        [StructLayout(LayoutKind.Sequential)]
        internal struct CursorInfo { public int Size; public uint Flags; public IntPtr Handle; public Point Position; }
        [StructLayout(LayoutKind.Sequential)]
        private struct MouseInput { public int X, Y; public uint Data, Flags, Time; public UIntPtr Extra; }
        [StructLayout(LayoutKind.Sequential)]
        private struct KeyboardInput { public ushort Key, Scan; public uint Flags, Time; public UIntPtr Extra; }
        [StructLayout(LayoutKind.Explicit)]
        private struct InputData
        {
            [FieldOffset(0)] public MouseInput Mouse;
            [FieldOffset(0)] public KeyboardInput Keyboard;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct Input { public uint Kind; public InputData Data; }

        internal delegate bool EnumWindow(IntPtr hwnd, IntPtr data);
        internal delegate void WinEvent(IntPtr hook, uint kind, IntPtr hwnd, int obj, int child, uint thread, uint time);

        [DllImport("user32")] internal static extern bool EnumWindows(EnumWindow callback, IntPtr data);
        [DllImport("user32")] internal static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32")] internal static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32")] internal static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32")] internal static extern bool IsZoomed(IntPtr hwnd);
        [DllImport("user32")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32")] internal static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32")] internal static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("user32")] private static extern IntPtr GetWindow(IntPtr hwnd, uint command);
        [DllImport("user32")] internal static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint process);
        [DllImport("user32", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int capacity);
        [DllImport("user32", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int capacity);
        [DllImport("user32")] internal static extern bool GetWindowRect(IntPtr hwnd, out Rect bounds);
        [DllImport("user32", SetLastError = true)] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
        [DllImport("user32", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32", EntryPoint = "SetWindowLongW")] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
        [DllImport("user32")] internal static extern bool ShowWindowAsync(IntPtr hwnd, int command);
        [DllImport("user32")] internal static extern bool GetCursorPos(out Point point);
        [DllImport("user32")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32")] private static extern IntPtr MonitorFromRect(ref Rect rect, uint flags);
        [DllImport("user32")] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
        [DllImport("user32")] internal static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("user32")] internal static extern IntPtr SetWinEventHook(uint low, uint high, IntPtr module, WinEvent callback, uint process, uint thread, uint flags);
        [DllImport("user32")] internal static extern bool UnhookWinEvent(IntPtr handle);
        [DllImport("user32", SetLastError = true)] internal static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport("user32")] internal static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32")] internal static extern short GetAsyncKeyState(int key);
        [DllImport("user32")] internal static extern bool GetCursorInfo(ref CursorInfo info);
        [DllImport("user32")] internal static extern IntPtr LoadCursor(IntPtr instance, IntPtr name);
        [DllImport("user32")] internal static extern IntPtr WindowFromPoint(Point point);
        [DllImport("kernel32")] internal static extern uint GetCurrentProcessId();
        [DllImport("user32")] private static extern uint SendInput(uint count, Input[] events, int size);
        [DllImport("dwmapi")] internal static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
        [DllImport("dwmapi", EntryPoint = "DwmGetWindowAttribute")] private static extern int GetDwmRect(IntPtr hwnd, int attribute, out Rect value, int size);
        [DllImport("dwmapi", EntryPoint = "DwmGetWindowAttribute")] private static extern int GetDwmValue(IntPtr hwnd, int attribute, out int value, int size);
        [DllImport("kernel32", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, uint process);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder file, ref uint size);
        [DllImport("kernel32")] private static extern bool CloseHandle(IntPtr handle);

        internal static uint ProcessId(IntPtr hwnd) { GetWindowThreadProcessId(hwnd, out uint pid); return pid; }
        internal static string Title(IntPtr hwnd)
        {
            var title = new StringBuilder(1024);
            GetWindowText(hwnd, title, title.Capacity);
            return title.ToString();
        }
        internal static string ClassName(IntPtr hwnd)
        {
            var name = new StringBuilder(256);
            GetClassName(hwnd, name, name.Capacity);
            return name.ToString();
        }
        internal static string ProcessName(uint pid) => System.IO.Path.GetFileNameWithoutExtension(ProcessImagePath(pid));

        internal static string ProcessImagePath(uint pid)
        {
            var handle = OpenProcess(0x1000, false, pid);
            if (handle == IntPtr.Zero) return "";
            try
            {
                var path = new StringBuilder(4096);
                uint size = (uint)path.Capacity;
                return QueryFullProcessImageName(handle, 0, path, ref size) ? path.ToString() : "";
            }
            finally { CloseHandle(handle); }
        }

        internal static List<IntPtr> Windows()
        {
            var windows = new List<IntPtr>();
            EnumWindows((hwnd, data) =>
            {
                // A Store app's detached CoreWindow can report WS_VISIBLE while DWM
                // keeps it cloaked. The visible frame host is the selectable reader.
                if (IsWindowVisible(hwnd) && GetAncestor(hwnd, 3) == hwnd &&
                    (GetDwmValue(hwnd, 14, out int cloaked, sizeof(int)) != 0 || cloaked == 0))
                    windows.Add(hwnd);
                return true;
            }, IntPtr.Zero);
            return windows;
        }

        internal static Rect WorkArea(IntPtr hwnd) => ReadWorkArea(MonitorFromWindow(hwnd, 2));
        internal static Rect WorkArea(Rect rect) => ReadWorkArea(MonitorFromRect(ref rect, 2));

        internal static bool GetVisibleBounds(IntPtr hwnd, out Rect bounds)
        {
            if (GetDwmRect(hwnd, 9, out bounds, Marshal.SizeOf(typeof(Rect))) == 0 && bounds.Width > 0 && bounds.Height > 0)
                return true;
            return GetWindowRect(hwnd, out bounds);
        }

        internal static FrameInsets MeasureFrame(IntPtr hwnd, HostedCaptionClip hostedCaption = null)
        {
            // Both APIs use physical pixels in this per-monitor-aware process.
            if (!GetWindowRect(hwnd, out var outer) || !GetVisibleBounds(hwnd, out var visible)) return default;
            int limit = Math.Max(16, (int)GetDpiForWindow(hwnd) / 4);
            if (Math.Abs(visible.Left - outer.Left) > limit || Math.Abs(visible.Top - outer.Top) > limit ||
                Math.Abs(outer.Right - visible.Right) > limit || Math.Abs(outer.Bottom - visible.Bottom) > limit)
                return default;
            if (hostedCaption != null)
            {
                int dpi = Math.Max(96, (int)GetDpiForWindow(hwnd));
                var core = FindHostedCoreWindow(hwnd);
                Rect coreBounds = default;
                bool hasCore = core != IntPtr.Zero && IsWindowVisible(core) && GetWindowRect(core, out coreBounds);
                var body = visible;
                for (var child = GetWindow(hwnd, 5); child != IntPtr.Zero; child = GetWindow(child, 2))
                {
                    if (ClassName(child) != "ApplicationFrameTitleBarWindow" || !IsWindowVisible(child) ||
                        !GetWindowRect(child, out var caption)) continue;
                    if (hasCore && IsHostedCaptionControls(visible, caption, coreBounds, dpi))
                    {
                        hostedCaption.HideControls(child);
                        continue;
                    }
                    body = ExcludeHostedCaption(visible, caption, dpi);
                    if (!visible.Equals(body)) break;
                }
                // DWM can draw a light one-pixel ring even when the Store host hides its
                // caption. Measure the ring in physical pixels and give that space back
                // to the document, so clipping it cannot expose the desktop at the seam.
                bool separateCaption = !body.Equals(visible);
                // DWMWA_VISIBLE_FRAME_BORDER_THICKNESS
                if (GetDwmValue(hwnd, 37, out int thickness, sizeof(int)) != 0) thickness = 0;
                body = HostedContent(visible, body, hasCore ? coreBounds : visible, thickness, dpi);
                if (!body.Equals(visible) && hostedCaption.Apply(new FrameInsets(outer, body).Region(outer)))
                {
                    hostedCaption.ClipsCaption = separateCaption;
                    visible = body;
                }
            }
            return new FrameInsets(outer, visible);
        }

        internal static Rect HostedContent(Rect frame, Rect body, Rect core, int thickness, int dpi)
        {
            // Older hosts expose the outline only as a narrow inset around CoreWindow.
            // Ignore wider offsets, which can be app toolbars or a transient resize.
            int limit = Math.Max(2, dpi / 48);
            int ring = thickness > 0 && thickness <= limit ? thickness : 0;
            int Trim(int inset) => inset > ring && inset <= limit ? inset : ring;
            body.Left = frame.Left + Trim(core.Left - frame.Left);
            body.Top = Math.Max(body.Top, frame.Top + Trim(core.Top - frame.Top));
            body.Right = frame.Right - Trim(frame.Right - core.Right);
            body.Bottom = frame.Bottom - Trim(frame.Bottom - core.Bottom);
            return body.Width > 0 && body.Height > 0 ? body : frame;
        }

        internal static Rect ExcludeHostedCaption(Rect frame, Rect caption, int dpi)
        {
            if (caption.Width < frame.Width / 2 || caption.Height <= 0 || caption.Height > dpi ||
                Math.Abs(caption.Top - frame.Top) > dpi / 12 ||
                caption.Bottom <= frame.Top || caption.Bottom >= frame.Bottom - dpi) return frame;
            frame.Top = caption.Bottom;
            return frame;
        }

        internal static bool IsHostedCaptionControls(Rect frame, Rect caption, Rect core, int dpi)
        {
            int tolerance = Math.Max(2, dpi / 12);
            return caption.Width >= dpi / 2 && caption.Width <= dpi * 5 / 2 && caption.Width < frame.Width * 3 / 4 &&
                caption.Height > 0 && caption.Height <= dpi * 3 / 4 &&
                Math.Abs(caption.Top - frame.Top) <= tolerance && Math.Abs(caption.Right - frame.Right) <= tolerance &&
                caption.Left >= core.Left && caption.Right <= core.Right && caption.Top >= core.Top && caption.Bottom <= core.Bottom;
        }

        internal static bool IsTopmost(IntPtr hwnd) => (GetWindowLong(hwnd, -20) & 8) != 0;

        internal static bool HideCaptionControls(IntPtr hwnd)
        {
            int style = GetWindowLong(hwnd, WindowStyle);
            const int controls = CaptionStyle | SystemMenuStyle;
            return (style & controls) == controls && ChangeWindowStyle(hwnd, style & ~SystemMenuStyle);
        }

        internal static void RestoreCaptionControls(IntPtr hwnd)
        {
            int style = GetWindowLong(hwnd, WindowStyle);
            if (style != 0 && (style & SystemMenuStyle) == 0) ChangeWindowStyle(hwnd, style | SystemMenuStyle);
        }

        private static bool ChangeWindowStyle(IntPtr hwnd, int style)
        {
            if (SetWindowLong(hwnd, WindowStyle, style) == 0) return false;
            // Invalidate the non-client frame while preserving activation, z-order and bounds.
            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, RefreshFrame);
            return true;
        }

        internal static void OrderBehind(IntPtr hwnd, IntPtr foreground)
        {
            if (!IsWindowVisible(hwnd) || IsIconic(hwnd) || IsTopmost(hwnd) || IsTopmost(foreground)) return;
            // Anchor to the active member, without activating the companion or crossing z-order bands.
            SetWindowPos(hwnd, foreground, 0, 0, 0, 0, 0x4213);
        }

        internal static void RaiseCaption(IntPtr hwnd, IntPtr foreground)
        {
            if (!IsWindowVisible(hwnd) || IsTopmost(hwnd) || GetForegroundWindow() != foreground) return;
            // HWND_TOP raises this non-topmost window only within the regular window band.
            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, 0x0013);
        }

        internal static uint HostedReaderProcess(IntPtr frame)
        {
            if (ClassName(frame) != "ApplicationFrameWindow") return 0;
            var child = FindHostedCoreWindow(frame);
            return child == IntPtr.Zero ? 0 : ProcessId(child);
        }

        private static IntPtr FindHostedCoreWindow(IntPtr frame)
        {
            for (var child = GetWindow(frame, 5); child != IntPtr.Zero; child = GetWindow(child, 2))
                if (ClassName(child) == "Windows.UI.Core.CoreWindow") return child;
            return IntPtr.Zero;
        }

        internal static int? ReadBorder(IntPtr hwnd)
        {
            return GetDwmValue(hwnd, BorderColor, out int value, sizeof(int)) == 0 ? (int?)value : null;
        }

        internal static int? SuppressBorder(IntPtr hwnd, bool ownWindow = false)
        {
            // Preserve the reader's own preference, including DWMWA_COLOR_DEFAULT.
            var original = ReadBorder(hwnd);
            // Some builds accept setting this attribute but cannot read it back.
            // Our own windows start with the system default. Leave unknown third-party settings intact.
            if (!original.HasValue && ownWindow) original = -1;
            if (!original.HasValue) return null;
            int none = NoBorder;
            return DwmSetWindowAttribute(hwnd, BorderColor, ref none, sizeof(int)) == 0 ? original : null;
        }

        internal static void RestoreBorder(IntPtr hwnd, int? original)
        {
            if (!original.HasValue) return;
            int value = original.Value;
            DwmSetWindowAttribute(hwnd, BorderColor, ref value, sizeof(int));
        }

        internal static int? SquareCorners(IntPtr hwnd)
        {
            if (GetDwmValue(hwnd, 33, out int previous, sizeof(int)) != 0) return null;
            int square = 1;
            return DwmSetWindowAttribute(hwnd, 33, ref square, sizeof(int)) == 0 ? (int?)previous : null;
        }

        internal static void RestoreCorners(IntPtr hwnd, int? preference)
        {
            if (!preference.HasValue) return;
            int value = preference.Value;
            DwmSetWindowAttribute(hwnd, 33, ref value, sizeof(int));
        }

        private static Rect ReadWorkArea(IntPtr monitor)
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            if (!GetMonitorInfo(monitor, ref info)) throw new Win32Exception();
            return info.Work;
        }

        internal static bool Place(IntPtr hwnd, Rect bounds)
        {
            if (GetWindowRect(hwnd, out Rect current) && current.Equals(bounds)) return true;
            // Avoid activation and preserve the reader's z-order. Asynchronous placement keeps our UI responsive
            // when the destination belongs to another input queue.
            return SetWindowPos(hwnd, IntPtr.Zero, bounds.Left, bounds.Top, bounds.Width, bounds.Height, 0x4214);
        }

        internal static void MoveSplitGuide(IntPtr hwnd, int x, int y) =>
            SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, 0x0215); // NOSIZE | NOZORDER | NOACTIVATE | NOOWNERZORDER

        internal static bool ModifiersUp() =>
            KeyUp(0x10) && KeyUp(0x11) && KeyUp(0x12) && KeyUp(0x5b) && KeyUp(0x5c) && KeyUp(0x43) && KeyUp(1) && KeyUp(2);

        private static bool KeyUp(int key) => GetAsyncKeyState(key) >= 0;

        internal static bool CopyKeystroke()
        {
            var input = new[] { Key(0x11, 0), Key(0x43, 0), Key(0x43, 2), Key(0x11, 2) };
            return SendInput((uint)input.Length, input, Marshal.SizeOf(typeof(Input))) == input.Length;
        }

        private static Input Key(ushort key, uint flags) =>
            new Input { Kind = 1, Data = new InputData { Keyboard = new KeyboardInput { Key = key, Flags = flags } } };
    }
}

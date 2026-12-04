using System;
using System.Runtime.InteropServices;

namespace AnyMargin
{
    // The Store host can draw either a separate caption strip or a group of buttons over the reader.
    // Keep each change reversible for the lifetime of the docked reader.
    internal sealed class HostedCaptionClip : IDisposable
    {
        [DllImport("gdi32")] private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
        [DllImport("gdi32")] private static extern bool DeleteObject(IntPtr handle);
        [DllImport("gdi32")] private static extern int CombineRgn(IntPtr destination, IntPtr first, IntPtr second, int mode);
        [DllImport("user32")] private static extern int GetWindowRgn(IntPtr hwnd, IntPtr region);
        [DllImport("user32")] private static extern int SetWindowRgn(IntPtr hwnd, IntPtr region, bool redraw);

        private readonly IntPtr window;
        private readonly uint process;
        private IntPtr originalRegion;
        private IntPtr hiddenControls;
        private bool initialized, applied;
        private Native.Rect lastRegion;

        internal HostedCaptionClip(IntPtr window)
        {
            this.window = window;
            process = Native.ProcessId(window);
        }

        internal bool IsApplied => applied;
        internal bool ClipsCaption { get; set; }
        internal bool HasHiddenControls => hiddenControls != IntPtr.Zero;

        internal void HideControls(IntPtr controls)
        {
            if (!IsCaptionChild(controls)) return;
            if (controls != hiddenControls) RestoreControls();
            if (Native.ShowWindowAsync(controls, 0)) hiddenControls = controls;
        }

        private bool IsCaptionChild(IntPtr controls) => controls != IntPtr.Zero && IsOriginalWindow &&
            Native.ProcessId(controls) == process && Native.GetAncestor(controls, 2) == window &&
            Native.ClassName(controls) == "ApplicationFrameTitleBarWindow";

        private void RestoreControls()
        {
            if (IsCaptionChild(hiddenControls)) Native.ShowWindowAsync(hiddenControls, 4);
            hiddenControls = IntPtr.Zero;
        }


        internal bool Apply(Native.Rect region)
        {
            if (region.Width <= 0 || region.Height <= 0 || !IsOriginalWindow) return false;
            if (applied && region.Equals(lastRegion)) return true;
            if (!initialized)
            {
                originalRegion = CreateRectRgn(0, 0, 0, 0);
                if (originalRegion == IntPtr.Zero) return false;
                if (GetWindowRgn(window, originalRegion) == 0)
                {
                    DeleteObject(originalRegion);
                    originalRegion = IntPtr.Zero;
                }
                initialized = true;
            }

            var clip = CreateRectRgn(region.Left, region.Top, region.Right, region.Bottom);
            if (clip == IntPtr.Zero) return false;
            if ((originalRegion != IntPtr.Zero && CombineRgn(clip, clip, originalRegion, 1) <= 1) ||
                SetWindowRgn(window, clip, true) == 0)
            {
                DeleteObject(clip);
                return false;
            }

            // Windows owns the new region after SetWindowRgn succeeds.
            applied = true;
            lastRegion = region;
            return true;
        }

        private bool IsOriginalWindow => Native.IsWindow(window) && Native.ProcessId(window) == process;

        internal void ReleaseClip()
        {
            if (applied && IsOriginalWindow && SetWindowRgn(window, originalRegion, true) != 0)
                originalRegion = IntPtr.Zero;
            if (originalRegion != IntPtr.Zero) DeleteObject(originalRegion);
            originalRegion = IntPtr.Zero;
            applied = false;
            ClipsCaption = false;
            initialized = false;
        }

        public void Dispose()
        {
            ReleaseClip();
            RestoreControls();
        }
    }
}

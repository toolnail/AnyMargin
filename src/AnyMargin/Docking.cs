using System;
using System.Collections.Generic;
using System.Windows.Threading;

namespace AnyMargin
{
    internal struct Layout
    {
        internal Native.Rect Header, Reader, Panel;

        internal static Layout Calculate(Native.Rect work, Native.Rect workspace, double ratio, double dpiScale,
            bool fitWorkArea, int hostedCaptionHeight = 0, bool sidebarCollapsed = false)
        {
            int minReader = Math.Min(work.Width / 2, (int)Math.Round(280 * dpiScale));
            int minSide = Math.Min(work.Width / 2, (int)Math.Round(310 * dpiScale));
            int width = fitWorkArea ? work.Width : Math.Min(work.Width, Math.Max(workspace.Width, minReader + minSide));
            int height = fitWorkArea ? work.Height : Math.Min(work.Height, Math.Max((int)(570 * dpiScale), workspace.Height));
            int x = fitWorkArea ? work.Left : Math.Max(work.Left, Math.Min(workspace.Left, work.Right - width));
            int y = fitWorkArea ? work.Top : Math.Max(work.Top, Math.Min(workspace.Top, work.Bottom - height));
            int side = sidebarCollapsed ? 0 : Math.Min(width - minReader, Math.Max(minSide, (int)Math.Round(width * ratio)));
            int split = x + width - side;
            int header = Math.Max((int)Math.Round(42 * dpiScale), hostedCaptionHeight);
            return new Layout
            {
                Header = new Native.Rect(x, y, width, header),
                Reader = new Native.Rect(x, y + header, split - x, height - header),
                Panel = new Native.Rect(split, y + header, x + width - split, height - header)
            };
        }
    }

    internal sealed class Docking : IDisposable
    {
        private const uint LocationChanged = 0x800B;
        private static readonly uint[] EventKinds = { 3, 10, 11, 22, 23, 0x8001, 0x800C };
        private readonly List<IntPtr> hooks = new List<IntPtr>();
        private readonly Native.WinEvent callback;
        private readonly DispatcherTimer sync;
        private readonly DispatcherTimer splitPreviewTimer;
        private readonly IntPtr panel;
        private readonly uint panelProcess;
        private readonly IntPtr panelLocationHook;
        private uint readerLocationProcess;
        private IntPtr readerLocationHook;
        private IntPtr readerHandle;
        private Native.Rect originalReader, workspace, observedReader, requestedReader;
        private Native.FrameInsets readerFrame, panelFrame;
        private uint frameDpi, panelDpi;
        private int? originalCorners;
        private int? readerBorder, panelBorder;
        private int splitPointerOffset;
        private double proposedRatio;
        private int? splitGuideX, requestedSplitGuideX;
        private Layout previous, dragOrigin;
        private bool readerWasMax, hasOriginalStyle, panelHidden, collapsed, hasLayout;
        private bool readerMoving, workspaceMoving, splitMoving, captureNativeResize, sidebarCollapsed, collapseAfterDrag;
        private bool coverHostedCaption, captionControlsHidden;
        private HostedCaptionClip hostedCaption;

        internal ReaderWindow Reader { get; private set; }
        internal IntPtr HeaderHandle { get; set; }
        internal double Ratio { get; set; }
        internal bool Collapsed => collapsed;
        internal bool SidebarCollapsed => sidebarCollapsed;
        internal bool HasAllHooks => hooks.Count == EventKinds.Length && panelLocationHook != IntPtr.Zero &&
            (Reader == null || Reader.ProcessId == panelProcess || readerLocationHook != IntPtr.Zero);
        internal event Action ForegroundChanged;
        internal event Action BindingChanged;
        internal event Action PlacementFailed;
        internal event Action<Native.Rect?> HeaderChanged;
        internal event Action SidebarVisibilityChanged;
        internal event Action<Native.Rect?> SplitPreviewChanged;

        internal Docking(IntPtr panel, Dispatcher dispatcher)
        {
            this.panel = panel;
            panelProcess = Native.GetCurrentProcessId();
            sync = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromMilliseconds(16) };
            sync.Tick += (sender, args) => { sync.Stop(); Synchronize(); };
            splitPreviewTimer = new DispatcherTimer(DispatcherPriority.Render, dispatcher) { Interval = TimeSpan.FromMilliseconds(16) };
            splitPreviewTimer.Tick += (sender, args) => { splitPreviewTimer.Stop(); PublishSplitGuide(); };
            callback = OnEvent;
            foreach (uint kind in EventKinds)
            {
                var hook = Native.SetWinEventHook(kind, kind, IntPtr.Zero, callback, 0, 0, 0);
                if (hook != IntPtr.Zero) hooks.Add(hook);
            }
            panelLocationHook = ObserveLocation(panelProcess);
        }

        internal void BindReader(ReaderWindow reader)
        {
            if (reader != null && Reader?.Handle == reader.Handle && Reader.ProcessId == reader.ProcessId && Reader.IsCurrent &&
                string.Equals(Reader.DocumentPath, reader.DocumentPath, StringComparison.OrdinalIgnoreCase))
                return;
            bool preserveWorkspace = hasLayout && reader != null;
            HideSplitGuide();
            RestoreReader();
            Reader = reader;
            readerHandle = reader?.Handle ?? IntPtr.Zero;
            ObserveReaderLocation(reader?.ProcessId ?? 0);
            hasLayout = readerMoving = workspaceMoving = splitMoving = captureNativeResize = false;
            observedReader = requestedReader = default;
            frameDpi = panelDpi = 0;
            coverHostedCaption = false;
            if (reader != null)
            {
                Native.GetWindowRect(reader.Handle, out originalReader);
                readerWasMax = Native.IsZoomed(reader.Handle);
                originalCorners = Native.SquareCorners(reader.Handle);
                coverHostedCaption = Reader.Adapter.Name == "Drawboard PDF" &&
                    Native.ClassName(reader.Handle) == "ApplicationFrameWindow";
                hasOriginalStyle = true;
                collapsed = false;
                if (!preserveWorkspace)
                {
                    try { workspace = Native.WorkArea(reader.Handle); }
                    catch (System.ComponentModel.Win32Exception) { workspace = originalReader; }
                }
            }
            BindingChanged?.Invoke();
            Schedule();
        }

        private IntPtr ObserveLocation(uint process) =>
            Native.SetWinEventHook(LocationChanged, LocationChanged, IntPtr.Zero, callback, process, 0, 0);

        private void ObserveReaderLocation(uint process)
        {
            // Bound-process and panel events cover sizing and DPI changes. Global location
            // events from cursor, caret and unrelated windows do not need to reach the dispatcher.
            if (process == panelProcess) process = 0;
            if (process == readerLocationProcess && (process == 0 || readerLocationHook != IntPtr.Zero)) return;
            if (readerLocationHook != IntPtr.Zero) Native.UnhookWinEvent(readerLocationHook);
            readerLocationProcess = process;
            readerLocationHook = process == 0 ? IntPtr.Zero : ObserveLocation(process);
        }

        internal void Schedule()
        {
            if (!sync.IsEnabled) sync.Start();
        }

        internal void Toggle()
        {
            collapsed = !collapsed;
            BindingChanged?.Invoke();
            Schedule();
        }

        internal void BeginSplitMove(int screenX)
        {
            if (!hasLayout || collapsed || sidebarCollapsed) return;
            splitPointerOffset = screenX - previous.Panel.Left;
            proposedRatio = Ratio;
            splitMoving = true;
            collapseAfterDrag = false;
            sync.Stop();
            requestedSplitGuideX = previous.Panel.Left;
            PublishSplitGuide();
        }

        internal void ResizeTo(int screenX)
        {
            if (!splitMoving) return;
            int splitX = screenX - splitPointerOffset;
            int snap = (int)Math.Round(24 * Math.Max(96, frameDpi) / 96d);
            collapseAfterDrag = splitX >= workspace.Right - snap;
            if (collapseAfterDrag)
            {
                ScheduleSplitGuide(workspace.Right - 2);
                return;
            }
            proposedRatio = RatioAt(splitX);
            int minimumReader = Math.Min(workspace.Width / 2, (int)Math.Round(280 * Math.Max(96, frameDpi) / 96d));
            int minimumPanel = Math.Min(workspace.Width / 2, (int)Math.Round(310 * Math.Max(96, frameDpi) / 96d));
            int width = Math.Max(minimumPanel, Math.Min(workspace.Width - minimumReader, (int)Math.Round(workspace.Width * proposedRatio)));
            ScheduleSplitGuide(workspace.Right - width);
        }

        internal void EndSplitMove(bool canceled = false)
        {
            if (!splitMoving) return;
            splitMoving = false;
            HideSplitGuide();
            if (!collapseAfterDrag && !canceled) Ratio = proposedRatio;
            if (collapseAfterDrag && !canceled) SetSidebarCollapsed(true);
            collapseAfterDrag = false;
            Schedule();
        }

        internal void SetSidebarCollapsed(bool hidden)
        {
            if (sidebarCollapsed == hidden || Reader == null) return;
            sidebarCollapsed = hidden;
            SidebarVisibilityChanged?.Invoke();
            Schedule();
        }

        private double RatioAt(int splitX) => workspace.Width > 0
            ? Math.Min(.65, Math.Max(.20, (workspace.Right - splitX) / (double)workspace.Width)) : Ratio;

        private void ScheduleSplitGuide(int x)
        {
            requestedSplitGuideX = x;
            if (splitGuideX != x && !splitPreviewTimer.IsEnabled) splitPreviewTimer.Start();
        }

        private void PublishSplitGuide()
        {
            if (!requestedSplitGuideX.HasValue || splitGuideX == requestedSplitGuideX) return;
            splitGuideX = requestedSplitGuideX;
            SplitPreviewChanged?.Invoke(new Native.Rect(splitGuideX.Value, previous.Panel.Top, 2, previous.Panel.Height));
        }

        private void HideSplitGuide()
        {
            splitPreviewTimer.Stop();
            requestedSplitGuideX = null;
            if (!splitGuideX.HasValue) return;
            splitGuideX = null;
            SplitPreviewChanged?.Invoke(null);
        }

        internal void BeginWorkspaceMove()
        {
            if (!hasLayout || collapsed || Reader == null) return;
            workspaceMoving = true;
            dragOrigin = previous;
            sync.Stop();
        }

        internal void FollowWorkspace(int x, int y)
        {
            if (!workspaceMoving || Reader == null) return;
            int dx = x - dragOrigin.Header.Left;
            int dy = y - dragOrigin.Header.Top;
            var reader = dragOrigin.Reader;
            var sidebar = dragOrigin.Panel;
            workspace = new Native.Rect(x, y, dragOrigin.Header.Width, dragOrigin.Reader.Bottom - dragOrigin.Header.Top);
            requestedReader = readerFrame.Outer(new Native.Rect(reader.Left + dx, reader.Top + dy, reader.Width, reader.Height));
            Native.Place(readerHandle, requestedReader);
            if (!sidebarCollapsed)
                Native.Place(panel, panelFrame.Outer(new Native.Rect(sidebar.Left + dx, sidebar.Top + dy, sidebar.Width, sidebar.Height)));
        }

        internal void EndWorkspaceMove()
        {
            if (!workspaceMoving) return;
            workspaceMoving = false;
            Schedule();
        }

        private void OnEvent(IntPtr hook, uint kind, IntPtr hwnd, int obj, int child, uint thread, uint time)
        {
            if (kind == 3)
            {
                if (hwnd == readerHandle && panelHidden && !collapsed && !sidebarCollapsed) Schedule();
                KeepActivePanesTogether();
                ForegroundChanged?.Invoke();
                return;
            }
            if (obj != 0 || child != 0 || hwnd == IntPtr.Zero) return;
            if (hwnd == panel)
            {
                if (kind == LocationChanged && !workspaceMoving)
                {
                    uint dpi = Native.GetDpiForWindow(panel);
                    if (dpi != panelDpi) Schedule();
                }
                return;
            }
            if (hwnd != readerHandle)
            {
                if (coverHostedCaption && hostedCaption?.ClipsCaption != true && kind == LocationChanged &&
                    Native.GetAncestor(hwnd, 2) == readerHandle && Native.ClassName(hwnd) == "ApplicationFrameTitleBarWindow" &&
                    Native.IsWindowVisible(hwnd))
                {
                    frameDpi = 0;
                    Schedule();
                }
                return;
            }
            if (kind == 0x800C) BindingChanged?.Invoke(); // The reader switched documents or renamed a tab.
            if (kind == 10) readerMoving = captureNativeResize = true;
            if (kind == 11) { readerMoving = false; captureNativeResize = true; }
            Schedule();
        }

        private void KeepActivePanesTogether()
        {
            if (!hasLayout || collapsed || !ReaderAlive || Native.IsIconic(readerHandle)) return;
            IntPtr foreground = Native.GetForegroundWindow();
            if (foreground == IntPtr.Zero) return;
            if (foreground == readerHandle)
            {
                if (!panelHidden) Native.OrderBehind(panel, foreground);
                Native.RaiseCaption(HeaderHandle, foreground);
            }
            else if (foreground == panel || foreground == HeaderHandle)
            {
                if (foreground == HeaderHandle && !panelHidden) Native.OrderBehind(panel, foreground);
                Native.OrderBehind(readerHandle, foreground);
                if (foreground == panel) Native.RaiseCaption(HeaderHandle, foreground);
            }
        }

        private void Synchronize()
        {
            if (workspaceMoving || splitMoving) return;
            if (Reader != null && !Reader.IsCurrent)
            {
                BindReader(null);
                return;
            }
            if (collapsed || Reader == null || Native.IsIconic(readerHandle))
            {
                HeaderChanged?.Invoke(null);
                HidePanel();
                if (collapsed || Reader == null)
                {
                    ReleaseCaption();
                    RestoreReaderControls();
                    RestoreBorders();
                    if (collapsed && hasLayout)
                    {
                        RestorePosition();
                        hasLayout = false;
                    }
                }
                else if (hostedCaption?.IsApplied == true)
                {
                    // A minimized window is still bound. Avoid changing its buttons while Windows restores it.
                    hostedCaption.ReleaseClip();
                    frameDpi = 0;
                }
                return;
            }

            if (!Native.GetWindowRect(readerHandle, out var raw)) return;
            try
            {
                if (Native.IsZoomed(readerHandle))
                {
                    ReleaseCaption();
                    workspace = Native.WorkArea(readerHandle);
                    frameDpi = 0;
                    hasLayout = false;
                    Native.ShowWindowAsync(readerHandle, 9);
                    Schedule();
                    return;
                }

                bool wasLaidOut = hasLayout;
                bool wasHidden = panelHidden;
                uint dpi = Native.GetDpiForWindow(readerHandle);
                if (frameDpi != dpi || !wasLaidOut)
                {
                    if (coverHostedCaption && hostedCaption == null) hostedCaption = new HostedCaptionClip(readerHandle);
                    hostedCaption?.ReleaseClip();
                    readerFrame = Native.MeasureFrame(readerHandle, hostedCaption);
                    if (hostedCaption?.HasHiddenControls != true && Native.HideCaptionControls(readerHandle))
                        captionControlsHidden = true;
                    if (!readerBorder.HasValue) readerBorder = Native.SuppressBorder(readerHandle);
                    if (!panelBorder.HasValue) panelBorder = Native.SuppressBorder(panel, true);
                    frameDpi = dpi;
                }
                uint currentPanelDpi = Native.GetDpiForWindow(panel);
                if (panelDpi != currentPanelDpi) { panelFrame = Native.MeasureFrame(panel); panelDpi = currentPanelDpi; }
                var visible = readerFrame.Visible(raw);
                double scale = Math.Max(96, dpi) / 96d;
                if (wasLaidOut && !splitMoving && !raw.Equals(observedReader) && !raw.Equals(requestedReader))
                    FollowReader(visible, scale);
                observedReader = raw;
                if (!readerMoving) captureNativeResize = false;

                var layout = Layout.Calculate(Native.WorkArea(workspace), workspace, Ratio, scale, false,
                    hostedCaptionHeight: hostedCaption?.ClipsCaption == true ? readerFrame.Top : 0,
                    sidebarCollapsed: sidebarCollapsed);
                workspace = new Native.Rect(layout.Header.Left, layout.Header.Top, layout.Header.Width, layout.Reader.Bottom - layout.Header.Top);
                var side = layout.Panel;
                if (wasLaidOut && visible.Left == layout.Reader.Left && visible.Top == layout.Reader.Top &&
                    visible.Right >= layout.Reader.Left + Math.Min(200, layout.Reader.Width) && visible.Right < side.Right - 40)
                {
                    // While the other process is growing, keep the sidebar over the old seam until
                    // its new edge arrives. When it shrinks, widen the sidebar first.
                    int edge = Math.Min(visible.Right, side.Left);
                    side = new Native.Rect(edge, side.Top, side.Right - edge, side.Height);
                }
                if (!sidebarCollapsed && !Native.Place(panel, panelFrame.Outer(side))) PlacementFailed?.Invoke();
                if (!readerMoving)
                {
                    requestedReader = readerFrame.Outer(layout.Reader);
                    if (!Native.Place(readerHandle, requestedReader)) PlacementFailed?.Invoke();
                }
                if (hostedCaption?.IsApplied == true)
                    hostedCaption.Apply(readerFrame.Region(raw));
                previous = layout;
                hasLayout = true;
                HeaderChanged?.Invoke(layout.Header);
                if (sidebarCollapsed) HidePanel();
                else ShowPanel();
                if (!wasLaidOut || wasHidden) KeepActivePanesTogether();
            }
            catch (System.ComponentModel.Win32Exception) { PlacementFailed?.Invoke(); }
        }

        private void FollowReader(Native.Rect visible, double scale)
        {
            bool widthChanged = visible.Width != previous.Reader.Width;
            bool heightChanged = visible.Height != previous.Reader.Height;
            if (!widthChanged && !heightChanged)
            {
                workspace = new Native.Rect(visible.Left, visible.Top - previous.Header.Height, workspace.Width, workspace.Height);
                return;
            }
            if (widthChanged && !sidebarCollapsed && (!captureNativeResize || visible.Right != previous.Reader.Right))
                Ratio = RatioAt(visible.Right);
            if (heightChanged)
                workspace = new Native.Rect(workspace.Left, visible.Top - previous.Header.Height, workspace.Width,
                    Math.Max((int)(570 * scale), visible.Height + previous.Header.Height));
        }

        private void ShowPanel()
        {
            if (!panelHidden) return;
            Native.ShowWindowAsync(panel, 4);
            panelHidden = false;
        }

        private void HidePanel()
        {
            if (panelHidden) return;
            Native.ShowWindowAsync(panel, 0);
            panelHidden = true;
        }

        private bool ReaderAlive => readerHandle != IntPtr.Zero && Native.IsWindow(readerHandle) &&
            Reader != null && Native.ProcessId(readerHandle) == Reader.ProcessId;

        private void RestorePosition()
        {
            if (!ReaderAlive || Native.IsIconic(readerHandle)) return;
            if (readerWasMax) Native.ShowWindowAsync(readerHandle, 3);
            else if (originalReader.Width > 0) Native.Place(readerHandle, originalReader);
        }

        private void RestoreReader()
        {
            ReleaseCaption();
            RestoreReaderControls();
            RestoreBorders();
            if (!hasOriginalStyle || !ReaderAlive) return;
            if (hasLayout) RestorePosition();
            Native.RestoreCorners(readerHandle, originalCorners);
            hasOriginalStyle = false;
        }

        private void RestoreBorders()
        {
            if (ReaderAlive) Native.RestoreBorder(readerHandle, readerBorder);
            Native.RestoreBorder(panel, panelBorder);
            readerBorder = panelBorder = null;
        }

        private void RestoreReaderControls()
        {
            if (!captionControlsHidden) return;
            if (ReaderAlive) Native.RestoreCaptionControls(readerHandle);
            captionControlsHidden = false;
            frameDpi = 0;
        }

        private void ReleaseCaption()
        {
            if (hostedCaption == null) return;
            hostedCaption.Dispose();
            hostedCaption = null;
            frameDpi = 0;
        }

        public void Dispose()
        {
            sync.Stop();
            HideSplitGuide();
            foreach (var hook in hooks) Native.UnhookWinEvent(hook);
            if (panelLocationHook != IntPtr.Zero) Native.UnhookWinEvent(panelLocationHook);
            ObserveReaderLocation(0);
            RestoreReader();
            GC.KeepAlive(callback);
        }
    }
}

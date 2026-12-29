using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace AnyMargin
{
    internal sealed partial class MainWindow : Window
    {
        private readonly SettingsStore store;
        private Settings settings;
        private Strings strings;
        private readonly DispatcherTimer debounce;
        private readonly DispatcherTimer savePosition;
        private readonly DispatcherTimer themeWatcher;
        private readonly ChatHost chat;
        private readonly ReaderWindow startupReader;
        private IntPtr hwnd;
        private Docking docking;
        private Selection selection;
        private SelectionGesture gesture;
        private Hotkeys hotkeys;
        private Forms.NotifyIcon tray;
        private TextBlock status;
        private TextBlock captureNotice;
        private TextBlock readerLabel, siteLabel;
        private ProviderWelcome welcome;
        private Button sidebarToggle, retryInsertion;
        private ContentControl standaloneCaption, headerSlot, drawerSlot;
        private DockPanel dockSurface;
        private Grid offlineCard;
        private Thumb splitter;
        private Window workspaceHeader;
        private HwndSource splitGuide;
        private readonly List<Window> resizeEdges = new List<Window>();
        private Button workspaceSizeButton, standaloneSizeButton;
        private bool splitGuideVisible;
        private bool workspaceDrag;
        private bool writing;
        private string diagnostic = "Ready";
        private string pendingText;
        private ChatProvider pendingProvider;
        private ReaderWindow contextFileReader;
        private string contextFile, contextFileTitle;
        private int providerVersion;
        private Brush surface, raised, foreground, muted, border, accent;
        private bool closing, inserting, allowedGestureCopy, choosingReader, displayedDark, samplingTheme;
        private bool? readerDark;
        private ReaderWindow foregroundReader;
        private TaskCompletionSource<bool> activeRead;
        private int selectionVersion;

        internal MainWindow(SettingsStore store, ReaderWindow startupReader = null)
        {
            this.store = store;
            this.startupReader = startupReader;
            settings = store.Load(out bool recovered);
            chat = new ChatHost(store.WebProfile, settings.ProxyServer, settings.ProxyPacUrl);
            chat.SelectProvider(ChatProvider.Find(settings.Provider));
            strings = new Strings(settings.Language);
            if (recovered) diagnostic = "ConfigRecovered";
            Title = strings["App"];
            Width = 515;
            Height = 750;
            MinWidth = 295;
            MinHeight = 280;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 13;
            WindowStyle = WindowStyle.None;
            ShowActivated = startupReader == null;
            if (startupReader != null) Opacity = 0;
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 0, ResizeBorderThickness = new Thickness(5), GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false
            });
            debounce = new DispatcherTimer(DispatcherPriority.Background, Dispatcher);
            debounce.Tick += async (sender, e) =>
            {
                debounce.Stop();
                await ReadSelection(false, allowedGestureCopy && settings.ClipboardOnDrag);
            };
            savePosition = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromMilliseconds(450) };
            savePosition.Tick += (sender, e) => { savePosition.Stop(); SavePosition(); };
            themeWatcher = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromSeconds(4) };
            themeWatcher.Tick += async (sender, e) => await RefreshReaderTheme();
            SourceInitialized += InitializeWindows;
            chat.Changed += RefreshChat;
            LocationChanged += (sender, e) => SchedulePositionSave();
            SizeChanged += (sender, e) => SchedulePositionSave();
            BuildUi();
        }

        private void InitializeWindows(object sender, EventArgs e)
        {
            hwnd = new WindowInteropHelper(this).Handle;
            ApplyNativeTheme();
            if (settings.Window != null)
            {
                var rect = new Native.Rect(settings.Window[0], settings.Window[1], settings.Window[2], settings.Window[3]);
                try
                {
                    var work = Native.WorkArea(rect);
                    int width = Math.Min(work.Width, rect.Width);
                    int height = Math.Min(work.Height, rect.Height);
                    Native.Place(hwnd, new Native.Rect(Math.Max(work.Left, Math.Min(rect.Left, work.Right - width)),
                        Math.Max(work.Top, Math.Min(rect.Top, work.Bottom - height)), width, height));
                }
                catch (Win32Exception) { ShowStatus("PlacementFailed"); }
            }
            docking = new Docking(hwnd, Dispatcher) { Ratio = settings.Ratio };
            docking.ForegroundChanged += OnWorkspaceForegroundChanged;
            Activated += (source, args) => OnWorkspaceForegroundChanged();
            docking.BindingChanged += OnBindingChanged;
            docking.PlacementFailed += () => ShowStatus("PlacementFailed");
            docking.HeaderChanged += PresentWorkspaceHeader;
            docking.SplitPreviewChanged += PresentSplitGuide;
            docking.SidebarVisibilityChanged += RefreshSidebarButton;
            selection = new Selection(Dispatcher);
            selection.Changed += () => QueueRead(false);
            gesture = new SelectionGesture();
            gesture.DragEnded += QueueRead;
            hotkeys = new Hotkeys(hwnd);
            hotkeys.Invoked += async action => await HandleHotkey(action);
            ConfigureHotkeys();
            BuildTray();
            if (!docking.HasAllHooks) ShowStatus("WindowHooksFailed");
            SystemEvents.DisplaySettingsChanged += DisplayChanged;
            StateChanged += (source, args) =>
            {
                UpdateSizeButton(standaloneSizeButton, WindowState == WindowState.Maximized);
                if (WindowState == WindowState.Minimized && docking.Reader != null)
                    Native.ShowWindowAsync(docking.Reader.Handle, 6);
                if (WindowState == WindowState.Normal) docking.Schedule();
            };
            if (startupReader != null) BindReader(startupReader);
        }

        private void DisplayChanged(object sender, EventArgs e) => Dispatcher.BeginInvoke(new Action(() => docking?.Schedule()));

        private void OnWorkspaceForegroundChanged()
        {
            if (closing || docking == null) return;
            UpdateCaptureScope();
            IntPtr foregroundWindow = Native.GetForegroundWindow();
            chat.ObserveWorkspaceForeground(foregroundWindow != IntPtr.Zero &&
                (foregroundWindow == hwnd || foregroundWindow == docking.HeaderHandle || docking.Reader?.IsForeground == true));
        }

        private void BuildUi()
        {
            bool dark = DarkTheme;
            displayedDark = dark;
            surface = BrushFrom(dark ? "#181C1D" : "#F3F6F5");
            raised = BrushFrom(dark ? "#222829" : "#FFFFFF");
            foreground = BrushFrom(dark ? "#F0F5F3" : "#1B2626");
            muted = BrushFrom(dark ? "#BAC9C4" : "#4F6160");
            border = BrushFrom(dark ? "#3B4746" : "#D8E2DF");
            accent = BrushFrom(dark ? "#93D0BE" : "#156453");
            Background = raised;
            Foreground = foreground;
            ApplyNativeTheme();
            chat.SetDarkTheme(dark);
            if (dockSurface == null) ComposeShell();
            RebuildSplitterStyle();

            standaloneCaption.Content = Caption(this, true);
            if (workspaceHeader != null)
            {
                workspaceHeader.Background = surface;
                workspaceHeader.Content = Caption(workspaceHeader, false);
            }

            var identity = new DockPanel { Margin = new Thickness(13, 8, 12, 8) };
            var providers = new ProviderPicker(chat.Provider, foreground, raised, border, dark);
            System.Windows.Automation.AutomationProperties.SetName(providers, strings["AiProvider"]);
            providers.SelectionChanged += (sender, args) =>
            {
                if (providers.SelectedProvider is ChatProvider selected && selected != chat.Provider)
                {
                    providerVersion++;
                    chat.SelectProvider(selected);
                    settings.Provider = selected.Id;
                    SaveSettings();
                    ShowStatus("Ready");
                }
            };
            DockPanel.SetDock(providers, Dock.Left);
            identity.Children.Add(providers);
            siteLabel = Label(chat.Origin, muted);
            siteLabel.FontSize = 11;
            siteLabel.TextTrimming = TextTrimming.CharacterEllipsis;
            siteLabel.TextWrapping = TextWrapping.NoWrap;
            siteLabel.Margin = new Thickness(10, 0, 0, 0);
            siteLabel.VerticalAlignment = VerticalAlignment.Center;
            identity.Children.Add(siteLabel);
            headerSlot.Content = new Border { Background = raised, BorderBrush = border,
                BorderThickness = new Thickness(0, 0, 0, 1), Child = identity };

            status = Label("", muted);
            status.FontSize = 12;
            status.Margin = new Thickness(14, 0, 14, 9);
            ShowStatus(diagnostic);
            captureNotice = Label("", muted);
            captureNotice.FontSize = 12;
            captureNotice.Margin = new Thickness(14, 0, 14, 9);
            RefreshCaptureNotice();
            var drawerLayout = new StackPanel();
            drawerLayout.Children.Add(BuildDocumentBar());
            retryInsertion = Button("RetryInsertion", RetryPendingInsertion);
            retryInsertion.Margin = new Thickness(14, 0, 12, 4);
            retryInsertion.HorizontalAlignment = HorizontalAlignment.Left;
            drawerLayout.Children.Add(retryInsertion);
            RefreshPendingInsertion();
            drawerLayout.Children.Add(status);
            drawerLayout.Children.Add(captureNotice);
            drawerSlot.Content = new Border { Child = drawerLayout, BorderBrush = border,
                Background = surface, BorderThickness = new Thickness(0, 1, 0, 0) };
            RefreshDocumentBar();

            offlineCard.Children.Clear();
            welcome = new ProviderWelcome(strings, dark, raised, foreground, muted,
                async () => await chat.OpenProvider(), async () => await chat.Reload(),
                async () => await chat.OpenNetworkLogin(DialogOwner, strings),
                async () => await chat.FinishNetworkLogin());
            offlineCard.Children.Add(welcome);
            RefreshChat();
        }

        private void ComposeShell()
        {
            dockSurface = new DockPanel { LastChildFill = true };
            standaloneCaption = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch };
            DockPanel.SetDock(standaloneCaption, Dock.Top);
            dockSurface.Children.Add(standaloneCaption);

            splitter = new Thumb { Width = 6, Cursor = Cursors.SizeWE, Visibility = Visibility.Collapsed };
            splitter.DragStarted += (sender, args) => docking?.BeginSplitMove(SplitterPointer());
            splitter.DragDelta += (sender, args) => docking?.ResizeTo(SplitterPointer());
            splitter.DragCompleted += (sender, args) =>
            {
                if (!args.Canceled) docking?.ResizeTo(SplitterPointer());
                docking?.EndSplitMove(args.Canceled);
                SchedulePositionSave();
            };
            DockPanel.SetDock(splitter, Dock.Left);
            dockSurface.Children.Add(splitter);

            headerSlot = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch };
            drawerSlot = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch };
            DockPanel.SetDock(headerSlot, Dock.Top);
            DockPanel.SetDock(drawerSlot, Dock.Bottom);
            dockSurface.Children.Add(headerSlot);
            dockSurface.Children.Add(drawerSlot);
            var web = new Grid();
            web.Children.Add(chat.Surface);
            offlineCard = new Grid();
            web.Children.Add(offlineCard);
            dockSurface.Children.Add(web);
            Content = dockSurface;
        }

        private int SplitterPointer() => Native.GetCursorPos(out var point) ? point.X :
            (int)Math.Round(splitter.PointToScreen(Mouse.GetPosition(splitter)).X);

        private void RebuildSplitterStyle()
        {
            splitter.ToolTip = strings["Resize"];
            System.Windows.Automation.AutomationProperties.SetName(splitter, strings["Resize"]);
            var line = new FrameworkElementFactory(typeof(Border)) { Name = "Join" };
            line.SetValue(Border.BackgroundProperty, raised);
            line.SetValue(Border.BorderThicknessProperty, new Thickness(1, 0, 0, 0));
            line.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
            var template = new ControlTemplate(typeof(Thumb)) { VisualTree = line };
            foreach (var property in new[] { IsMouseOverProperty, Thumb.IsDraggingProperty })
            {
                var active = new Trigger { Property = property, Value = true };
                active.Setters.Add(new Setter(Border.BorderBrushProperty, accent, "Join"));
                template.Triggers.Add(active);
            }
            splitter.Template = template;
        }

        private UIElement Caption(Window window, bool standalone)
        {
            var caption = new DockPanel { Background = surface, Height = 42, LastChildFill = true };
            var commands = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0) };
            DockPanel.SetDock(commands, Dock.Right);
            commands.Children.Add(Button("Choose", ChooseReader));
            commands.Children.Add(Button("Options", OpenSettings));
            if (!standalone)
            {
                sidebarToggle = Button("Toggle", ToggleSidebar);
                sidebarToggle.MinWidth = 31;
                System.Windows.Automation.AutomationProperties.SetAutomationId(sidebarToggle, "chat-sidebar-toggle");
                RefreshSidebarButton();
                commands.Children.Add(sidebarToggle);
            }
            commands.Children.Add(SymbolButton("Minimize", "−", () =>
            {
                if (docking?.Reader != null) Native.ShowWindowAsync(docking.Reader.Handle, 6);
                else WindowState = WindowState.Minimized;
            }));
            Action toggleSize = () =>
            {
                if (standalone) WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                else docking.ToggleMaximize();
            };
            var sizeButton = SymbolButton("Maximize", "", toggleSize);
            sizeButton.FontFamily = new FontFamily("Segoe MDL2 Assets");
            sizeButton.FontSize = 11;
            System.Windows.Automation.AutomationProperties.SetAutomationId(sizeButton, "workspace-size-toggle");
            if (standalone) standaloneSizeButton = sizeButton;
            else workspaceSizeButton = sizeButton;
            UpdateSizeButton(sizeButton, standalone ? WindowState == WindowState.Maximized : docking.Maximized);
            commands.Children.Add(sizeButton);
            commands.Children.Add(SymbolButton("Close", "×", Close));
            caption.Children.Add(commands);

            var brand = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Transparent,
                Margin = new Thickness(13, 0, 2, 0) };
            brand.Children.Add(new TextBlock { Text = strings["Workspace"], FontSize = 13, FontWeight = FontWeights.SemiBold,
                Foreground = foreground, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            if (!standalone)
            {
                readerLabel = new TextBlock { Text = BindingLabel(), Foreground = muted, FontSize = 12,
                    MaxWidth = 420, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(16, 0, 0, 0) };
                brand.Children.Add(readerLabel);
            }
            brand.MouseLeftButtonDown += (sender, args) =>
            {
                if (closing) return;
                if (args.ClickCount == 2) { toggleSize(); return; }
                if (args.ClickCount != 1) return;
                if (standalone) { if (Mouse.LeftButton == MouseButtonState.Pressed) DragMove(); }
                else DragWorkspace(window);
            };
            caption.Children.Add(brand);
            return caption;
        }

        private void UpdateSizeButton(Button button, bool maximized)
        {
            if (button == null) return;
            string label = strings[maximized ? "Restore" : "Maximize"];
            if (Equals(button.ToolTip, label)) return;
            button.Content = maximized ? "\uE923" : "\uE922";
            button.ToolTip = label;
            System.Windows.Automation.AutomationProperties.SetName(button, label);
        }

        private Button SymbolButton(string key, string symbol, Action action)
        {
            var button = Button(key, action);
            button.Content = symbol;
            button.ToolTip = strings[key];
            button.MinWidth = 29;
            System.Windows.Automation.AutomationProperties.SetName(button, strings[key]);
            return button;
        }

        private void RefreshSidebarButton()
        {
            if (sidebarToggle == null || docking == null) return;
            bool hidden = docking.SidebarCollapsed;
            string label = strings[hidden ? "ShowSidebar" : "HideSidebar"];
            var icon = new Canvas { Width = 16, Height = 14 };
            var outline = new System.Windows.Shapes.Rectangle
            {
                Width = 15, Height = 12, RadiusX = 2, RadiusY = 2, Stroke = foreground, StrokeThickness = 1.2
            };
            Canvas.SetTop(outline, 1);
            icon.Children.Add(outline);
            var right = new System.Windows.Shapes.Rectangle { Width = 4, Height = 9, Fill = hidden ? Brushes.Transparent : accent,
                Stroke = foreground, StrokeThickness = 0.8 };
            Canvas.SetLeft(right, 9);
            Canvas.SetTop(right, 2.5);
            icon.Children.Add(right);
            sidebarToggle.Content = icon;
            sidebarToggle.ToolTip = label + HotkeyHint("Toggle");
            System.Windows.Automation.AutomationProperties.SetName(sidebarToggle, label);
        }

        private string HotkeyHint(string action) =>
            settings.Hotkeys.TryGetValue(action, out var keys) && !string.IsNullOrWhiteSpace(keys) ? " (" + keys + ")" : "";

        private void PresentWorkspaceHeader(Native.Rect? bounds)
        {
            if (closing) return;
            standaloneCaption.Visibility = bounds.HasValue ? Visibility.Collapsed : Visibility.Visible;
            splitter.Visibility = bounds.HasValue ? Visibility.Visible : Visibility.Collapsed;
            WindowChrome.GetWindowChrome(this).ResizeBorderThickness = new Thickness(bounds.HasValue ? 0 : 5);
            if (!bounds.HasValue)
            {
                foreach (var edge in resizeEdges) edge.Hide();
                if (workspaceHeader?.IsVisible == true) workspaceHeader.Hide();
                return;
            }
            Opacity = 1;
            if (workspaceHeader == null)
            {
                workspaceHeader = new Window
                {
                    Title = strings["Workspace"], WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                    ShowInTaskbar = false, ShowActivated = false, Background = surface, FontFamily = FontFamily,
                    WindowStartupLocation = WindowStartupLocation.Manual
                };
                workspaceHeader.Content = Caption(workspaceHeader, false);
                workspaceHeader.Closing += (sender, args) =>
                {
                    if (closing) return;
                    args.Cancel = true;
                    Dispatcher.BeginInvoke(new Action(Close));
                };
                workspaceHeader.LocationChanged += (sender, args) =>
                {
                    if (workspaceDrag && Native.GetWindowRect(new WindowInteropHelper(workspaceHeader).Handle, out var rect))
                        docking.FollowWorkspace(rect.Left, rect.Top);
                };
            }
            var handle = new WindowInteropHelper(workspaceHeader).EnsureHandle();
            docking.HeaderHandle = handle;
            if (!workspaceHeader.IsVisible)
            {
                Native.SquareCorners(handle);
                Native.SuppressBorder(handle, true);
                Native.Place(handle, Native.MeasureFrame(handle).Outer(bounds.Value));
                workspaceHeader.Show();
            }
            Native.Place(handle, Native.MeasureFrame(handle).Outer(bounds.Value));
            UpdateSizeButton(workspaceSizeButton, docking.Maximized);
            PositionResizeEdges(docking.Bounds);
        }

        // The reader is a separate process. Thin owned strips let the same resize gesture
        // span its frame, the shared header and the WPF sidebar without covering the content.
        private void PositionResizeEdges(Native.Rect bounds)
        {
            if (resizeEdges.Count == 0)
            {
                for (int i = 0; i < 4; i++) resizeEdges.Add(CreateResizeEdge());
                docking.ResizeHandles = resizeEdges.Select(edge => new WindowInteropHelper(edge).EnsureHandle()).ToArray();
            }
            int grip = (int)Math.Round(4 * docking.Scale);
            var strips = new[]
            {
                new Native.Rect(bounds.Left - grip, bounds.Top - grip, bounds.Width + grip * 2, grip * 2),
                new Native.Rect(bounds.Left - grip, bounds.Bottom - grip, bounds.Width + grip * 2, grip * 2),
                new Native.Rect(bounds.Left - grip, bounds.Top + grip, grip * 2, bounds.Height - grip * 2),
                new Native.Rect(bounds.Right - grip, bounds.Top + grip, grip * 2, bounds.Height - grip * 2)
            };
            for (int index = 0; index < strips.Length; index++)
            {
                var window = resizeEdges[index];
                var handle = new WindowInteropHelper(window).EnsureHandle();
                Native.Place(handle, strips[index]);
                if (!window.IsVisible) window.Show();
            }
        }

        private Window CreateResizeEdge()
        {
            var edge = new Window
            {
                Owner = workspaceHeader, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                AllowsTransparency = true, Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)),
                ShowInTaskbar = false, ShowActivated = false, Focusable = false, Width = 1, Height = 1,
                WindowStartupLocation = WindowStartupLocation.Manual
            };
            edge.SourceInitialized += (sender, args) =>
            {
                var source = HwndSource.FromHwnd(new WindowInteropHelper(edge).Handle);
                source.AddHook((IntPtr handle, int message, IntPtr wParam, IntPtr lParam, ref bool handled) =>
                {
                    if (message != 0x0021) return IntPtr.Zero; // WM_MOUSEACTIVATE
                    handled = true;
                    return new IntPtr(3); // MA_NOACTIVATE
                });
            };
            int horizontal = 0, vertical = 0;
            Native.Rect start = default, work = default;
            Native.Point origin = default;
            void IdentifyEdge(Native.Point point)
            {
                var bounds = docking.Bounds;
                int corner = (int)Math.Round(12 * docking.Scale);
                horizontal = point.X < bounds.Left + corner ? -1 : point.X >= bounds.Right - corner ? 1 : 0;
                vertical = point.Y < bounds.Top + corner ? -1 : point.Y >= bounds.Bottom - corner ? 1 : 0;
                edge.Cursor = horizontal == 0 ? Cursors.SizeNS : vertical == 0 ? Cursors.SizeWE :
                    horizontal == vertical ? Cursors.SizeNWSE : Cursors.SizeNESW;
            }
            void Resize(Native.Point point)
            {
                docking.ResizeWorkspace(Layout.Resize(start, work, horizontal, vertical,
                    point.X - origin.X, point.Y - origin.Y, docking.Scale));
            }
            edge.MouseLeftButtonDown += (sender, args) =>
            {
                if (!Native.GetCursorPos(out origin)) return;
                IdentifyEdge(origin);
                start = docking.Bounds;
                work = Native.WorkArea(start);
                args.Handled = edge.CaptureMouse();
            };
            edge.MouseMove += (sender, args) =>
            {
                if (!Native.GetCursorPos(out var point)) return;
                if (edge.IsMouseCaptured) Resize(point);
                else IdentifyEdge(point);
            };
            edge.MouseLeftButtonUp += (sender, args) =>
            {
                if (!edge.IsMouseCaptured) return;
                try { if (Native.GetCursorPos(out var point)) Resize(point); }
                finally { edge.ReleaseMouseCapture(); }
            };
            return edge;
        }

        internal Window WorkspaceHeader => workspaceHeader;

        private void PresentSplitGuide(Native.Rect? bounds)
        {
            if (!bounds.HasValue || closing)
            {
                if (splitGuideVisible) Native.ShowWindowAsync(splitGuide.Handle, 0);
                splitGuideVisible = false;
                return;
            }
            if (splitGuide == null)
            {
                // A solid owned HWND can move without resizing either pane or
                // compositing a per-pixel transparent WPF window on each move.
                var parameters = new HwndSourceParameters("AnyMargin divider preview", 2, 1)
                {
                    ParentWindow = hwnd,
                    WindowStyle = unchecked((int)0x80000000), // WS_POPUP
                    ExtendedWindowStyle = 0x080000A0 // NOACTIVATE | TOOLWINDOW | TRANSPARENT
                };
                splitGuide = new HwndSource(parameters) { RootVisual = new Border() };
            }
            if (!splitGuideVisible)
            {
                ((Border)splitGuide.RootVisual).Background = accent;
                Native.Place(splitGuide.Handle, bounds.Value);
                Native.ShowWindowAsync(splitGuide.Handle, 4); // SW_SHOWNOACTIVATE
                splitGuideVisible = true;
                return;
            }
            Native.MoveSplitGuide(splitGuide.Handle, bounds.Value.Left, bounds.Value.Top);
        }

        private void DragWorkspace(Window window)
        {
            if (Mouse.LeftButton != MouseButtonState.Pressed) return;
            docking.BeginWorkspaceMove();
            workspaceDrag = true;
            try { window.DragMove(); }
            finally { workspaceDrag = false; docking.EndWorkspaceMove(); }
        }

        private void RefreshChat()
        {
            if (siteLabel != null) siteLabel.Text = chat.Origin;
            RefreshDocumentBar();
            RefreshPendingInsertion();
            if (welcome == null) return;
            offlineCard.Visibility = chat.State == ChatState.Ready ? Visibility.Collapsed : Visibility.Visible;
            welcome.ShowProvider(chat.Provider, chat.State, chat.NetworkMessage, chat.NetworkDetail, chat.ProxyMode,
                chat.HasNetworkLogin, chat.WaitingForExternalLogin);
        }

        private string ChooseContextFile(Window owner)
        {
            var picker = new OpenFileDialog { Title = strings["DocumentContext"],
                Filter = strings["DocumentFileFilter"] + "|" + DocumentFile.Filter, CheckFileExists = true };
            if (displayedFile == null)
            {
                string name = DocumentFile.NameFromTitle(contextFileTitle);
                string suggested = DocumentFile.SuggestedPath(name);
                if (suggested != null) picker.InitialDirectory = Path.GetDirectoryName(suggested);
                picker.FileName = name ?? "";
            }
            else picker.InitialDirectory = Path.GetDirectoryName(displayedFile);
            if (picker.ShowDialog(owner) != true) return null;
            var document = ChatAttachment.LocalDocument(picker.FileName);
            if (document == null) ShowStatus("DocumentFileNotSupported");
            return document;
        }

        private string BindingLabel()
        {
            var reader = docking?.Reader;
            return reader?.IsCurrent == true ? Native.Title(reader.Handle) : "";
        }

        private void OnBindingChanged()
        {
            if (readerLabel != null) readerLabel.Text = BindingLabel();
            RefreshDocumentBar();
            UpdateCaptureScope();
            if (!closing && startupReader != null && docking.Reader == null && !choosingReader)
                Dispatcher.BeginInvoke(new Action(ChooseReader));
        }

        private void UpdateCaptureScope()
        {
            if (closing || selection == null || gesture == null) return;
            var reader = docking.Reader;
            ReaderWindow focused = reader?.IsForeground == true ? reader : null;
            bool changed = !ReferenceEquals(foregroundReader, focused);
            if (changed)
            {
                foregroundReader = focused;
                selectionVersion++;
                themeWatcher.Stop();
                if (focused != null) _ = RefreshReaderTheme();
            }
            var automated = settings.AutoSelect ? focused : null;
            selection.Observe(automated);
            gesture.Observe(automated?.Handle ?? IntPtr.Zero, settings.DragDistance);
            if (automated == null)
            {
                debounce.Stop();
                allowedGestureCopy = false;
            }
        }

        private void QueueRead(bool allowCopy)
        {
            if (closing || !settings.AutoSelect || docking.Reader?.IsForeground != true) return;
            if (!debounce.IsEnabled) allowedGestureCopy = false;
            allowedGestureCopy |= allowCopy;
            debounce.Stop();
            debounce.Interval = TimeSpan.FromMilliseconds(settings.Debounce);
            debounce.Start();
        }

        private async Task<string> ReadSelection(bool manual, bool useClipboard)
        {
            var reader = docking.Reader;
            if (reader == null || !reader.IsForeground) return null;
            while (activeRead != null)
            {
                if (!manual) { QueueRead(useClipboard); return null; }
                int activeVersion = selectionVersion;
                await activeRead.Task;
                if (!StillValid(reader, activeVersion)) return null;
            }
            if (manual) debounce.Stop();
            var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            activeRead = completion;
            int version = selectionVersion;
            try
            {
                var read = await selection.Get(reader, manual);
                if (!StillValid(reader, version)) return null;
                if (read.Kind == SelectionKind.OutOfScope)
                {
                    if (manual) ShowStatus("Unavailable");
                    return null;
                }
                string text = read.Text;
                if ((manual && read.Kind != SelectionKind.Text) || (useClipboard && read.Kind == SelectionKind.NoProvider))
                {
                    var captured = await ClipboardTransfer.Capture(hwnd, reader, () => StillValid(reader, version), manual);
                    // Copy can close the reader's selection toolbar and briefly move focus. The
                    // clipboard transaction already verified the source of the selected text.
                    if (closing || !ReferenceEquals(reader, docking.Reader) || !reader.IsCurrent) return null;
                    if (captured.Item1 != ClipboardResult.Captured &&
                        !(manual && captured.Item1 == ClipboardResult.RestoreFailed && !string.IsNullOrWhiteSpace(captured.Item2)))
                    {
                        ShowStatus("Clipboard" + captured.Item1);
                        if (captured.Item1 == ClipboardResult.SourceMismatch)
                            status.Text += " (" + ClipboardTransfer.LastSourceKind + ")";
                        return null;
                    }
                    ShowStatus(captured.Item1 == ClipboardResult.RestoreFailed ? "ClipboardRestoreFailed" : "CapturedClipboard");
                    text = captured.Item2;
                }
                else if (read.Kind == SelectionKind.Text && manual) ShowStatus("CapturedUia");
                else if (read.Kind == SelectionKind.Unavailable && manual) ShowStatus("Unavailable");
                else if (manual && string.IsNullOrWhiteSpace(text)) ShowStatus("ClipboardNoText");

                if (!manual) ShowSelectionPreview(text);
                return text;
            }
            finally { activeRead = null; completion.TrySetResult(true); }
        }

        private bool StillValid(ReaderWindow reader, int version) =>
            !closing && version == selectionVersion && ReferenceEquals(reader, docking.Reader) && reader.IsForeground;

        private void ChooseReader()
        {
            if (closing || choosingReader) return;
            choosingReader = true;
            try
            {
                var dialog = new ReaderPicker(strings, docking.Reader != null ? DialogOwner : null);
                if (dialog.ShowDialog() == true) BindReader(dialog.SelectedReader);
                else if (startupReader != null && docking.Reader == null) { closing = true; Close(); }
            }
            finally { choosingReader = false; }
        }

        internal void BindReader(ReaderWindow reader)
        {
            readerDark = null;
            ReaderLauncher.Activate(reader);
            ShowSelectionPreview(null);
            ClearPendingInsertion();
            docking.BindReader(reader);
            if (!IsVisible && IsLoaded) Show();
            ShowStatus("Bound");
            _ = RefreshReaderTheme();
        }

        private async Task CaptureAndInsert(string prompt = null)
        {
            if (closing) return;
            IntPtr foregroundWindow = Native.GetForegroundWindow();
            bool inWorkspace = foregroundWindow != IntPtr.Zero &&
                (foregroundWindow == hwnd || foregroundWindow == docking.HeaderHandle);
            var reader = docking.Reader;
            if (inserting || writing || attaching)
            {
                if (reader?.IsForeground == true || inWorkspace)
                    ShowStatus("ShortcutBusy");
                return;
            }
            if (reader == null || !reader.IsCurrent)
            {
                if (inWorkspace) ShowStatus("ReaderFocus");
                return;
            }
            if (!reader.IsForeground && !inWorkspace) return;
            inserting = true;
            try
            {
                // Insertion moves focus to the sidebar. A second explicit shortcut
                // can return to the same bound reader before reading its selection.
                if (!reader.IsForeground)
                {
                    Native.SetForegroundWindow(reader.Handle);
                    for (int attempt = 0; attempt < 6 && !reader.IsForeground && !closing; attempt++)
                        await Task.Delay(25);
                    if (closing) return;
                    if (!reader.IsForeground || !ReferenceEquals(reader, docking.Reader))
                    {
                        ShowStatus("ReaderFocus");
                        return;
                    }
                }
                // A fast shortcut can precede the queued foreground event.
                UpdateCaptureScope();
                var provider = chat.Provider;
                int destination = providerVersion;
                var target = chat.CurrentTarget();
                bool ready = target();
                ShowStatus("ReadingSelection");
                string text = await ReadSelection(true, true);
                if (closing) return;
                if (!string.IsNullOrWhiteSpace(text))
                {
                    if (!string.IsNullOrWhiteSpace(prompt)) text = prompt + "\n\n" + text;
                    if (docking.Collapsed) docking.Toggle();
                    docking.SetSidebarCollapsed(false);
                    if (!ready) KeepPendingInsertion(provider, text, "ComposerNotReady");
                    else if (destination != providerVersion || !target()) KeepPendingInsertion(provider, text, "ComposerPageChanged");
                    else await InsertText(text, diagnostic == "ClipboardRestoreFailed", target);
                }
                else
                {
                    // Delay layout until after capture so resizing the reader cannot drop the selection.
                    if (docking.Collapsed) docking.Toggle();
                    docking.SetSidebarCollapsed(false);
                    if (diagnostic == "ReadingSelection") ShowStatus("CaptureInterrupted");
                }
            }
            finally { inserting = false; }
        }

        private async Task InsertText(string text, bool clipboardNeedsReview = false, Func<bool> target = null)
        {
            if (string.IsNullOrWhiteSpace(text)) { ShowStatus("NoDraft"); return; }
            if (writing || closing) return;
            writing = true;
            var provider = chat.Provider;
            int destination = providerVersion;
            try
            {
                target = target ?? chat.CurrentTarget();
                if (docking.Collapsed) docking.Toggle();
                docking.SetSidebarCollapsed(false);
                for (int tick = 0; tick < 20 && !closing && !Native.IsWindowVisible(hwnd); tick++) await Task.Delay(25);
                if (closing) return;
                await Dispatcher.InvokeAsync(() => chat.Surface.UpdateLayout(), DispatcherPriority.Loaded);
                if (closing) return;
                var front = Native.GetForegroundWindow();
                if (front != hwnd && front != docking.HeaderHandle && docking.Reader?.IsForeground != true)
                {
                    KeepPendingInsertion(provider, text, "WorkspaceLeft");
                    return;
                }
                var result = destination == providerVersion && target() ? await chat.InsertIntoComposer(text) : ChatInsertResult.PageChanged;
                if (closing) return;
                if (result == ChatInsertResult.Inserted)
                {
                    if (pendingProvider == provider) ClearPendingInsertion();
                    ShowSelectionPreview(null);
                    ShowStatus(clipboardNeedsReview ? "InsertedClipboardNotRestored" : "InsertedIntoChat");
                }
                else if (result == ChatInsertResult.Uncertain)
                {
                    if (pendingProvider == provider && pendingText == text) ClearPendingInsertion();
                    ShowStatus("ComposerUncertain");
                }
                else KeepPendingInsertion(provider, text, result == ChatInsertResult.PageChanged ? "ComposerPageChanged" : chat.LastInsertionDiagnostic);
            }
            finally { writing = false; }
        }

        private void KeepPendingInsertion(ChatProvider provider, string text, string statusKey)
        {
            pendingProvider = provider;
            pendingText = text;
            RefreshPendingInsertion();
            ShowStatus(statusKey);
        }

        private void ClearPendingInsertion()
        {
            pendingProvider = null;
            pendingText = null;
            RefreshPendingInsertion();
        }

        private void RefreshPendingInsertion()
        {
            if (retryInsertion != null)
                retryInsertion.Visibility = pendingProvider == chat.Provider && pendingText != null ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void RetryPendingInsertion()
        {
            if (pendingProvider == chat.Provider && pendingText != null) await InsertText(pendingText);
        }

        internal async Task HandleHotkey(string action)
        {
            if (action == "Toggle") { ToggleSidebar(); return; }
            if (action == "Capture") { await CaptureAndInsert(); return; }
            if (action == "Clear")
            {
                if (docking.Reader?.IsForeground == true || Native.GetForegroundWindow() == hwnd)
                { ShowSelectionPreview(null); ClearPendingInsertion(); ShowStatus("Ready"); }
                return;
            }
            string prompt = settings.Prompts.TryGetValue(action, out string custom) && !string.IsNullOrWhiteSpace(custom)
                ? custom : strings["Prompt" + action];
            await CaptureAndInsert(prompt);
        }

        private void TogglePanel()
        {
            if (WindowState == WindowState.Minimized && !docking.Collapsed) { WindowState = WindowState.Normal; return; }
            docking.Toggle();
        }

        private void ToggleSidebar()
        {
            if (docking == null) return;
            if (docking.Collapsed)
            {
                docking.Toggle();
                docking.SetSidebarCollapsed(false);
                return;
            }
            if (docking.Reader != null && Native.IsIconic(docking.Reader.Handle))
            {
                Native.ShowWindowAsync(docking.Reader.Handle, 9);
                docking.SetSidebarCollapsed(false);
                return;
            }
            docking.SetSidebarCollapsed(!docking.SidebarCollapsed);
        }

        private void BuildTray()
        {
            tray?.Dispose();
            tray = new Forms.NotifyIcon { Text = strings["App"], Icon = System.Drawing.Icon.ExtractAssociatedIcon(Process.GetCurrentProcess().MainModule.FileName) };
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add(strings["ToggleWorkspace"], null, (sender, args) => TogglePanel());
            menu.Items.Add(strings["Exit"], null, (sender, args) => { closing = true; Close(); });
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += (sender, args) => TogglePanel();
            tray.Visible = true;
        }

        private void ConfigureHotkeys()
        {
            hotkeys.Configure(settings);
            RefreshCaptureNotice();
        }

        private void RefreshCaptureNotice()
        {
            if (captureNotice == null) return;
            captureNotice.Text = CaptureShortcutStatus(showRegistered: false);
            captureNotice.Visibility = captureNotice.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private string CaptureShortcutStatus(bool showRegistered)
        {
            string shortcut = settings.Hotkeys["Capture"];
            if (string.IsNullOrWhiteSpace(shortcut)) return strings["CaptureShortcutDisabled"];
            int? error = hotkeys?.ErrorFor("Capture");
            if (error == 1409) return string.Format(strings["CaptureShortcutInUse"], shortcut);
            if (error.HasValue) return string.Format(strings["CaptureShortcutError"], shortcut, error.Value);
            return showRegistered && hotkeys != null ? string.Format(strings["CaptureShortcutReady"], shortcut) : "";
        }

        private void OpenSettings()
        {
            var dialog = Dialog("Options", 510, 590);
            var layout = new DockPanel { Margin = new Thickness(15) };
            var foot = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            DockPanel.SetDock(foot, Dock.Bottom); layout.Children.Add(foot);
            var body = new StackPanel();
            layout.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            int selectedProxy = !string.IsNullOrWhiteSpace(settings.ProxyPacUrl) ? 2 :
                !string.IsNullOrWhiteSpace(settings.ProxyServer) ? 1 : 0;
            var proxyMode = Combo(body, "ProxyMode", new[] { "WebSystemProxy", "WebManualProxy", "WebPacProxy" }, selectedProxy);
            var fixedFields = new StackPanel();
            var proxy = Field(fixedFields, "ProxyServer", settings.ProxyServer ?? "");
            proxy.MaxLength = 280;
            body.Children.Add(fixedFields);
            var pacFields = new StackPanel();
            var pac = Field(pacFields, "ProxyPac", settings.ProxyPacUrl ?? "");
            body.Children.Add(pacFields);
            var proxyHelp = Label(strings["ProxyHelp"], muted);
            proxyHelp.Margin = new Thickness(0, 3, 0, 8);
            body.Children.Add(proxyHelp);
            void UpdateProxyFields()
            {
                fixedFields.Visibility = proxyMode.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
                pacFields.Visibility = proxyMode.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
                proxyHelp.Text = strings[proxyMode.SelectedIndex == 1 ? "ProxyFixedHelp" :
                    proxyMode.SelectedIndex == 2 ? "ProxyPacHelp" : "ProxyHelp"];
            }
            proxyMode.SelectionChanged += (sender, args) => UpdateProxyFields();
            UpdateProxyFields();
            var autoSelect = Check(body, "AutoSelect", settings.AutoSelect);
            var clipboard = Check(body, "AutoClipboard", settings.ClipboardOnDrag);
            var backgroundPrompt = PromptField(body);
            var keepTray = Check(body, "KeepTray", settings.Tray);
            var startWithWindows = Check(body, "Startup", Startup.Enabled);
            var ratio = Field(body, "Ratio", Math.Round(docking.Ratio * 100).ToString());
            var delay = Field(body, "Debounce", settings.Debounce.ToString());
            var distance = Field(body, "DragDistance", settings.DragDistance.ToString());
            var language = Combo(body, "Language", new[] { "System", "English", "Chinese" }, settings.Language == "en" ? 1 : settings.Language == "zh-CN" ? 2 : 0);
            var theme = Combo(body, "Theme", new[] { "MatchReader", "Light", "Dark" }, settings.Theme == "light" ? 1 : settings.Theme == "dark" ? 2 : 0);
            var hotkeyInputs = Settings.Actions.ToDictionary(action => action, action => Field(body, action, settings.Hotkeys[action]));
            body.Children.Add(Label(CaptureShortcutStatus(showRegistered: true), muted));
            var promptInputs = new[] { "Translate", "Explain", "Terms" }.ToDictionary(action => action, action =>
                Field(body, "Settings" + action, settings.Prompts.TryGetValue(action, out string prompt) && prompt != "" ? prompt : strings["Prompt" + action]));
            var errorMessage = Label("", accent);
            foot.Children.Add(Button("Save", () =>
            {
                if (!int.TryParse(ratio.Text, out int percent) || percent < 20 || percent > 65 ||
                    !int.TryParse(delay.Text, out int ms) || ms < 80 || ms > 1000 ||
                    !int.TryParse(distance.Text, out int px) || px < 5 || px > 80)
                { errorMessage.Text = strings["InvalidNumbers"]; return; }
                if (!BrowserProxy.TryNormalize(proxyMode.SelectedIndex == 1 ? proxy.Text : null, out string proxyServer) ||
                    (proxyMode.SelectedIndex == 1 && proxyServer == null))
                { errorMessage.Text = strings["ProxyInvalid"]; proxy.Focus(); return; }
                if (!BrowserProxy.TryNormalizePac(proxyMode.SelectedIndex == 2 ? pac.Text : null, out string pacUrl) ||
                    (proxyMode.SelectedIndex == 2 && pacUrl == null))
                { errorMessage.Text = strings["ProxyPacInvalid"]; pac.Focus(); return; }
                var used = new HashSet<uint>();
                foreach (var input in hotkeyInputs.Values)
                {
                    string value = input.Text.Trim();
                    if (value != "" && (!Hotkeys.TryParse(value, out uint mods, out uint key) || !used.Add(mods * 256 + key)))
                    { errorMessage.Text = strings["InvalidHotkey"]; return; }
                }
                settings.AutoSelect = autoSelect.IsChecked == true;
                settings.ClipboardOnDrag = clipboard.IsChecked == true;
                bool proxyChanged = !string.Equals(settings.ProxyServer, proxyServer, StringComparison.Ordinal) ||
                    !string.Equals(settings.ProxyPacUrl, pacUrl, StringComparison.Ordinal);
                settings.ProxyServer = proxyServer;
                settings.ProxyPacUrl = pacUrl;
                SavePrompt(backgroundPrompt.Text);
                settings.Tray = keepTray.IsChecked == true;
                settings.Debounce = ms;
                settings.DragDistance = px;
                settings.Ratio = percent / 100d;
                settings.Language = new[] { "system", "en", "zh-CN" }[language.SelectedIndex];
                settings.Theme = new[] { "reader", "light", "dark" }[theme.SelectedIndex];
                foreach (var field in hotkeyInputs) settings.Hotkeys[field.Key] = field.Value.Text.Trim();
                foreach (var field in promptInputs)
                    settings.Prompts[field.Key] = field.Value.Text == strings["Prompt" + field.Key] ? "" : field.Value.Text;
                strings = new Strings(settings.Language);
                docking.Ratio = settings.Ratio;
                docking.Schedule();
                ShowStatus(proxyChanged ? "ProxySaved" : "Saved");
                BuildUi();
                BuildTray();
                ConfigureHotkeys();
                UpdateCaptureScope();
                _ = RefreshReaderTheme();
                SaveSettings();
                try
                {
                    bool requested = startWithWindows.IsChecked == true;
                    if (requested != Startup.Enabled) Startup.Set(requested);
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                    error is System.Security.SecurityException) { ShowStatus("StartupFailed"); }
                dialog.Close();
            }, true));
            foot.Children.Add(Button("Toggle", () => { dialog.Close(); ToggleSidebar(); }));
            foot.Children.Add(Button("About", ShowAbout));
            foot.Children.Add(Button("Cancel", dialog.Close));
            foot.Children.Add(errorMessage);
            dialog.Content = layout;
            dialog.ShowDialog();
        }

        private void ShowAbout()
        {
            string version = typeof(MainWindow).Assembly.GetName().Version.ToString(3);
            string tagline = new Strings("en")["Tagline"];
            if (strings["Tagline"] != tagline) tagline += "\n" + strings["Tagline"];
            MessageBox.Show(DialogOwner, strings["App"] + " v" + version + "\n\n" + tagline + "\n\n" +
                strings["AboutBody"] + "\n\n" + strings[diagnostic], strings["About"] + " AnyMargin", MessageBoxButton.OK);
        }

        private Window DialogOwner => workspaceHeader?.IsVisible == true ? workspaceHeader : this;

        private Window Dialog(string key, double width, double height) =>
            new Window { Title = strings[key], Width = width, Height = height, MinWidth = 310, MinHeight = 220,
                Owner = DialogOwner, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
                FontFamily = FontFamily, FontSize = FontSize, Background = surface, Foreground = foreground };

        private CheckBox Check(Panel panel, string key, bool value)
        {
            var control = new CheckBox { Content = strings[key], Foreground = foreground, IsChecked = value, Margin = new Thickness(0, 4, 0, 5) };
            panel.Children.Add(control);
            return control;
        }

        private TextBox Field(Panel panel, string key, string value)
        {
            var label = Label(strings[key], muted);
            label.Margin = new Thickness(0, 6, 0, 2);
            panel.Children.Add(label);
            var field = new TextBox { Text = value, Foreground = foreground, CaretBrush = foreground, Background = raised,
                BorderBrush = border, MinHeight = 26, Padding = new Thickness(5, 2, 5, 2), MaxLength = 4000 };
            System.Windows.Automation.AutomationProperties.SetLabeledBy(field, label);
            panel.Children.Add(field);
            return field;
        }

        private ComboBox Combo(Panel panel, string key, string[] keys, int selected)
        {
            var label = Label(strings[key], muted);
            label.Margin = new Thickness(0, 6, 0, 2);
            panel.Children.Add(label);
            var combo = new ComboBox { ItemsSource = keys.Select(item => strings[item]).ToArray(), SelectedIndex = selected, MinHeight = 26 };
            System.Windows.Automation.AutomationProperties.SetLabeledBy(combo, label);
            panel.Children.Add(combo);
            return combo;
        }

        private Button Button(string key, Action callback, bool primary = false)
        {
            var background = primary ? BrushFrom(displayedDark ? "#2D4540" : "#E2F1EA") : raised;
            var frame = new FrameworkElementFactory(typeof(Border));
            frame.Name = "Frame";
            frame.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            frame.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            frame.SetValue(Border.BorderBrushProperty, border);
            frame.SetValue(Border.BackgroundProperty, background);
            frame.SetValue(Border.PaddingProperty, new Thickness(8, 4, 8, 4));
            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(ContentPresenter.HorizontalAlignmentProperty,
                new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
            content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            frame.AppendChild(content);
            var template = new ControlTemplate(typeof(Button)) { VisualTree = frame };
            foreach (var property in new[] { UIElement.IsMouseOverProperty, UIElement.IsKeyboardFocusedProperty })
            {
                var active = new Trigger { Property = property, Value = true };
                active.Setters.Add(new Setter(Border.BorderBrushProperty, accent, "Frame"));
                template.Triggers.Add(active);
            }
            var button = new Button { Content = strings[key], Foreground = primary ? accent : foreground, Template = template,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 2), MinHeight = 27, FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal };
            button.Click += (sender, args) => callback();
            return button;
        }

        private static TextBlock Label(string value, Brush color) =>
            new TextBlock { Text = value, Foreground = color, TextWrapping = TextWrapping.Wrap };

        private static Brush BrushFrom(string color) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));

        private bool DarkTheme => settings.Theme == "dark" || (settings.Theme == "reader" && (readerDark ?? SystemDark()));

        private async Task RefreshReaderTheme()
        {
            themeWatcher.Stop();
            ReaderWindow reader = docking?.Reader;
            if (closing || settings.Theme != "reader" || reader?.IsForeground != true) return;
            if (samplingTheme) { themeWatcher.Start(); return; }
            samplingTheme = true;
            try
            {
                bool? sampled = await Task.Run(() => ReaderTheme.Sample(reader));
                if (closing || settings.Theme != "reader" || !ReferenceEquals(reader, docking.Reader) || !reader.IsForeground) return;
                if (sampled.HasValue) readerDark = sampled;
                if (displayedDark != DarkTheme) BuildUi();
            }
            finally
            {
                samplingTheme = false;
                if (!closing && settings.Theme == "reader" && docking.Reader?.IsForeground == true) themeWatcher.Start();
            }
        }

        private void ApplyNativeTheme()
        {
            if (hwnd == IntPtr.Zero) return;
            int dark = DarkTheme ? 1 : 0;
            Native.DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
            Native.SquareCorners(hwnd);
        }

        private static bool SystemDark()
        {
            try { return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is int value && value == 0; }
            catch (Exception error) when (error is UnauthorizedAccessException || error is System.Security.SecurityException) { return false; }
        }

        private void ShowStatus(string key)
        {
            diagnostic = key;
            if (status == null) return;
            // Reuse one line for feedback instead of stacking the upload hint and the latest outcome.
            status.Text = strings[key == "Ready" || key == "Bound" ? "AttachNotice" : key];
        }

        internal Task<bool> RunWebSmoke() => chat.RunOfflineSmoke();
        internal Task<bool> LoadOfflineComposerFixture() => chat.LoadOfflineComposerFixture();
        internal Task<bool> OfflineComposerHasDraft(string text) => chat.OfflineComposerHasDraft(text);
        internal string CaptureDiagnostic => diagnostic;
        internal Task<ChatState> ProbeOfficialLogin() => chat.ProbeOfficialLogin();
        private void SchedulePositionSave() { if (docking != null && !closing) { savePosition.Stop(); savePosition.Start(); } }

        private void SavePosition()
        {
            if (WindowState == WindowState.Normal && Native.IsWindowVisible(hwnd) && Native.GetWindowRect(hwnd, out var bounds))
                settings.Window = new[] { bounds.Left, bounds.Top, bounds.Width, bounds.Height };
            if (docking != null) settings.Ratio = docking.Ratio;
            SaveSettings();
        }

        private void SaveSettings()
        {
            try { store.Save(settings); }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { ShowStatus("SaveFailed"); }
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (e.Cancel) return;
            if (settings.Tray && !closing)
            {
                e.Cancel = true;
                if (!docking.Collapsed) docking.Toggle();
                return;
            }
            closing = true;
            debounce.Stop();
            savePosition.Stop();
            themeWatcher.Stop();
            SavePosition();
            SystemEvents.DisplaySettingsChanged -= DisplayChanged;
            hotkeys?.Dispose();
            gesture?.Dispose();
            selection?.Dispose();
            docking?.Dispose();
            splitGuide?.Dispose();
            foreach (var edge in resizeEdges) edge.Close();
            workspaceHeader?.Close();
            chat.Dispose();
            tray?.Dispose();
        }
    }
}

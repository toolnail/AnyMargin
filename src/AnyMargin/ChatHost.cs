using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace AnyMargin
{
    internal enum ChatState { AwaitingSignIn, Loading, Ready, NetworkError, RuntimeError }
    internal enum ChatInsertResult { Inserted, Uncertain, Unavailable, PageChanged }

    internal sealed class ChatHost : IDisposable
    {
        internal const string Address = "https://chatgpt.com/";
        internal const string LoginAddress = "https://chatgpt.com/auth/login";
        private readonly Dictionary<ChatProvider, ChatSession> sessions = new Dictionary<ChatProvider, ChatSession>();
        private readonly Grid surface = new Grid();
        private readonly string profile;
        private readonly string proxyServer;
        private readonly string proxyPacUrl;
        private Task<CoreWebView2Environment> environment;
        private ChatSession active;
        private int providerRevision;
        private bool darkTheme;
        private bool disposed;

        internal ChatProvider Provider => active.Provider;
        internal ChatState State => active.State;
        internal string Origin => active.Origin;
        internal string LastInsertionDiagnostic => active.LastInsertionDiagnostic;
        internal string NetworkMessage => active.NetworkMessage;
        internal string NetworkDetail => active.NetworkDetail;
        internal bool HasNetworkLogin => active.HasNetworkLogin;
        internal bool WaitingForExternalLogin => active.WaitingForExternalLogin;
        internal string ProxyMode => !string.IsNullOrWhiteSpace(proxyPacUrl) ? "WebPacProxy" :
            !string.IsNullOrWhiteSpace(proxyServer) ? "WebManualProxy" : "WebSystemProxy";
        internal FrameworkElement Surface => surface;
        internal event Action Changed;

        internal ChatHost(string profileDirectory, string proxyServer = null, string proxyPacUrl = null)
        {
            profile = profileDirectory;
            this.proxyServer = proxyServer;
            this.proxyPacUrl = proxyPacUrl;
            SelectProvider(ChatProvider.Default);
        }

        internal void SelectProvider(ChatProvider provider)
        {
            if (disposed || provider == null || provider == active?.Provider) return;
            providerRevision++;
            active?.SetActive(false);
            if (!sessions.TryGetValue(provider, out var session))
            {
                session = new ChatSession(provider, profile, EnsureEnvironment);
                sessions.Add(provider, session);
                surface.Children.Add(session.Surface);
                session.SetDarkTheme(darkTheme);
                session.Changed += () => { if (active == session) Changed?.Invoke(); };
            }
            active = session;
            active.SetActive(true);
            Changed?.Invoke();
        }

        private Task<CoreWebView2Environment> EnsureEnvironment()
        {
            if (environment == null || environment.IsFaulted || environment.IsCanceled)
                environment = CoreWebView2Environment.CreateAsync(null, profile, BrowserProxy.CreateOptions(proxyServer, proxyPacUrl));
            return environment;
        }

        internal void SetDarkTheme(bool dark)
        {
            darkTheme = dark;
            foreach (var session in sessions.Values) session.SetDarkTheme(dark);
        }

        internal Task OpenProvider() => active.Navigate(active.Provider.Address);
        internal Task Reload() => active.Reload();
        internal Task OpenNetworkLogin(Window owner, Strings strings) => active.OpenNetworkLogin(owner, strings);
        internal Task FinishNetworkLogin() => active.FinishNetworkLogin();
        internal void ObserveWorkspaceForeground(bool foreground) => active.ObserveWorkspaceForeground(foreground);
        internal Task<ChatState> ProbeOfficialLogin() => active.ProbeOfficialLogin();
        internal Task<bool> LoadOfflineComposerFixture() => active.LoadOfflineComposerFixture();
        internal async Task<bool> RunOfflineSmoke()
        {
            SelectProvider(ChatProvider.ChatGPT);
            if (!await active.RunOfflineSmoke()) return false;
            var originalTarget = CurrentTarget();
            if (!originalTarget()) return false;
            const string text = "Provider-specific PDF draft 文本.";
            foreach (var provider in ChatProvider.All)
            {
                if (provider == ChatProvider.ChatGPT) continue;
                SelectProvider(provider);
                if (State != ChatState.AwaitingSignIn || !await active.LoadOfflineComposerFixture() ||
                    !active.UsesProviderProfile() || !await AppendToComposer(text) || !await OfflineComposerHasDraft(text) ||
                    !await active.VerifyOfflineAttachment())
                {
                    Console.Error.WriteLine($"WebView2 smoke: {provider.Name} composer or browser profile failed.");
                    return false;
                }
            }
            SelectProvider(ChatProvider.ChatGPT);
            bool restored = !originalTarget() && State == ChatState.Ready && await OfflineComposerHasDraft("Structured editor draft.");
            if (!restored) Console.Error.WriteLine("WebView2 smoke: the original provider's draft was not restored after switching.");
            return restored;
        }
        internal Task<bool> OfflineComposerHasDraft(string expectedAppend) => active.OfflineComposerHasDraft(expectedAppend);
        internal static bool AllowedNavigation(string value) => ChatProvider.ChatGPT.AllowsNavigation(value);

        internal async Task<bool> AppendToComposer(string text) => await InsertIntoComposer(text) == ChatInsertResult.Inserted;

        // Capture this before any asynchronous selection, document preparation or file handoff.
        // Leaving and returning to a conversation invalidates it even if the final URL is identical.
        internal Func<bool> CurrentTarget()
        {
            int revision = providerRevision;
            var samePage = active.CurrentTarget();
            return () => !disposed && revision == providerRevision && samePage();
        }

        internal Task<ChatInsertResult> InsertIntoComposer(string text)
        {
            int revision = providerRevision;
            return active.InsertIntoComposer(text, () => !disposed && revision == providerRevision);
        }

        internal Task<bool> AttachDocument(string path)
        {
            int revision = providerRevision;
            return active.AttachDocument(path, () => !disposed && revision == providerRevision);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (var session in sessions.Values) session.Dispose();
            surface.Children.Clear();
        }
    }

    internal sealed class ChatSession : IDisposable
    {
        private const string FixtureFile = "anymargin-composer-fixture.html";
        private const string FixtureTitle = "AnyMargin WebView2 smoke";
        private readonly string profile;
        private readonly WebView2 view;
        private readonly Func<Task<CoreWebView2Environment>> ensureEnvironment;
        private Task<CoreWebView2Environment> initialization;
        private Task diagnosticSetup = Task.CompletedTask;
        private readonly DispatcherTimer openingDeadline;
        private TaskCompletionSource<bool> openingEnded;
        private string destination;
        private bool disposed;
        private bool active;
        private bool testPage;
        private ulong navigationId;
        private ulong? blockedNavigation;
        private ulong? trustedContentId, readyContentId, abandonedNavigation;
        private bool pageRequested, waitingForRetry;
        private int navigationRevision;
        private bool navigating;
        private readonly WebNavigationError navigationError = new WebNavigationError();
        private TaskCompletionSource<bool> composerCommit;
        private bool darkTheme;
        private Window loginWindow;
        private Uri networkLoginTarget;
        private readonly ExternalLoginHandoff externalLogin = new ExternalLoginHandoff();

        internal ChatProvider Provider { get; }
        internal ChatState State { get; private set; } = ChatState.AwaitingSignIn;
        internal string Origin { get; private set; }
        internal string LastInsertionDiagnostic { get; private set; } = "ComposerUnavailable";
        internal string NetworkMessage { get; private set; }
        internal string NetworkDetail { get; private set; }
        internal bool HasNetworkLogin => State == ChatState.NetworkError && networkLoginTarget != null;
        internal bool WaitingForExternalLogin => State == ChatState.NetworkError && externalLogin.Waiting;
        internal FrameworkElement Surface => view;
        internal event Action Changed;

        internal ChatSession(ChatProvider provider, string profileDirectory, Func<Task<CoreWebView2Environment>> ensureEnvironment,
            TimeSpan? openingTimeout = null)
        {
            Provider = provider;
            destination = provider.Address;
            Origin = provider.Host;
            profile = profileDirectory;
            this.ensureEnvironment = ensureEnvironment;
            view = new WebView2 { Visibility = Visibility.Hidden };
            openingDeadline = new DispatcherTimer(DispatcherPriority.Normal, view.Dispatcher)
                { Interval = openingTimeout ?? TimeSpan.FromSeconds(25) };
            openingDeadline.Tick += (sender, args) => OpeningTimedOut();
            System.Windows.Automation.AutomationProperties.SetName(view, provider.Name);
        }

        internal void SetActive(bool selected)
        {
            active = selected;
            UpdateVisibility();
            if (!selected) loginWindow?.Close();
        }

        internal async Task Navigate(string address)
        {
            if (disposed || (address != Provider.Address && address != Provider.LoginAddress)) return;
            if (composerCommit != null) await composerCommit.Task;
            if (disposed || !active) return;
            if (navigating) abandonedNavigation = navigationId;
            navigating = false;
            openingEnded?.TrySetResult(true);
            var finished = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            openingEnded = finished;
            navigationRevision++;
            int revision = navigationRevision;
            destination = address;
            NetworkMessage = null;
            NetworkDetail = null;
            networkLoginTarget = null;
            externalLogin.Clear();
            blockedNavigation = null;
            trustedContentId = readyContentId = null;
            pageRequested = waitingForRetry = false;
            navigationError.Clear();
            SetState(ChatState.Loading);
            try
            {
                var startup = EnsureBrowser();
                if (await Task.WhenAny(startup, finished.Task) != startup || disposed || revision != navigationRevision) return;
                await startup;
                await TryEnableNavigationDiagnostics(revision);
                if (!disposed && revision == navigationRevision)
                {
                    pageRequested = true;
                    view.CoreWebView2.Navigate(address);
                }
            }
            catch (Exception error) when (WebViewFailure(error))
            {
                if (!disposed && revision == navigationRevision)
                {
                    _ = navigationError.SetEnabled(false);
                    NetworkDetail = "0x" + error.HResult.ToString("X8");
                    SetState(ChatState.RuntimeError);
                }
            }
        }

        internal Task Reload() => Navigate(destination);

        private async Task TryEnableNavigationDiagnostics(int revision)
        {
            // Diagnostics are useful for network failures but must not block a page request.
            var budget = Task.Delay(250);
            if (await Task.WhenAny(diagnosticSetup, budget) != diagnosticSetup ||
                disposed || revision != navigationRevision) return;
            await Task.WhenAny(navigationError.SetEnabled(true), budget);
        }

        private void OpeningTimedOut()
        {
            openingDeadline.Stop();
            if (disposed || State != ChatState.Loading) return;
            navigationRevision++;
            waitingForRetry = true;
            if (pageRequested && navigating) abandonedNavigation = navigationId;
            navigating = false;
            _ = navigationError.SetEnabled(false);
            NetworkDetail = "Timeout";
            NetworkMessage = pageRequested ? "WebOpeningTimeout" : "WebStartupTimeout";
            SetState(pageRequested ? ChatState.NetworkError : ChatState.RuntimeError);
            try { if (pageRequested) view.CoreWebView2?.Stop(); }
            catch (Exception error) when (WebViewFailure(error)) { }
        }

        internal Task FinishNetworkLogin() => active && !disposed && WaitingForExternalLogin ? Reload() : Task.CompletedTask;

        internal void ObserveWorkspaceForeground(bool foreground)
        {
            if (!active || disposed || !WaitingForExternalLogin || !externalLogin.Observe(foreground)) return;
            // Let the workspace finish activation before starting another browser navigation.
            view.Dispatcher.BeginInvoke(new Action(async () => await FinishNetworkLogin()));
        }

        internal bool LaunchExternalNetworkLogin(Action<Uri> launch)
        {
            if (!active || disposed || !HasNetworkLogin || WaitingForExternalLogin ||
                networkLoginTarget.Scheme != Uri.UriSchemeHttp) return false;
            var target = networkLoginTarget;
            externalLogin.Begin();
            try
            {
                launch(target);
                if (!disposed && networkLoginTarget == target) Changed?.Invoke();
                return true;
            }
            catch (Exception error) when (WebViewFailure(error))
            {
                externalLogin.Clear();
                if (!disposed) ShowNetworkLoginFailure();
                return false;
            }
        }

        internal async Task OpenNetworkLogin(Window owner, Strings strings)
        {
            if (!active || disposed || !HasNetworkLogin || loginWindow != null || WaitingForExternalLogin) return;
            var target = networkLoginTarget;
            if (owner == null || !owner.IsVisible) owner = Window.GetWindow(view);
            if (owner == null || !owner.IsVisible) return;
            try
            {
                if (MessageBox.Show(owner, string.Format(strings[target.Scheme == Uri.UriSchemeHttps ?
                    "NetworkLoginConfirm" : "NetworkLoginHttpConfirm"], NetworkLoginTarget.Origin(target)),
                    strings["NetworkLogin"], MessageBoxButton.OKCancel, MessageBoxImage.Warning,
                    MessageBoxResult.Cancel) != MessageBoxResult.OK) return;
            }
            catch (Exception error) when (WebViewFailure(error))
            {
                if (!disposed) ShowNetworkLoginFailure();
                return;
            }
            if (!active || disposed || networkLoginTarget != target) return;

            if (target.Scheme == Uri.UriSchemeHttp)
            {
                LaunchExternalNetworkLogin(address => Process.Start(new ProcessStartInfo(address.AbsoluteUri)
                    { UseShellExecute = true })?.Dispose());
                return;
            }

            NetworkLoginWindow popup = null;
            try
            {
                popup = new NetworkLoginWindow(owner, Provider, strings, target);
                loginWindow = popup;
                popup.Closed += (sender, args) => { if (loginWindow == popup) loginWindow = null; };
                popup.Finished += async () => { if (active && !disposed) await Reload(); };
                popup.Show();
                var environment = await ensureEnvironment();
                if (disposed || !active || loginWindow != popup) return;
                await popup.Start(target, viewToInitialize => InitializeView(viewToInitialize, environment));
            }
            catch (Exception error) when (WebViewFailure(error))
            {
                if (popup != null && loginWindow == popup) popup.Close();
                if (!disposed && active && networkLoginTarget == target)
                {
                    ShowNetworkLoginFailure();
                }
            }
        }

        private void ShowNetworkLoginFailure()
        {
            NetworkMessage = "NetworkLoginFailed";
            Changed?.Invoke();
        }

        internal void SetDarkTheme(bool dark)
        {
            darkTheme = dark;
            view.DefaultBackgroundColor = dark ? System.Drawing.Color.FromArgb(25, 29, 30) : System.Drawing.Color.White;
            var browser = view.CoreWebView2;
            if (browser != null) ApplyColorScheme(browser);
        }

        internal Func<bool> CurrentTarget()
        {
            if (!TryGetComposer(out var browser, out var page)) return () => false;
            int revision = navigationRevision;
            return () => navigationRevision == revision && TryGetComposer(out var current, out var source)
                && current == browser && source == page;
        }

        private ChatInsertResult Unavailable(string diagnostic)
        {
            LastInsertionDiagnostic = diagnostic;
            return ChatInsertResult.Unavailable;
        }

        internal async Task<ChatInsertResult> InsertIntoComposer(string text, Func<bool> isCurrentSession)
        {
            LastInsertionDiagnostic = "ComposerUnavailable";
            if (string.IsNullOrWhiteSpace(text) || composerCommit != null) return ChatInsertResult.Unavailable;
            if (!TryGetComposer(out var browser, out var source)) return Unavailable("ComposerNotReady");
            string operation = "__anyMarginEditor" + Guid.NewGuid().ToString("N");
            string input = text.Replace("\r\n", "\n").Replace('\r', '\n');
            int revision = navigationRevision;
            bool IsCurrent() => isCurrentSession() && navigationRevision == revision &&
                TryGetComposer(out var current, out var page) && current == browser && page == source;

            var commit = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            composerCommit = commit;
            bool dispatched = false;
            try
            {
                // The reader was foreground for Ctrl+C. Transfer keyboard focus to WebView2
                // before placing the DOM caret so controlled editors can finish focus rendering.
                if (!IsCurrent()) return ChatInsertResult.PageChanged;
                if (view.IsVisible)
                {
                    Window.GetWindow(view)?.Activate();
                    view.Focus();
                }
                string StateScript(string action) => ChatComposer.NativeStateScript(Provider, source, operation, action);
                var prepare = ChatComposer.PrepareNativeScript(Provider, source, input, operation);
                for (int attempt = 0; ; attempt++)
                {
                    if (attempt > 0) await Task.Delay(90 * attempt);
                    if (!IsCurrent()) return ChatInsertResult.PageChanged;
                    string prepared = await browser.ExecuteScriptAsync(prepare);
                    if (!IsCurrent() || prepared == "\"page_changed\"") return ChatInsertResult.PageChanged;
                    if (prepared == "\"ready\"" || prepared == "\"ready_with_draft\"")
                    {
                        string focused = await browser.ExecuteScriptAsync(StateScript("ready"));
                        if (!IsCurrent() || focused == "\"page_changed\"") return ChatInsertResult.PageChanged;
                        if (focused == "\"ready\"")
                        {
                            if (prepared == "\"ready_with_draft\"") input = "\n\n" + input;
                            break;
                        }
                        await browser.ExecuteScriptAsync(StateScript("cleanup"));
                        prepared = focused;
                    }
                    if (prepared == "\"rejected\"") return Unavailable("ComposerRejected");
                    if (prepared != "\"missing\"" && prepared != "\"focus\"") return Unavailable("ComposerScriptFailed");
                    // Retry only the preflight while the page is laying out. No text has been dispatched.
                    if (attempt == 3) return Unavailable(prepared == "\"missing\"" ? "ComposerNotFound" : "ComposerFocusFailed");
                }

                dispatched = true;
                try { await browser.CallDevToolsProtocolMethodAsync("Input.insertText", ChatComposer.NativeTextParameters(input)); }
                catch (Exception error) when (WebViewFailure(error))
                {
                    // A failed browser call may already have edited the draft. Verify before any fallback.
                }
                for (int pass = 0; pass < 2; pass++)
                {
                    bool alwaysUnchanged = true;
                    for (int attempt = 0; attempt < 4; attempt++)
                    {
                        // Let controlled editors commit or reject their render before reporting success.
                        await Task.Delay(attempt == 0 ? 75 : 65);
                        if (!IsCurrent()) return ChatInsertResult.Uncertain;
                        string result = await browser.ExecuteScriptAsync(StateScript("verify"));
                        if (!IsCurrent()) return ChatInsertResult.Uncertain;
                        if (result == "\"inserted\"") return ChatInsertResult.Inserted;
                        alwaysUnchanged &= result == "\"unchanged\"";
                    }
                    if (!alwaysUnchanged || !IsCurrent()) return ChatInsertResult.Uncertain;
                    if (pass == 0)
                    {
                        // The page atomically rechecks focus, the caret and the original draft.
                        string pasted = await browser.ExecuteScriptAsync(StateScript("paste"));
                        if (!IsCurrent() || (pasted != "\"inserted\"" && pasted != "\"unchanged\"" && pasted != "\"uncertain\""))
                            return ChatInsertResult.Uncertain;
                    }
                }
                return Unavailable("ComposerRejected");
            }
            catch (Exception error) when (WebViewFailure(error))
            {
                return dispatched ? ChatInsertResult.Uncertain : Unavailable("ComposerScriptFailed");
            }
            finally
            {
                composerCommit = null;
                commit.TrySetResult(true);
                if (!disposed)
                {
                    try { await browser.ExecuteScriptAsync(ChatComposer.NativeStateScript(Provider, source, operation, "cleanup")); }
                    catch (Exception error) when (WebViewFailure(error)) { }
                }
            }
        }

        internal async Task<bool> AttachDocument(string path, Func<bool> isCurrentSession)
        {
            if (!TryGetComposer(out var browser, out var source)) return false;
            int revision = navigationRevision;
            try
            {
                return await ChatAttachment.Attach(browser, path, () => isCurrentSession() && navigationRevision == revision &&
                    TryGetComposer(out var current, out var page) && current == browser && page == source);
            }
            catch (Exception error) when (WebViewFailure(error)) { return false; }
        }

        private bool TryGetComposer(out CoreWebView2 browser, out string source)
        {
            browser = null;
            source = null;
            if (disposed || !active || (navigating && readyContentId != navigationId) ||
                loginWindow != null || State != ChatState.Ready) return false;
            try
            {
                browser = view.CoreWebView2;
                source = browser?.Source;
                return Provider.IsOfficialPage(source);
            }
            catch (Exception error) when (WebViewFailure(error)) { return false; }
        }

        private void ApplyColorScheme(CoreWebView2 browser)
        {
            try
            {
                browser.Profile.PreferredColorScheme = darkTheme
                    ? CoreWebView2PreferredColorScheme.Dark : CoreWebView2PreferredColorScheme.Light;
            }
            catch (Exception error) when (WebViewFailure(error)) { }
        }

        internal async Task<ChatState> ProbeOfficialLogin()
        {
            await Navigate(Provider.Address);
            for (int tick = 0; tick < 60 && State == ChatState.Loading; tick++) await Task.Delay(200);
            return State;
        }

        private Task<CoreWebView2Environment> EnsureBrowser()
        {
            if (initialization == null || initialization.IsFaulted || initialization.IsCanceled)
                initialization = Initialize();
            return initialization;
        }

        private async Task<CoreWebView2Environment> Initialize()
        {
            var environment = await ensureEnvironment();
            if (disposed) throw new ObjectDisposedException(nameof(ChatHost));
            await InitializeView(view, environment);
            if (disposed) throw new ObjectDisposedException(nameof(ChatHost));
            var browser = view.CoreWebView2;
            ConfigureSettings(browser);
            ApplyColorScheme(browser);
            browser.NavigationStarting += OnNavigationStarting;
            browser.NavigationCompleted += OnNavigationCompleted;
            browser.ContentLoading += OnContentLoading;
            browser.DOMContentLoaded += OnDomContentLoaded;
            browser.NewWindowRequested += (sender, args) => OpenLoginPopup(environment, args);
            browser.SourceChanged += (sender, args) =>
            {
                if (disposed) return;
                if (!args.IsNewDocument) navigationRevision++;
                if (Uri.TryCreate(browser.Source, UriKind.Absolute, out var address) && address.Scheme == Uri.UriSchemeHttps)
                {
                    Origin = address.IdnHost;
                    Changed?.Invoke();
                }
            };
            browser.ProcessFailed += (sender, args) =>
            {
                if (!disposed)
                {
                    NetworkDetail = args.ProcessFailedKind.ToString();
                    SetState(ChatState.RuntimeError);
                }
            };
            diagnosticSetup = ListenForNetworkErrors(browser);
            return environment;
        }

        private async Task ListenForNetworkErrors(CoreWebView2 browser)
        {
            try
            {
                await navigationError.Listen(browser, () => !disposed && (navigating || State == ChatState.Loading ||
                    (State == ChatState.NetworkError && NetworkDetail == "Unknown")), code =>
                {
                    if (State != ChatState.NetworkError || NetworkDetail != "Unknown") return;
                    NetworkDetail = code;
                    Changed?.Invoke();
                });
            }
            catch (Exception error) when (WebViewFailure(error)) { }
        }

        private Task InitializeView(WebView2 browserView, CoreWebView2Environment environment)
        {
            // ChatGPT keeps the historical default profile. Other providers use independent
            // browser storage in the same runtime, including separate Google login cookies.
            if (Provider.ProfileName == null) return browserView.EnsureCoreWebView2Async(environment);
            var options = environment.CreateCoreWebView2ControllerOptions();
            options.ProfileName = Provider.ProfileName;
            return browserView.EnsureCoreWebView2Async(environment, options);
        }

        private static void ConfigureSettings(CoreWebView2 browser)
        {
            browser.Settings.AreHostObjectsAllowed = false;
            browser.Settings.IsWebMessageEnabled = false;
            browser.Settings.AreDevToolsEnabled = false;
        }

        private async void OpenLoginPopup(CoreWebView2Environment environment, CoreWebView2NewWindowRequestedEventArgs args)
        {
            try { await ShowProviderLoginPopup(environment, args); }
            catch (Exception error) when (WebViewFailure(error))
            {
                if (!disposed && active) ShowNetworkLoginFailure();
            }
        }

        private async Task ShowProviderLoginPopup(CoreWebView2Environment environment, CoreWebView2NewWindowRequestedEventArgs args)
        {
            args.Handled = true;
            if (!active || disposed || loginWindow != null || !args.IsUserInitiated ||
                !Provider.AllowsNavigation(args.OriginalSourceFrameInfo?.Source)) return;
            if (!Provider.AllowsNavigation(args.Uri))
            {
                if (NetworkLoginTarget.Parse(args.Uri) != null) ReportBlockedRedirect(args.Uri);
                return;
            }

            // A host-owned window can limit later redirects too, while preserving OAuth's opener connection.
            using (var deferral = args.GetDeferral())
            {
                var popupView = new WebView2();
                var popup = new Window
                {
                    Title = Provider.Name + " · " + Provider.Host, Width = 520, Height = 650, Content = popupView,
                    Owner = Window.GetWindow(view), WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false
                };
                loginWindow = popup;
                popup.Closed += (sender, closed) => { if (loginWindow == popup) loginWindow = null; popupView.Dispose(); };
                try
                {
                    popup.Show();
                    await InitializeView(popupView, environment);
                    if (disposed || !active || loginWindow != popup) return;
                    var browser = popupView.CoreWebView2;
                    ConfigureSettings(browser);
                    browser.NavigationStarting += (sender, starting) =>
                    {
                        if (Provider.AllowsNavigation(starting.Uri)) return;
                        starting.Cancel = true;
                        string target = starting.Uri;
                        if (starting.IsRedirected)
                            popup.Dispatcher.BeginInvoke(new Action(() =>
                            {
                                if (loginWindow != popup || disposed || !active) return;
                                popup.Close();
                                ReportBlockedRedirect(target);
                            }));
                    };
                    browser.NewWindowRequested += (sender, requested) => requested.Handled = true;
                    browser.WindowCloseRequested += (sender, closed) => popup.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (loginWindow == popup) popup.Close();
                    }));
                    browser.SourceChanged += (sender, changed) =>
                    {
                        if (disposed || loginWindow != popup) return;
                        try
                        {
                            if (Uri.TryCreate(browser.Source, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
                                popup.Title = Provider.Name + " · " + uri.IdnHost;
                        }
                        catch (Exception error) when (WebViewFailure(error)) { }
                    };
                    args.NewWindow = browser;
                }
                catch (Exception error) when (WebViewFailure(error))
                {
                    if (loginWindow == popup) popup.Close();
                }
            }
        }

        private void OnNavigationStarting(object sender, CoreWebView2NavigationStartingEventArgs args)
        {
            // Keep the browser document stable while the focused editor receives its native input.
            if (composerCommit != null || waitingForRetry || abandonedNavigation == args.NavigationId)
            {
                args.Cancel = true;
                return;
            }
            if (disposed || !Provider.AllowsNavigation(args.Uri))
            {
                args.Cancel = true;
                if (!disposed && args.IsRedirected && args.NavigationId == navigationId)
                {
                    blockedNavigation = args.NavigationId;
                    ReportBlockedRedirect(args.Uri);
                }
                return;
            }
            navigationRevision++;
            navigationId = args.NavigationId;
            blockedNavigation = null;
            trustedContentId = readyContentId = null;
            navigating = true;
        }

        private void OnContentLoading(object sender, CoreWebView2ContentLoadingEventArgs args)
        {
            if (disposed || args.NavigationId != navigationId || waitingForRetry || blockedNavigation == args.NavigationId ||
                abandonedNavigation == args.NavigationId) return;
            trustedContentId = args.IsErrorPage ? (ulong?)null : args.NavigationId;
        }

        private void OnDomContentLoaded(object sender, CoreWebView2DOMContentLoadedEventArgs args)
        {
            if (disposed || State != ChatState.Loading || args.NavigationId != navigationId ||
                trustedContentId != args.NavigationId || blockedNavigation == args.NavigationId ||
                abandonedNavigation == args.NavigationId || waitingForRetry) return;
            try
            {
                string source = view.CoreWebView2?.Source;
                if (source == "about:blank" || !Provider.AllowsNavigation(source)) return;
                readyContentId = args.NavigationId;
                _ = navigationError.SetEnabled(false);
                SetState(ChatState.Ready);
            }
            catch (Exception error) when (WebViewFailure(error)) { }
        }

        private void ReportBlockedRedirect(string value)
        {
            navigating = false;
            externalLogin.Clear();
            networkLoginTarget = NetworkLoginTarget.Parse(value);
            NetworkMessage = networkLoginTarget == null ? "WebBlockedRedirect" : "WebNetworkLoginRedirect";
            NetworkDetail = networkLoginTarget == null ? "BlockedRedirect" :
                "BlockedRedirect · " + NetworkLoginTarget.Origin(networkLoginTarget);
            SetState(ChatState.NetworkError);
        }

        private void OnNavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs args)
        {
            if (disposed || args.NavigationId != navigationId || abandonedNavigation == args.NavigationId ||
                waitingForRetry) return;
            navigating = false;
            _ = navigationError.SetEnabled(false);
            if (blockedNavigation == args.NavigationId) return;
            if (args.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled)
            {
                if (State == ChatState.Loading)
                {
                    NetworkDetail = args.WebErrorStatus.ToString();
                    SetState(ChatState.NetworkError);
                }
                return;
            }
            if (!args.IsSuccess)
            {
                NetworkMessage = null;
                NetworkDetail = FormatNavigationError(args.WebErrorStatus, args.HttpStatusCode, navigationError.Code);
                switch (args.WebErrorStatus)
                {
                    case CoreWebView2WebErrorStatus.ValidProxyAuthenticationRequired:
                        NetworkMessage = "WebProxyAuthentication";
                        break;
                    case CoreWebView2WebErrorStatus.CertificateCommonNameIsIncorrect:
                    case CoreWebView2WebErrorStatus.CertificateExpired:
                    case CoreWebView2WebErrorStatus.CertificateIsInvalid:
                    case CoreWebView2WebErrorStatus.CertificateRevoked:
                        NetworkMessage = "WebCertificate";
                        break;
                }
                if (args.HttpStatusCode == 407) NetworkMessage = "WebProxyAuthentication";
            }
            SetState(args.IsSuccess ? ChatState.Ready : ChatState.NetworkError);
        }

        private static string FormatNavigationError(CoreWebView2WebErrorStatus status, int httpStatus, string browserError)
        {
            if (httpStatus < 400 || httpStatus > 599) return browserError ?? status.ToString();
            string http = "HTTP " + httpStatus.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return browserError != null ? http + " · " + browserError :
                status == CoreWebView2WebErrorStatus.Unknown ? http : http + " · " + status;
        }

        private void SetState(ChatState state)
        {
            openingDeadline.Stop();
            if (state == ChatState.Loading) openingDeadline.Start();
            else
            {
                openingEnded?.TrySetResult(true);
                openingEnded = null;
            }
            State = state;
            UpdateVisibility();
            Changed?.Invoke();
        }

        private void UpdateVisibility() => view.Visibility = active && State == ChatState.Ready
            ? Visibility.Visible : Visibility.Hidden;

        private string FixtureAddress => Provider.Origin + "/" + FixtureFile;

        internal bool UsesProviderProfile() => view.CoreWebView2?.Profile.ProfileName == Provider.ProfileName;

        // Tests map the official URL inside a disposable WebView. Rendering and insertion
        // use the production paths, with a local file in place of any signed-in conversation.
        internal async Task<bool> LoadOfflineComposerFixture()
        {
            if (testPage || disposed) return false;
            testPage = true;
            try
            {
                await EnsureBrowser();
                const string draft = " data-fixture-composer style='min-height:35px;white-space:pre-wrap'>Existing draft";
                string editor;
                switch (Provider.Id)
                {
                    case "deepseek": editor = "<textarea id='chat-input'" + draft + "</textarea>"; break;
                    case "claude": editor = "<div data-testid='chat-input' role='textbox' contenteditable='true'" + draft + "</div>"; break;
                    case "gemini": editor = "<div role='textbox' aria-label='为 Gemini 输入提示' data-placeholder='问问 Gemini' contenteditable" + draft + "</div>"; break;
                    default: editor = "<div id='prompt-textarea' role='textbox' contenteditable='true'" + draft + "</div>"; break;
                }
                string html = "<!doctype html><meta charset='utf-8'><title>" + FixtureTitle + "</title>" +
                    "<main><form onsubmit='window.sent=true;return false'>" +
                    "<input id='untouched' value='outside'>" + editor +
                    "<input type='file' id='file-upload' accept='.txt'><button type='submit'>Send</button></form></main>" +
                    "<script>document.getElementById('file-upload').addEventListener('change', async event => {" +
                    "const file = event.target.files[0]; window.attachedName = file.name; window.attachedContent = await file.text(); });</script>";
                if (Provider == ChatProvider.Gemini)
                    html += "<aside><div data-fixture-decoy role='textbox' contenteditable='true' data-placeholder='问问 Gemini' style='min-height:35px'></div></aside>";
                string fixtures = Path.Combine(Path.GetDirectoryName(profile), "web-fixtures", Provider.Id);
                Directory.CreateDirectory(fixtures);
                File.WriteAllText(Path.Combine(fixtures, FixtureFile), html);
                var browser = view.CoreWebView2;
                browser.SetVirtualHostNameToFolderMapping(Provider.Host, fixtures, CoreWebView2HostResourceAccessKind.Deny);
                var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                EventHandler<CoreWebView2NavigationCompletedEventArgs> completed = (sender, args) =>
                {
                    bool matchingTitle = browser.DocumentTitle == FixtureTitle;
                    if (!args.IsSuccess || !matchingTitle)
                        Console.Error.WriteLine($"WebView2 smoke navigation: {args.WebErrorStatus}; expected title: {matchingTitle}");
                    completion.TrySetResult(args.IsSuccess && matchingTitle);
                };
                browser.NavigationCompleted += completed;
                try
                {
                    browser.Navigate(FixtureAddress);
                    return await Task.WhenAny(completion.Task, Task.Delay(8000)) == completion.Task &&
                        await completion.Task && State == ChatState.Ready;
                }
                finally { browser.NavigationCompleted -= completed; }
            }
            catch (Exception error) when (WebViewFailure(error))
            {
                Console.Error.WriteLine($"WebView2 smoke: {error.GetType().Name} (0x{error.HResult:X8})");
                return false;
            }
        }

        internal async Task<bool> OfflineComposerHasDraft(string expectedAppend)
        {
            var browser = view.CoreWebView2;
            return testPage && !disposed && browser != null && browser.Source == FixtureAddress &&
                await browser.ExecuteScriptAsync(ChatComposer.VerifyFixtureScript(expectedAppend)) == "true";
        }

        internal async Task<bool> RunOfflineSmoke()
        {
            SetDarkTheme(true);
            if (!await LoadOfflineComposerFixture())
            {
                Console.Error.WriteLine("WebView2 smoke: ChatGPT fixture did not become ready.");
                return false;
            }
            Window focusWindow = null;
            try
            {
                var browser = view.CoreWebView2;
                const string selected = "PDF 段落: α + β\nQuoted \"value\" <span> & text.";
                if (await browser.ExecuteScriptAsync("matchMedia('(prefers-color-scheme: dark)').matches") != "true")
                {
                    Console.Error.WriteLine("WebView2 smoke: dark theme did not apply.");
                    return false;
                }
                if (await browser.ExecuteScriptAsync(ChatComposer.PrepareNativeScript(ChatProvider.Claude, browser.Source, selected, "__wrong_origin")) != "\"page_changed\"" ||
                    await browser.ExecuteScriptAsync(ChatComposer.PrepareNativeScript(Provider, Provider.Address, selected, "__wrong_page")) != "\"page_changed\"" ||
                    !await OfflineComposerHasDraft(""))
                {
                    Console.Error.WriteLine("WebView2 smoke: wrong origin or page preparation changed the fixture.");
                    return false;
                }

                var probe = new TextBox();
                focusWindow = new Window { Width = 200, Height = 90, ShowInTaskbar = false, Content = probe };
                focusWindow.Show();
                probe.Focus();
                if (await browser.ExecuteScriptAsync("document.hasFocus()") != "false")
                {
                    Console.Error.WriteLine("WebView2 smoke: test page unexpectedly retained focus.");
                    return false;
                }
                if (await InsertIntoComposer(selected, () => true) != ChatInsertResult.Inserted || !await OfflineComposerHasDraft(selected))
                {
                    Console.Error.WriteLine("WebView2 smoke: background draft append failed. " + LastInsertionDiagnostic);
                    return false;
                }
                if (!await VerifyPromptVariants(browser)) return false;
                await browser.ExecuteScriptAsync(
                    "(() => { document.querySelector('[data-fixture-composer]').removeAttribute('id'); " +
                    "document.querySelector('main form').id = 'prompt-textarea'; })()");
                const string wrapperText = "Compose field wrapped by the editor ID.";
                if (await InsertIntoComposer(wrapperText, () => true) != ChatInsertResult.Inserted || !await OfflineComposerHasDraft(wrapperText))
                {
                    Console.Error.WriteLine("WebView2 smoke: wrapped editor append failed.");
                    return false;
                }

                await browser.ExecuteScriptAsync(
                    "(() => { const form = document.querySelector('main form'); form.removeAttribute('id'); " +
                    "form.setAttribute('data-type', 'unified-composer'); const decoy = document.createElement('div'); " +
                    "decoy.id = 'prompt-textarea'; decoy.contentEditable = 'true'; decoy.style.cssText = 'height:32px;visibility:hidden'; " +
                    "decoy.setAttribute('data-fixture-decoy', ''); document.body.append(decoy); })()");
                const string scopedText = "Visible scoped composer with a hidden legacy field.";
                if (await InsertIntoComposer(scopedText, () => true) != ChatInsertResult.Inserted || !await OfflineComposerHasDraft(scopedText))
                {
                    Console.Error.WriteLine("WebView2 smoke: scoped editor append failed.");
                    return false;
                }

                await browser.ExecuteScriptAsync(@"(() => {
                    const editor = document.querySelector('[data-fixture-composer]');
                    editor.classList.add('ProseMirror'); editor.innerHTML = '<p>Existing draft</p>';
                    document.execCommand = () => false;
                    editor.addEventListener('paste', event => event.preventDefault());
                    editor.addEventListener('beforeinput', event => {
                        if (!event.isTrusted || window.declineBrowserInput) event.preventDefault();
                    });
                    editor.addEventListener('input', event => {
                        if (event.isTrusted) window.trustedFixtureInput = (window.trustedFixtureInput || 0) + 1;
                    });
                })()");
                const string structuredText = "Structured editor draft.";
                var structuredResult = await InsertIntoComposer(structuredText, () => true);
                bool structuredDraft = await OfflineComposerHasDraft(structuredText);
                string trustedEvents = await browser.ExecuteScriptAsync("window.trustedFixtureInput || 0");
                if (structuredResult != ChatInsertResult.Inserted || !structuredDraft || !int.TryParse(trustedEvents, out int count) || count < 1)
                {
                    Console.Error.WriteLine($"WebView2 smoke: trusted controlled editor result {structuredResult}, draft {structuredDraft}, input events {trustedEvents}.");
                    return false;
                }
                const string declinedText = "Declined native text";
                await browser.ExecuteScriptAsync("window.declineBrowserInput = true");
                var declinedResult = await InsertIntoComposer(declinedText, () => true);
                bool declinedDraft = await OfflineComposerHasDraft(declinedText);
                string declinedEvents = await browser.ExecuteScriptAsync("window.trustedFixtureInput");
                if (declinedResult != ChatInsertResult.Unavailable || declinedDraft || declinedEvents != trustedEvents)
                {
                    Console.Error.WriteLine($"WebView2 smoke: rejected native input result {declinedResult}, draft {declinedDraft}, input events {declinedEvents}.");
                    return false;
                }

                if (!await VerifyOfflineAttachment())
                {
                    Console.Error.WriteLine("WebView2 smoke: attachment fixture failed after native insertion.");
                    return false;
                }
                SetDarkTheme(false);
                bool light = await browser.ExecuteScriptAsync("matchMedia('(prefers-color-scheme: light)').matches") == "true";
                if (!light) Console.Error.WriteLine("WebView2 smoke: light theme did not apply.");
                return light;
            }
            catch (Exception error) when (WebViewFailure(error))
            {
                Console.Error.WriteLine($"WebView2 smoke: {error.GetType().Name} (0x{error.HResult:X8})");
                return false;
            }
            finally { focusWindow?.Close(); }
        }

        // Exercise an initially empty, localized rich editor with a transient placeholder,
        // a paste-only editor and an ambiguous pair of controls on the same official origin.
        private async Task<bool> VerifyPromptVariants(CoreWebView2 browser)
        {
            await browser.ExecuteScriptAsync(@"(() => {
                const original = window.savedEditor = document.querySelector('[data-fixture-composer]');
                const field = document.createElement('div');
                field.className = 'ProseMirror';
                field.style.cssText = 'min-height:35px;white-space:pre-wrap';
                field.contentEditable = 'true';
                field.setAttribute('role', 'textbox');
                field.innerHTML = '<p data-placeholder=""询问 ChatGPT""><br class=""ProseMirror-trailingBreak""></p>';
                field.addEventListener('focus', () => field.firstChild.removeAttribute('data-placeholder'), {once:true});
                original.replaceWith(field);
                window.variant = field;
            })()");
            try
            {
                const string localized = "选中文本 α";
                if (await InsertIntoComposer(localized, () => true) != ChatInsertResult.Inserted ||
                    await browser.ExecuteScriptAsync("variant.innerText.trim() === '选中文本 α' && document.activeElement === variant") != "true")
                {
                    Console.Error.WriteLine("WebView2 smoke: empty localized prompt failed. " + LastInsertionDiagnostic);
                    return false;
                }
                await browser.ExecuteScriptAsync(@"(() => {
                    variant.setAttribute('aria-label', '询问 ChatGPT');
                    window.pastes = 0;
                    variant.addEventListener('beforeinput', e => e.preventDefault());
                    variant.addEventListener('paste', e => {
                        e.preventDefault();
                        pastes++;
                        variant.append(document.createTextNode(e.clipboardData.getData('text/plain')));
                    });
                })()");
                if (await InsertIntoComposer("second\r\nline <b>", () => true) != ChatInsertResult.Inserted ||
                    await browser.ExecuteScriptAsync(@"pastes === 1 && variant.textContent === '选中文本 α\n\nsecond\nline <b>' &&
                        !variant.querySelector('b') && !window.sent && document.querySelector('#untouched').value === 'outside'") != "true")
                {
                    Console.Error.WriteLine("WebView2 smoke: plain-text paste fallback failed. " + LastInsertionDiagnostic);
                    return false;
                }
                await browser.ExecuteScriptAsync(@"window.duplicate = variant.cloneNode(true); variant.after(duplicate)");
                if (await InsertIntoComposer("No ambiguous destination", () => true) != ChatInsertResult.Unavailable ||
                    LastInsertionDiagnostic != "ComposerNotFound" ||
                    await browser.ExecuteScriptAsync("pastes === 1 && !document.body.innerText.includes('No ambiguous destination') && !window.sent") != "true")
                {
                    Console.Error.WriteLine("WebView2 smoke: ambiguous destination was not rejected.");
                    return false;
                }
                return true;
            }
            finally
            {
                await browser.ExecuteScriptAsync("window.duplicate?.remove(); variant.replaceWith(savedEditor)");
            }
        }

        internal async Task<bool> VerifyOfflineAttachment()
        {
            var browser = view.CoreWebView2;
            if (!testPage || disposed || browser == null || browser.Source != FixtureAddress) return false;
            var document = Path.Combine(Path.GetDirectoryName(profile), "fixture-document.txt");
            File.WriteAllText(document, "Synthetic document attachment");
            const string lookup = "document.querySelector('[data-fixture-composer]')";
            await browser.ExecuteScriptAsync(lookup + ".hidden = true");
            bool rejected = !await AttachDocument(document, () => true) &&
                await browser.ExecuteScriptAsync("!document.querySelector('input[type=file]').files.length") == "true";
            await browser.ExecuteScriptAsync(lookup + ".hidden = false");
            if (!rejected || !await AttachDocument(document, () => true)) return false;
            const string verify = "window.attachedName === 'fixture-document.txt' && " +
                "window.attachedContent === 'Synthetic document attachment' && !window.sent";
            for (int tick = 0; tick < 20 && await browser.ExecuteScriptAsync(verify) != "true"; tick++) await Task.Delay(50);
            if (await browser.ExecuteScriptAsync(verify) != "true") return false;
            await browser.ExecuteScriptAsync("window.declineBrowserInput = false");
            var target = CurrentTarget();
            const string prompt = "Please use the attached document as background.";
            return target() && await InsertIntoComposer(prompt, target) == ChatInsertResult.Inserted &&
                await OfflineComposerHasDraft(prompt) && await browser.ExecuteScriptAsync(verify) == "true" &&
                await ChatAttachmentSmoke.VerifyFallback(browser, document);
        }

        private static bool WebViewFailure(Exception error) =>
            error is COMException || error is InvalidOperationException || error is UnauthorizedAccessException ||
            error is IOException || error is Win32Exception || error is DllNotFoundException ||
            error is BadImageFormatException || error is WebView2RuntimeNotFoundException;

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            openingDeadline.Stop();
            openingEnded?.TrySetResult(true);
            loginWindow?.Close();
            view.Dispose();
        }
    }
}

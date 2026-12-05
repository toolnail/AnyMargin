using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace AnyMargin
{
    internal sealed class ExternalLoginHandoff
    {
        private bool leftWorkspace;
        private bool scheduled;
        internal bool Waiting { get; private set; }

        internal void Begin()
        {
            Waiting = true;
            leftWorkspace = scheduled = false;
        }

        internal bool Observe(bool workspaceForeground)
        {
            if (!Waiting || scheduled) return false;
            if (!workspaceForeground) leftWorkspace = true;
            if (!workspaceForeground || !leftWorkspace) return false;
            scheduled = true;
            return true;
        }

        internal void Clear()
        {
            Waiting = leftWorkspace = scheduled = false;
        }
    }

    internal static class NetworkLoginTarget
    {
        internal static Uri Parse(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.IndexOf('\\') >= 0 || !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) ||
                !value.StartsWith(uri.Scheme + "://", StringComparison.OrdinalIgnoreCase) ||
                uri.UserInfo.Length != 0 || uri.IsLoopback || uri.Port < 1 ||
                (uri.HostNameType != UriHostNameType.Dns && uri.HostNameType != UriHostNameType.IPv4 &&
                 uri.HostNameType != UriHostNameType.IPv6))
                return null;
            return uri;
        }

        // Display an ASCII origin, never a redirect's path, session parameters or fragment.
        internal static string Origin(Uri uri)
        {
            if (uri == null) return null;
            string host = uri.HostNameType == UriHostNameType.IPv6 ? "[" + uri.IdnHost.Trim('[', ']') + "]" : uri.IdnHost;
            return uri.Scheme + "://" + host + (uri.IsDefaultPort ? "" : ":" + uri.Port.ToString(CultureInfo.InvariantCulture));
        }
    }

    internal sealed class NetworkLoginWindow : Window
    {
        private readonly WebView2 view = new WebView2();
        private readonly ChatProvider provider;
        private readonly Strings strings;
        private readonly TextBlock destination;
        private readonly Button proceed;
        private Uri pending;
        private string allowedOrigin;
        private bool closed;

        internal event Action Finished;

        internal NetworkLoginWindow(Window owner, ChatProvider provider, Strings strings, Uri initial)
        {
            this.provider = provider;
            this.strings = strings;
            Title = strings["NetworkLogin"];
            Width = 680;
            Height = 650;
            MinWidth = 390;
            MinHeight = 420;
            Owner = owner;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            allowedOrigin = NetworkLoginTarget.Origin(initial);
            var layout = new DockPanel();
            var tools = new StackPanel { Margin = new Thickness(12) };
            destination = new TextBlock { Text = allowedOrigin, TextWrapping = TextWrapping.Wrap };
            tools.Children.Add(destination);
            var buttons = new WrapPanel { Margin = new Thickness(0, 5, 0, 0) };
            proceed = new Button { Content = strings["NetworkLoginContinue"], Visibility = Visibility.Collapsed, Padding = new Thickness(9, 4, 9, 4) };
            proceed.Click += (sender, args) => Continue();
            buttons.Children.Add(proceed);
            var finish = new Button { Content = strings["NetworkLoginFinish"], Padding = new Thickness(9, 4, 9, 4), Margin = new Thickness(6, 0, 0, 0) };
            finish.Click += (sender, args) => { Close(); Finished?.Invoke(); };
            buttons.Children.Add(finish);
            tools.Children.Add(buttons);
            DockPanel.SetDock(tools, Dock.Top);
            layout.Children.Add(tools);
            layout.Children.Add(view);
            Content = layout;
            Closed += (sender, args) => { closed = true; view.Dispose(); };
        }

        internal async Task Start(Uri initial, Func<WebView2, Task> initialize)
        {
            await initialize(view);
            if (closed) return;
            var browser = view.CoreWebView2;
            browser.Settings.AreHostObjectsAllowed = false;
            browser.Settings.IsWebMessageEnabled = false;
            browser.Settings.AreDevToolsEnabled = false;
            browser.PermissionRequested += (sender, args) => { args.State = CoreWebView2PermissionState.Deny; args.SavesInProfile = false; };
            browser.DownloadStarting += (sender, args) => args.Cancel = true;
            browser.LaunchingExternalUriScheme += (sender, args) => args.Cancel = true;
            browser.NavigationStarting += (sender, args) =>
            {
                if (args.Uri == "about:blank") return;
                var target = NetworkLoginTarget.Parse(args.Uri);
                if (target == null || target.Scheme != Uri.UriSchemeHttps || !Allows(target))
                {
                    args.Cancel = true;
                    QueueConfirmation(target);
                }
            };
            browser.NewWindowRequested += (sender, args) =>
            {
                args.Handled = true;
                if (!args.IsUserInitiated) return;
                var target = NetworkLoginTarget.Parse(args.Uri);
                if (target?.Scheme == Uri.UriSchemeHttps && Allows(target))
                    Dispatcher.BeginInvoke(new Action(() => Navigate(target)));
                else QueueConfirmation(target);
            };
            browser.SourceChanged += (sender, args) =>
            {
                if (closed) return;
                try
                {
                    var target = NetworkLoginTarget.Parse(browser.Source);
                    if (target != null && Allows(target) && pending == null) destination.Text = NetworkLoginTarget.Origin(target);
                }
                catch (Exception error) when (error is COMException || error is InvalidOperationException) { }
            };
            browser.Navigate(initial.AbsoluteUri);
        }

        private bool Allows(Uri target) => provider.AllowsNavigation(target.AbsoluteUri) ||
            string.Equals(allowedOrigin, NetworkLoginTarget.Origin(target), StringComparison.OrdinalIgnoreCase);

        private void QueueConfirmation(Uri target)
        {
            pending = target?.Scheme == Uri.UriSchemeHttps ? target : null;
            destination.Text = strings["NetworkLoginStopped"] + " " + NetworkLoginTarget.Origin(target);
            proceed.Visibility = pending == null ? Visibility.Collapsed : Visibility.Visible;
        }

        private void Continue()
        {
            if (closed || pending == null) return;
            var target = pending;
            string origin = NetworkLoginTarget.Origin(target);
            if (MessageBox.Show(this, string.Format(strings["NetworkLoginConfirm"], origin), Title,
                MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) != MessageBoxResult.OK) return;
            if (closed || pending != target) return;
            pending = null;
            allowedOrigin = origin;
            destination.Text = origin;
            proceed.Visibility = Visibility.Collapsed;
            Navigate(target);
        }

        private void Navigate(Uri target)
        {
            if (closed) return;
            try { view.CoreWebView2.Navigate(target.AbsoluteUri); }
            catch (Exception error) when (error is COMException || error is InvalidOperationException)
            {
                if (!closed) destination.Text = strings["NetworkLoginFailed"];
            }
        }
    }
}

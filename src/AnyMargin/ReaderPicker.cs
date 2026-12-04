using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace AnyMargin
{
    internal sealed class ReaderPicker : Window
    {
        private readonly Strings strings;
        private readonly StackPanel groups = new StackPanel();
        private readonly TextBlock status;
        private readonly Button refresh, other, browse, openDocument;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private bool busy, showOther, closed;
        private DocumentFile pendingDocument;
        internal ReaderWindow SelectedReader { get; private set; }

        internal ReaderPicker(Strings strings, Window owner = null)
        {
            this.strings = strings;
            Title = strings["App"] + "  ·  " + strings["ReaderStartTitle"];
            Width = 495;
            Height = 490;
            MinWidth = 355;
            MinHeight = 320;
            WindowStartupLocation = owner == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
            Owner = owner;
            ShowInTaskbar = owner == null;
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 13;
            Background = new SolidColorBrush(Color.FromRgb(246, 249, 248));
            Foreground = new SolidColorBrush(Color.FromRgb(25, 46, 44));

            var content = new DockPanel { Margin = new Thickness(22), LastChildFill = true };
            var introduction = new StackPanel { Margin = new Thickness(0, 0, 0, 15) };
            introduction.Children.Add(new TextBlock { Text = strings["App"], FontSize = 27, FontWeight = FontWeights.SemiBold });
            introduction.Children.Add(new TextBlock { Text = strings["Tagline"], TextWrapping = TextWrapping.Wrap,
                FontSize = 15, Margin = new Thickness(0, 3, 0, 7) });
            introduction.Children.Add(new TextBlock { Text = strings["ReaderStartHint"], TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 0) });
            openDocument = Command("OpenDocument", BrowseDocument);
            openDocument.HorizontalAlignment = HorizontalAlignment.Left;
            openDocument.Margin = new Thickness(0, 12, 0, 0);
            introduction.Children.Add(openDocument);
            DockPanel.SetDock(introduction, Dock.Top);
            content.Children.Add(introduction);

            var footer = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
            footer.Children.Add(status);
            var commands = new WrapPanel();
            refresh = Command("RefreshReaders", Populate);
            other = Command("OtherWindows", () => { showOther = !showOther; Populate(); });
            browse = Command("BrowseReader", Browse);
            commands.Children.Add(refresh);
            commands.Children.Add(other);
            commands.Children.Add(browse);
            var cancel = Command("Cancel", Close);
            cancel.IsCancel = true;
            commands.Children.Add(cancel);
            footer.Children.Add(commands);
            DockPanel.SetDock(footer, Dock.Bottom);
            content.Children.Add(footer);

            content.Children.Add(new ScrollViewer { Content = groups, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Content = content;
            Loaded += (sender, args) => Populate();
            Closed += (sender, args) =>
            {
                closed = true;
                lifetime.Cancel();
                if (!busy) lifetime.Dispose();
            };
        }

        private void Populate()
        {
            groups.Children.Clear();
            status.Text = "";
            var windows = Native.Windows().Select(ReaderLauncher.InspectWindow).Where(item => item != null)
                .Where(item => showOther || item.Adapter != ReaderAdapters.Generic).ToArray();
            if (windows.Length > 0)
            {
                Heading("RunningReaders");
                foreach (var reader in windows) groups.Children.Add(Choice(reader.Title, () => Select(reader)));
            }
            var installed = ReaderLauncher.Installed();
            if (installed.Count > 0)
            {
                Heading("InstalledReaders");
                foreach (var app in installed) groups.Children.Add(Choice(app.Name, () => Launch(app)));
            }
            if (groups.Children.Count == 0) status.Text = strings["NoReaders"];
        }

        private void Heading(string key)
        {
            groups.Children.Add(new TextBlock { Text = strings[key], FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 7, 0, 6) });
        }

        private Button Choice(string text, Action callback)
        {
            var button = new Button { Content = new TextBlock { Text = text, TextTrimming = TextTrimming.CharacterEllipsis },
                HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(13, 9, 12, 9),
                Margin = new Thickness(0, 0, 4, 5), Background = Brushes.White, BorderBrush = Brushes.LightGray, ToolTip = text };
            System.Windows.Automation.AutomationProperties.SetName(button, text);
            button.Click += (sender, args) => callback();
            return button;
        }

        private Button Command(string key, Action callback)
        {
            var button = new Button { Content = strings[key], Padding = new Thickness(7, 4, 7, 4), Margin = new Thickness(0, 0, 5, 5) };
            button.Click += (sender, args) => callback();
            return button;
        }

        private void Browse()
        {
            var dialog = new OpenFileDialog { Filter = strings["ReaderExeFilter"], CheckFileExists = true };
            if (dialog.ShowDialog(this) == true)
                Launch(new ReaderApplication(System.IO.Path.GetFileNameWithoutExtension(dialog.FileName), dialog.FileName));
        }

        private void BrowseDocument()
        {
            if (busy) return;
            var dialog = new OpenFileDialog
            {
                Filter = strings["DocumentFileFilter"] + "|" + DocumentFile.Filter,
                CheckFileExists = true
            };
            if (dialog.ShowDialog(this) != true) return;
            var document = DocumentFile.FromSelection(dialog.FileName);
            if (document == null) { status.Text = strings["DocumentFileNotSupported"]; return; }
            RunLaunch(token => ReaderLauncher.OpenDocument(document, token), strings["OpeningDocument"] + " " + document.Name,
                "DocumentOpenTimeout", "DocumentOpenError", document);
        }

        private void Launch(ReaderApplication app)
        {
            if (busy) return;
            string pdf = null;
            if (app.Browser)
            {
                var dialog = new OpenFileDialog { Filter = strings["PdfFilter"], CheckFileExists = true };
                if (dialog.ShowDialog(this) != true) return;
                pdf = dialog.FileName;
            }
            RunLaunch(token => app.Open(pdf, token), strings["LaunchingReader"] + " " + app.Name,
                "ReaderLaunchTimeout", "ReaderLaunchError");
        }

        private async void RunLaunch(Func<CancellationToken, Task<ReaderWindow>> open, string opening, string timeout, string failed,
            DocumentFile document = null)
        {
            busy = true;
            pendingDocument = null;
            groups.IsEnabled = refresh.IsEnabled = other.IsEnabled = browse.IsEnabled = openDocument.IsEnabled = false;
            status.Text = opening;
            try
            {
                var reader = await open(lifetime.Token);
                if (closed) return;
                if (reader == null)
                {
                    pendingDocument = document;
                    if (document != null) showOther = true;
                    Populate();
                    status.Text = strings[timeout];
                }
                else Select(reader);
            }
            catch (OperationCanceledException) { }
            catch (Exception error) when (error is Win32Exception || error is COMException || error is UnauthorizedAccessException ||
                error is IOException || error is InvalidOperationException)
            { if (!closed) status.Text = strings[failed]; }
            finally
            {
                busy = false;
                if (closed) lifetime.Dispose();
                else groups.IsEnabled = refresh.IsEnabled = other.IsEnabled = browse.IsEnabled = openDocument.IsEnabled = true;
            }
        }

        private void Select(ReaderWindow reader)
        {
            if (!reader.IsCurrent) { status.Text = strings["ReaderGone"]; return; }
            if (pendingDocument?.MatchesTitle(reader.Title) == true)
                reader = new ReaderWindow(reader.Handle, reader.ProcessId, reader.Title, reader.Adapter, pendingDocument);
            SelectedReader = reader;
            DialogResult = true;
        }
    }
}

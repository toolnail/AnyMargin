using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Input;

namespace AnyMargin
{
    internal static class Tests
    {
        private const string Sample = "Multipath propagation introduces ambiguity";
        private const string ClipboardSample = "Clipboard-only PDF fixture: reflection path α → β";
        private const int SelectFixtureText = 0x8048;
        private const int SelectFixtureTab = 0x8049;
        private static int passed;
        private static int failed;

        [STAThread]
        private static int Main(string[] args)
        {
            bool launchedFixture = Path.GetFileNameWithoutExtension(Assembly.GetEntryAssembly().Location) == "AnyMargin.ReaderFixture";
            if (launchedFixture || args.Contains("--fixture")) { Fixture(); return 0; }
            if (args.Contains("--reader-probe")) return ProbeReader(args);
            Run("reader identities and browser title filter", ReaderDetection);
            Run("explicit document paths and editor titles are matched safely", DocumentIdentity);
            Run("local Markdown, Word and slide text are read in document order", DocumentContextText);
            Run("current file and local siblings stay scoped to the folder", NearbyDocuments);
            Run("settings round trip and previous config defaults", SettingsRoundTrip);
            Run("proxy endpoints accept explicit ports without accepting browser switches or credentials", ProxyEndpoints);
            Run("company proxy script URLs accept browser-safe HTTP and HTTPS addresses", ProxyScripts);
            Run("blocked sign-in destinations display only a validated origin", NetworkLoginOrigin);
            Run("external sign-in retries once after the workspace loses and regains focus", ExternalSignInHandoff);
            Run("upgrade preserves the settings directory without merging profiles", UpgradeDirectory);
            Run("upgrade recognizes only the previous startup command", UpgradeStartup);
            Run("malformed settings recovery", SettingsRecovery);
            Run("localized resources are in sync", Resources);
            Run("all provider logos render locally in both themes", ProviderLogos);
            Run("welcome layout scales and keeps sign-in and retry usable", WelcomeLayout);
            Run("shortcut syntax and validation", HotkeySyntax);
            Run("docking at 100% and 150% on a negative-coordinate monitor", Geometry);
            Run("reader theme sampling ignores strong accent colors and ambiguous chrome", ReaderThemeDetection);
            Run("clipboard draft rejects empty messages", () => Check(!ClipboardTransfer.CopyDraft(IntPtr.Zero, " ")));
            Run("ownerless clipboard data requires a fresh, scoped explicit copy", OwnerlessClipboardScope);
            Run("flat screenshot and Chromium clipboard formats can be preserved during fallback", ClipboardFormats);
            Run("registered clipboard payload is cloned without changing the original bytes", ClipboardPayload);
            Run("official provider sign-in and conversation navigation boundaries", WebNavigation);
            bool clipboardComposerOnly = args.Contains("--clipboard-composer");
            if (args.Contains("--desktop") || clipboardComposerOnly)
            {
                var app = new Application();
                var panel = new Window { Title = "AnyMargin native integration probe", Width = 360, Height = 320,
                    Content = new TextBlock { Text = "Native integration probe" } };
                panel.ContentRendered += async (sender, e) =>
                {
                    try { await Desktop(panel, args.Contains("--clipboard"), args.Contains("--composer"), clipboardComposerOnly); }
                    catch (Exception error) { failed++; Console.Error.WriteLine(error); }
                    finally { panel.Close(); }
                };
                app.Run(panel);
            }
            Console.WriteLine($"{passed} passed, {failed} failed.");
            return failed == 0 ? 0 : 1;
        }

        private static void ReaderDetection()
        {
            Check(ReaderAdapters.Detect("DrawboardPDF", "Read").Name == "Drawboard PDF");
            Check(ReaderAdapters.Detect("ApplicationFrameHost", "Drawboard PDF").Name == "Drawboard PDF");
            Check(ReaderAdapters.Detect("AcroRd32", "Read").Name == "Adobe Acrobat");
            Check(ReaderAdapters.Detect("FoxitPDFEditor", "Read").Name == "Foxit PDF");
            Check(ReaderAdapters.Detect("msedge", "paper.pdf - Microsoft Edge").RequireUnchangedTitle);
            Check(ReaderAdapters.Detect("chrome", "News about PDF readers") == null);
            Check(ReaderAdapters.Detect("unknown", "paper.pdf") == null);
            Check(ReaderAdapters.Detect("WINWORD", "Paper - Word") != null);
            Check(ReaderAdapters.Detect("POWERPNT", "Slides - PowerPoint") != null);
            Check(ReaderAdapters.Detect("Code", "Readme.md - Workspace - Visual Studio Code") != null);
            Check(ReaderAdapters.Detect("Code", "Welcome - Visual Studio Code") == null);
        }

        private static void DocumentIdentity() => WithConfig((directory, store) =>
        {
            string path = Path.Combine(directory, "Report.docx");
            File.WriteAllText(path, "fixture");
            var file = DocumentFile.FromSelection(path);
            Check(file != null && file.MatchesTitle("Report - Word") && file.MatchesTitle("Report.docx - Word"));
            Check(!file.MatchesTitle("Report extra - Word") && !file.IsSameTitle("Report - Word", "Other - Word"));
            Check(ChatAttachment.LocalDocument(path) == path && ChatAttachment.LocalDocument("Report.docx") == null);
            string disguised = Path.Combine(directory, "Executable.md");
            File.Copy(Assembly.GetEntryAssembly().Location, disguised);
            Check(DocumentFile.FromSelection(disguised) == null && ChatAttachment.LocalDocument(disguised) == null);
            Check(DocumentFile.FromSelection(Path.Combine(directory, "Missing.txt")) == null);
        });

        private static void DocumentContextText() => WithConfig((directory, store) =>
        {
            string markdown = Path.Combine(directory, "Notes.md");
            const string notes = "# 中文笔记\n\nKeep the editor's wording.";
            File.WriteAllText(markdown, notes);
            Check(DocumentText.Read(markdown)?.Content == notes);
            File.WriteAllText(markdown, new string('a', DocumentText.Limit - 1) + "🎵 more");
            var excerpt = DocumentText.Read(markdown);
            Check(excerpt.Truncated && excerpt.Content.Length == DocumentText.Limit - 1);

            string word = Path.Combine(directory, "Paper.docx");
            using (var file = File.Create(word))
            using (var archive = new ZipArchive(file, ZipArchiveMode.Create))
                AddDocumentPart(archive, "word/document.xml", "<w:document xmlns:w='http://schemas.openxmlformats.org/wordprocessingml/2006/main'><w:body>" +
                    "<w:p><w:r><w:t>Paragraph A</w:t><w:tab/><w:t>Continued</w:t></w:r></w:p>" +
                    "<w:p><w:r><w:t>Paragraph B</w:t></w:r></w:p></w:body></w:document>");
            Check(DocumentText.Read(word)?.Content == "Paragraph A\tContinued\nParagraph B");

            string slides = Path.Combine(directory, "Slides.pptx");
            using (var file = File.Create(slides))
            using (var archive = new ZipArchive(file, ZipArchiveMode.Create))
            {
                const string office = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
                AddDocumentPart(archive, "ppt/presentation.xml",
                    "<p:presentation xmlns:p='http://schemas.openxmlformats.org/presentationml/2006/main' xmlns:r='" + office + "'>" +
                    "<p:sldIdLst><p:sldId r:id='second'/><p:sldId r:id='first'/></p:sldIdLst></p:presentation>");
                AddDocumentPart(archive, "ppt/_rels/presentation.xml.rels",
                    "<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'>" +
                    "<Relationship Id='first' Target='slides/slide1.xml' Type='" + office + "/slide'/>" +
                    "<Relationship Id='second' Target='slides/slide2.xml' Type='" + office + "/slide'/></Relationships>");
                const string label = "<a:p xmlns:a='http://schemas.openxmlformats.org/drawingml/2006/main'><a:r><a:t>{0}</a:t></a:r></a:p>";
                AddDocumentPart(archive, "ppt/slides/slide1.xml", string.Format(label, "Last visible slide"));
                AddDocumentPart(archive, "ppt/slides/slide2.xml", string.Format(label, "First visible slide"));
            }
            var text = DocumentText.Read(slides)?.Content;
            Check(text != null && text.StartsWith("First visible slide", StringComparison.Ordinal) && text.EndsWith("Last visible slide", StringComparison.Ordinal));
            Check(DocumentText.Read(Path.Combine(directory, "Image.pdf")) == null);
        });

        private static void AddDocumentPart(ZipArchive archive, string name, string xml)
        {
            using (var writer = new StreamWriter(archive.CreateEntry(name).Open())) writer.Write(xml);
        }

        private static void NearbyDocuments() => WithConfig((directory, store) =>
        {
            string current = Path.Combine(directory, "研究 - Paper.pdf");
            string notes = Path.Combine(directory, "Notes.md");
            foreach (string file in new[] { current, notes, Path.Combine(directory, "~$temp.docx"),
                Path.Combine(directory, ".hidden.txt"), Path.Combine(directory, "tool.exe") })
                File.WriteAllText(file, "fixture");
            Directory.CreateDirectory(Path.Combine(directory, "nested"));
            File.WriteAllText(Path.Combine(directory, "nested", "private.txt"), "fixture");
            Check(DocumentFile.PathFromTitle(current + " - Editor") == current);
            Check(DocumentFile.NameFromTitle("starlink.pdf \u200e- Drawboard PDF") == "starlink.pdf");
            Check(DocumentFile.PathFromTitle(Path.GetFileName(current) + " - Editor") == null);
            Check(DocumentFile.Nearby(current, current).SequenceEqual(new[] { current, notes }));
            Check(DocumentFile.Nearby(notes, current).SequenceEqual(new[] { notes, current }));
        });

        private static void SettingsRoundTrip() => WithConfig((directory, store) =>
        {
            var settings = new Settings { Ratio = .41, AutoSelect = false, Provider = "claude", DocumentPrompt = "",
                ProxyServer = "http://proxy.example.com:8080" };
            settings.Hotkeys["Capture"] = "";
            settings.Prompts["Explain"] = "Custom synthetic prompt";
            store.Save(settings);
            var saved = store.Load(out bool recovered);
            Check(!recovered && saved.Ratio == .41 && !saved.AutoSelect && saved.Provider == "claude" &&
                saved.Hotkeys["Capture"] == "" && saved.Prompts.Count == 1 && saved.DocumentPrompt == "" &&
                saved.ProxyServer == "http://proxy.example.com:8080");
            store.Save(saved);
            Check(File.Exists(Path.Combine(directory, "settings.json.bak")));
            File.WriteAllText(Path.Combine(directory, "settings.json"), "{\"Ratio\":0.33}");
            saved = store.Load(out recovered);
            Check(!recovered && saved.Ratio == .33 && saved.DocumentPrompt == null && saved.ProxyServer == null &&
                saved.ProxyPacUrl == null &&
                saved.AutoSelect && saved.Provider == "chatgpt" && saved.Hotkeys["Capture"] == "Alt+C");
        });

        private static void ProxyEndpoints()
        {
            Check(BrowserProxy.TryNormalize(" ", out var system) && system == null, "blank uses Windows settings");
            Check(BrowserProxy.TryNormalize(" http://proxy.example.com:8080 ", out var company) &&
                company == "http://proxy.example.com:8080", "HTTP :8080");
            Check(BrowserProxy.TryNormalize("127.0.0.1:7890", out var local) && local == "http://127.0.0.1:7890", "bare address");
            Check(BrowserProxy.TryNormalize("HTTPS://proxy.example.com:1/", out var tls) && tls == "https://proxy.example.com:1",
                "HTTPS port 1");
            Check(BrowserProxy.TryNormalize("socks5://[::1]:65535", out var socks) && socks == "socks5://[::1]:65535",
                "SOCKS5 IPv6 port 65535: " + socks);
            foreach (string invalid in new[] { "proxy.example.com", "host:0", "host:65536", "host:-1", "host:80/a",
                "file://host:80", "http://user:password@host:80", "host:80?x", "host:80#x",
                "host:80;direct://", "host:80 --no-proxy-server", "http://host%0a:80", "http://host:80\\bad",
                "socks5://[not-ipv6]:1080" })
                Check(!BrowserProxy.TryNormalize(invalid, out _), invalid);
        }

        private static void ProxyScripts()
        {
            Check(BrowserProxy.TryNormalizePac("", out var system) && system == null);
            Check(BrowserProxy.TryNormalizePac(" https://net.example.com/config/pac?id=3 ", out var script) &&
                script == "https://net.example.com/config/pac?id=3");
            Check(BrowserProxy.TryNormalizePac("http://[::1]:8090/wpad.dat", out _));
            foreach (string invalid in new[] { "file:///proxy.pac", "net.example.com/proxy.pac", "ftp://net.example.com/proxy.pac",
                "https://user:secret@net.example.com/proxy.pac", "https://net.example.com/proxy.pac#fragment",
                "https://net.example.com:0/proxy.pac", "https://net.example.com/a b", "https://net.example.com/a\"",
                "https://net.example.com/a --no-proxy-server" })
                Check(!BrowserProxy.TryNormalizePac(invalid, out _), invalid);
            WithConfig((directory, store) =>
            {
                store.Save(new Settings { ProxyPacUrl = script });
                var settings = store.Load(out bool recovered);
                Check(!recovered && settings.ProxyServer == null && settings.ProxyPacUrl == script);
            });
        }

        private static void UpgradeDirectory() => WithConfig((directory, unused) =>
        {
            string current = Path.Combine(directory, "AnyMargin");
            string previous = Path.Combine(directory, Program.LegacyName);
            Check(SettingsStore.ResolveDirectory(directory) == current && !Directory.Exists(current));
            var old = new SettingsStore(previous);
            old.Save(new Settings { Provider = "claude", Language = "zh-CN" });
            Directory.CreateDirectory(old.WebProfile);
            Check(SettingsStore.ResolveDirectory(directory) == current && !Directory.Exists(previous));
            var upgraded = new SettingsStore(current);
            Check(Directory.Exists(upgraded.WebProfile));
            Check(upgraded.Load(out bool recovered).Provider == "claude" && !recovered);
            old.Save(new Settings { Provider = "gemini" });
            Check(SettingsStore.ResolveDirectory(directory) == current);
            Check(upgraded.Load(out _).Provider == "claude" && old.Load(out _).Provider == "gemini");
        });

        private static void UpgradeStartup()
        {
            string previous = "\"" + @"C:\Old App\" + Program.LegacyName + ".exe\"";
            Check(Startup.IsPreviousCommand(previous));
            Check(Startup.IsPreviousCommand(previous.ToUpperInvariant()));
            Check(!Startup.IsPreviousCommand(null) && !Startup.IsPreviousCommand("\"AnyMargin.exe\""));
            Check(!Startup.IsPreviousCommand(previous + " --other"));
            Check(!Startup.IsPreviousCommand(previous.Replace(Program.LegacyName, "AnotherApp")));
        }

        private static void SettingsRecovery() => WithConfig((directory, store) =>
        {
            File.WriteAllText(Path.Combine(directory, "settings.json"), "{Not JSON");
            Check(store.Load(out bool recovered).Ratio == .30 && recovered);
            File.WriteAllText(Path.Combine(directory, "settings.json"), "{\"Debounce\":-2,\"Window\":[1,1,1,1]}");
            var settings = store.Load(out recovered);
            Check(!recovered && settings.Debounce == 80 && settings.Window == null);
        });

        private static void WithConfig(Action<string, SettingsStore> test)
        {
            string directory = Path.Combine(Path.GetTempPath(), "AnyMarginTests-" + Guid.NewGuid());
            Directory.CreateDirectory(directory);
            try { test(directory, new SettingsStore(directory)); }
            finally { Directory.Delete(directory, true); }
        }

        private static void Resources()
        {
            var english = new Strings("en");
            var chinese = new Strings("zh-CN");
            Check(english["App"] == "AnyMargin" && chinese["App"] == "AnyMargin");
            Check(english["Workspace"] == "AnyMargin" && chinese["Workspace"] == "AnyMargin");
            Check(english["Tagline"] == "A universal AI sidebar for the document readers and editors you already use.");
            Check(chinese["Tagline"] != english["Tagline"]);
            Check(typeof(MainWindow).Assembly.GetName().Name == "AnyMargin");
            Check(english["SignIn"] == "Sign in" && chinese["SignIn"] == "登录");
            Check(english["DefaultDocumentPrompt"] != chinese["DefaultDocumentPrompt"]);
            foreach (var action in Settings.Actions) Check(!string.IsNullOrWhiteSpace(english[action]) && !string.IsNullOrWhiteSpace(chinese[action]));
            foreach (var result in Enum.GetValues(typeof(ClipboardResult)).Cast<ClipboardResult>().Where(result => result != ClipboardResult.Captured))
                Check(!string.IsNullOrWhiteSpace(english["Clipboard" + result]) && !string.IsNullOrWhiteSpace(chinese["Clipboard" + result]));
        }

        private static void ProviderLogos()
        {
            foreach (bool dark in new[] { false, true })
            {
                var logos = ChatProvider.All.Select(provider => ProviderLogo.For(provider, dark)).ToArray();
                Check(logos.Distinct().Count() == ChatProvider.All.Count);
                Check(logos.All(logo => logo.IsFrozen && logo.Width > 0 && logo.Height > 0));
            }
        }

        private static void WelcomeLayout()
        {
            int signIns = 0, retries = 0, opened = 0, returned = 0;
            var view = new ProviderWelcome(new Strings("en"), false, SystemColors.WindowBrush,
                SystemColors.WindowTextBrush, SystemColors.GrayTextBrush, () => signIns++, () => retries++,
                () => opened++, () => returned++);
            var scroll = (ScrollViewer)view.Children[0];
            var group = (StackPanel)scroll.Content;
            var logo = (Image)group.Children[0];
            var button = group.Children.OfType<Button>().Single();
            foreach (var provider in ChatProvider.All)
            {
                view.ShowProvider(provider, ChatState.AwaitingSignIn);
                double previous = 0;
                foreach (var size in new[] { new Size(310, 380), new Size(647, 829), new Size(1200, 1400) })
                {
                    view.Measure(size);
                    view.Arrange(new Rect(size));
                    view.UpdateLayout();
                    Check(logo.ActualWidth > previous && logo.ActualWidth <= 225, "bounded responsive logo");
                    Check(Math.Abs(logo.ActualWidth / logo.ActualHeight - logo.Source.Width / logo.Source.Height) < .03);
                    Check(scroll.ScrollableHeight == 0 && button.ActualWidth <= size.Width && button.ActualHeight >= 38);
                    if (size.Width == 647) Check(logo.ActualHeight >= 145 && button.ActualWidth >= 200);
                    previous = logo.ActualWidth;
                }
                Check(button.Visibility == Visibility.Visible && (string)button.Content == "Sign in");
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                view.ShowProvider(provider, ChatState.Loading);
                Check(button.Visibility == Visibility.Collapsed);
                view.ShowProvider(provider, ChatState.RuntimeError, "WebStartupTimeout", "Timeout");
                Check(button.Visibility == Visibility.Visible && (string)button.Content == "Retry");
                Check(group.Children.OfType<TextBlock>().Any(element => element.Visibility == Visibility.Visible &&
                    element.Text.StartsWith("The embedded browser took too long to start.", StringComparison.Ordinal)));
                view.ShowProvider(provider, ChatState.NetworkError, "WebOpeningTimeout", "Timeout", "WebSystemProxy");
                Check(button.Visibility == Visibility.Visible && (string)button.Content == "Retry");
                Check(group.Children.OfType<TextBlock>().Any(element => element.Visibility == Visibility.Visible &&
                    element.Text.StartsWith("The site took too long to respond.", StringComparison.Ordinal)));
                view.ShowProvider(provider, ChatState.NetworkError, null, "net::ERR_TUNNEL_CONNECTION_FAILED", "WebPacProxy");
                Check(group.Children.OfType<TextBlock>().Any(element => element.Visibility == Visibility.Visible &&
                    element.Text == "Proxy script (PAC) · net::ERR_TUNNEL_CONNECTION_FAILED"));
                Check(button.Visibility == Visibility.Visible && (string)button.Content == "Retry");
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                view.ShowProvider(provider, ChatState.NetworkError, "WebNetworkLoginRedirect",
                    "BlockedRedirect · https://sso.example.com", "WebSystemProxy", true);
                Check(button.Visibility == Visibility.Visible && (string)button.Content == "Open sign-in page");
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                view.ShowProvider(provider, ChatState.NetworkError, "WebNetworkLoginRedirect",
                    "BlockedRedirect · http://portal.example.com", "WebSystemProxy", true, true);
                Check(button.Visibility == Visibility.Visible && (string)button.Content == "Check sign-in and return");
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                view.ShowProvider(provider, ChatState.AwaitingSignIn);
                Check(!group.Children.OfType<TextBlock>().Any(element => element.Text.Contains("ERR_TUNNEL")));
            }
            Check(signIns == ChatProvider.All.Count && retries == ChatProvider.All.Count &&
                opened == ChatProvider.All.Count && returned == ChatProvider.All.Count);
        }

        private static void NetworkLoginOrigin()
        {
            var target = NetworkLoginTarget.Parse("https://sso.example.com:8443/entry?ticket=synthetic#secret");
            Check(NetworkLoginTarget.Origin(target) == "https://sso.example.com:8443");
            Check(NetworkLoginTarget.Origin(NetworkLoginTarget.Parse("http://portal.example.com/auth")) == "http://portal.example.com");
            Check(NetworkLoginTarget.Parse("https://id.example.com:443/callback") != null);
            foreach (var invalid in new[] { "file:///test", "javascript:alert(0)", "https://test@sso.example.com/",
                "https://localhost:8080/", "https://127.0.0.1/", "https://[::1]/", "https:/host.example/",
                "https://sso.example.com:0/", "https://sso.example.com\\other/" })
                Check(NetworkLoginTarget.Parse(invalid) == null, invalid);
        }

        private static void ExternalSignInHandoff()
        {
            var handoff = new ExternalLoginHandoff();
            Check(!handoff.Observe(false) && !handoff.Observe(true));
            handoff.Begin();
            Check(handoff.Waiting && !handoff.Observe(true));
            Check(!handoff.Observe(false) && !handoff.Observe(false));
            Check(handoff.Observe(true) && !handoff.Observe(true));
            Check(!handoff.Observe(false) && !handoff.Observe(true));
            handoff.Clear();
            Check(!handoff.Waiting && !handoff.Observe(true));
            handoff.Begin();
            Check(!handoff.Observe(false) && handoff.Observe(true));
        }

        private static void HotkeySyntax()
        {
            Check(Hotkeys.TryParse("Ctrl+Shift+F8", out uint mods, out uint key) && mods == 6 && key == 119);
            Check(Hotkeys.TryParse("alt+c", out mods, out key) && mods == 1 && key == 67);
            Check(!Hotkeys.TryParse("Alt+Alt+C", out mods, out key));
            Check(!Hotkeys.TryParse("C", out mods, out key));
            Check(!Hotkeys.TryParse("Shift+F25", out mods, out key));
        }

        private static void OwnerlessClipboardScope()
        {
            Check(ClipboardTransfer.CanUseOwnerlessCopy(true, 35, 34, false, 200));
            Check(!ClipboardTransfer.CanUseOwnerlessCopy(false, 35, 34, false, 200));
            Check(!ClipboardTransfer.CanUseOwnerlessCopy(true, 34, 34, false, 200));
            Check(!ClipboardTransfer.CanUseOwnerlessCopy(true, 35, 34, true, 200));
            Check(!ClipboardTransfer.CanUseOwnerlessCopy(true, 35, 34, false, 851));
        }

        private static void Geometry()
        {
            var work = new Native.Rect(-1920, 0, 1920, 1040);
            var tiled = Layout.Calculate(work, work, .30, 1.5, true);
            Check(tiled.Panel.Width == 576 && tiled.Reader.Left == -1920);
            Check(tiled.Panel.Right == work.Right && tiled.Panel.Bottom == work.Bottom);
            Check(tiled.Reader.Right == tiled.Panel.Left && tiled.Reader.Top == tiled.Panel.Top);
            Check(tiled.Header.Height == 63 && tiled.Header.Bottom == tiled.Reader.Top && tiled.Header.Width == work.Width);
            var partial = Layout.Calculate(work, new Native.Rect(-300, 500, 300, 300), .30, 1, false);
            Check(partial.Panel.Right <= work.Right && partial.Panel.Bottom <= work.Bottom);
            var small = Layout.Resize(work, work, -1, -1, 300, 200, 1.5);
            Check(small.Left == work.Left + 300 && small.Top == 200 && small.Right == work.Right && small.Bottom == work.Bottom);
            var minimum = Layout.Resize(small, work, 1, 1, -5000, -5000, 1.5);
            Check(minimum.Width == 885 && minimum.Height == 540 && minimum.Left == small.Left && minimum.Top == small.Top);
            Check(Layout.Resize(small, work, -1, -1, -5000, -5000, 1.5).Equals(work));
        }

        private static void WebNavigation()
        {
            Check(ChatHost.Address == "https://chatgpt.com/");
            Check(ChatHost.LoginAddress == "https://chatgpt.com/auth/login");
            Check(ChatHost.AllowedNavigation("https://auth.openai.com/"));
            Check(ChatHost.AllowedNavigation("https://accounts.google.com/"));
            Check(ChatHost.AllowedNavigation("about:blank"));
            Check(!ChatHost.AllowedNavigation("https://user@example.com/"));
            Check(!ChatHost.AllowedNavigation("http://chatgpt.com/"));
            Check(!ChatHost.AllowedNavigation("file:///C:/Users/file.pdf"));
            Check(!ChatHost.AllowedNavigation("javascript:alert(1)"));
            Check(ChatComposer.IsOfficialPage("https://chatgpt.com/c/fixture"));
            Check(!ChatComposer.IsOfficialPage("https://chatgpt.com.evil.example/"));
            Check(!ChatComposer.IsOfficialPage("https://chatgpt.com/auth/login"));
            Check(!ChatComposer.IsOfficialPage("https://chatgpt.com:8443/"));
            Check(ChatProvider.All.Count == 4 && ChatProvider.Find("unknown") == ChatProvider.ChatGPT);
            foreach (var provider in ChatProvider.All)
            {
                Check(provider.IsOfficialPage(provider.Address) && provider.AllowsNavigation(provider.LoginAddress));
                Check(!provider.IsOfficialPage(provider.Origin + "/settings") && !provider.IsOfficialPage(provider.Origin + "/login"));
                Check(!provider.AllowsNavigation(provider.Origin + ".invalid/") && !provider.AllowsNavigation(provider.Origin + ":444/"));
                Check(!provider.IsOfficialPage("https://accounts.google.com/"));
            }
            Check(ChatProvider.Gemini.AllowsNavigation("https://accounts.google.com/ServiceLogin"));
        }

        private static void ReaderThemeDetection()
        {
            Check(ReaderTheme.ChromeVote(0x002c2823) < 0);
            Check(ReaderTheme.ChromeVote(0x00f0f3f3) > 0);
            Check(ReaderTheme.ChromeVote(0x00e00000) == 0 && ReaderTheme.ChromeVote(uint.MaxValue) == 0);
            Check(ReaderTheme.Decide(17, 6) == true && ReaderTheme.Decide(6, 17) == false);
            Check(ReaderTheme.Decide(10, 10) == null && ReaderTheme.Decide(6, 1) == null);
        }

        private static void ClipboardFormats()
        {
            var screenshots = new uint[] { 2, 8, 17 }.Concat(new[] { "DataObject", "Ole Private Data", "WeChatScreenshotFormat",
                "application/x-capturer-status", "image/png", "image/bmp", "image/jpeg", "image/x-xpixmap" }
                .Select(RegisterClipboardFormat)).ToArray();
            Check(ClipboardTransfer.HasFlatScreenshotFormats(screenshots), "screenshot and OLE envelope recognized");
            Check(!ClipboardTransfer.HasFlatScreenshotFormats(screenshots.Concat(new[] { RegisterClipboardFormat("FileContents") }).ToArray()),
                "a virtual file must not be mistaken for a flat screenshot");
            Check(!ClipboardTransfer.HasFlatScreenshotFormats(screenshots.Where(format => format != RegisterClipboardFormat("WeChatScreenshotFormat")).ToArray()));

            foreach (var name in new[] { "Chromium Web Custom MIME Data Format", "Chromium internal source RFH token",
                "Chromium internal source URL", "HTML Format", "image/png", "AnyMargin.Test.CustomFormat" })
            {
                uint format = RegisterClipboardFormat(name);
                Check(ClipboardTransfer.SupportsSnapshotFormat(format), name);
                var entry = new FORMATETC { cfFormat = unchecked((short)format), dwAspect = DVASPECT.DVASPECT_CONTENT,
                    lindex = -1, tymed = TYMED.TYMED_HGLOBAL };
                Check(ClipboardTransfer.CanFlattenOleFormat(entry), name);
                entry.tymed = TYMED.TYMED_ISTREAM;
                Check(!ClipboardTransfer.CanFlattenOleFormat(entry), "streams need the original provider");
                entry.tymed = TYMED.TYMED_HGLOBAL;
                entry.lindex = 0;
                Check(!ClipboardTransfer.CanFlattenOleFormat(entry), "indexed formats need the original provider");
            }
            foreach (uint format in new uint[] { 0, 0x80, 0x200, 0x300, RegisterClipboardFormat("FileContents"),
                RegisterClipboardFormat("DataObject"), RegisterClipboardFormat("Ole Private Data") })
                Check(!ClipboardTransfer.SupportsSnapshotFormat(format), "unsafe direct replay for format " + format);
        }

        private static void ClipboardPayload()
        {
            var expected = new byte[] { 0, 31, 0, 255, 9, 4, 128, 44 };
            uint format = RegisterClipboardFormat("AnyMargin.Test.CustomFormat");
            IntPtr original = GlobalAlloc(0x42, (UIntPtr)expected.Length);
            Check(original != IntPtr.Zero);
            IntPtr copy = IntPtr.Zero;
            try
            {
                IntPtr address = GlobalLock(original);
                Check(address != IntPtr.Zero);
                try { Marshal.Copy(expected, 0, address, expected.Length); }
                finally { GlobalUnlock(original); }
                ulong tooSmall = 1;
                Check(ClipboardTransfer.DuplicateFormatData(format, original, ref tooSmall) == IntPtr.Zero && tooSmall == 1);
                ulong budget = 4096;
                copy = ClipboardTransfer.DuplicateFormatData(format, original, ref budget);
                Check(copy != IntPtr.Zero && copy != original && budget <= 4096UL - (ulong)expected.Length);
                address = GlobalLock(copy);
                Check(address != IntPtr.Zero);
                var actual = new byte[expected.Length];
                try { Marshal.Copy(address, actual, 0, actual.Length); }
                finally { GlobalUnlock(copy); }
                Check(actual.SequenceEqual(expected));
            }
            finally
            {
                if (copy != IntPtr.Zero) GlobalFree(copy);
                GlobalFree(original);
            }
        }

        [DllImport("user32", CharSet = CharSet.Unicode)]
        private static extern uint RegisterClipboardFormat(string name);
        [DllImport("kernel32")] private static extern IntPtr GlobalAlloc(uint flags, UIntPtr size);
        [DllImport("kernel32")] private static extern IntPtr GlobalLock(IntPtr handle);
        [DllImport("kernel32")] private static extern bool GlobalUnlock(IntPtr handle);
        [DllImport("kernel32")] private static extern IntPtr GlobalFree(IntPtr handle);
        [DllImport("kernel32")] private static extern UIntPtr GlobalSize(IntPtr handle);
        [DllImport("user32")] private static extern bool OpenClipboard(IntPtr owner);
        [DllImport("user32")] private static extern bool CloseClipboard();
        [DllImport("user32")] private static extern uint EnumClipboardFormats(uint previous);
        [DllImport("user32")] private static extern IntPtr GetClipboardData(uint format);

        private static async Task Desktop(Window panel, bool clipboard, bool composer, bool clipboardComposerOnly)
        {
            var handle = new WindowInteropHelper(panel).Handle;
            var fixtureStart = new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, "--fixture") { UseShellExecute = false };
            fixtureStart.EnvironmentVariables["ANYMARGIN_FIXTURE_CONTROLLER"] = Native.GetCurrentProcessId().ToString();
            using (var process = Process.Start(fixtureStart))
            {
                try
                {
                    await Until(() => { process.Refresh(); return process.MainWindowHandle != IntPtr.Zero; }, "fixture window");
                    var external = process.MainWindowHandle;
                    var bound = new ReaderWindow(external, (uint)process.Id, Native.Title(external), ReaderAdapters.Generic);
                    if (clipboardComposerOnly)
                    {
                        await VerifyCaptureInsertion(bound, clipboardOnly: true);
                        return;
                    }
                    Check(ReaderCloseVisible(external), "standalone reader has a visible close button");
                    using (var docking = new Docking(handle, panel.Dispatcher) { Ratio = .30 })
                    {
                        docking.BindReader(bound);
                        await Until(() => SideBySide(external, handle), "first dock");
                        Check(ReaderCloseVisible(external), "the reader keeps its native title bar when docked");
                        Pass("real cross-process dock");
                        await VerifySplit(docking, external, handle);
                        await VerifyDragCollapse(docking, external, handle);
                        Native.ShowWindowAsync(external, 6);
                        await Until(() => !Native.IsWindowVisible(handle), "synchronized minimize");
                        Native.ShowWindowAsync(external, 9);
                        await Until(() => Native.IsWindowVisible(handle) && SideBySide(external, handle), "synchronized restore");
                        Pass("minimize and restore tracked");
                        SetForegroundWindow(external);
                        if (!bound.IsForeground) Console.WriteLine("Activate the synthetic reader test window to continue.");
                        await Until(() => bound.IsForeground || SetForegroundWindow(external) && bound.IsForeground,
                            "reader foreground", 12000);
                        bool? sampledTheme = ReaderTheme.Sample(bound);
                        if (sampledTheme.HasValue)
                        {
                            Check(sampledTheme.Value, "visible dark reader toolbar was classified as dark");
                            Pass("foreground reader toolbar is measured from real screen pixels");
                        }
                        else Console.WriteLine("SKIP foreground toolbar color capture unavailable on this desktop");
                        using (var automation = new Selection(panel.Dispatcher))
                        {
                            automation.Observe(bound);
                            var read = await automation.Get(bound, true);
                            Check(read.Kind == SelectionKind.Text && read.Text == Sample,
                                "UI Automation selection mismatch: " + read.Kind);
                            Pass("cross-process UI Automation returns selected text");
                            automation.Observe(null);
                        }
                        if (clipboard)
                        {
                            // The production path checks and preserves the current clipboard. This test
                            // cannot force the clipboard to be empty or overwrite a rich clipboard.
                            uint before = ClipboardTransfer.GetClipboardSequenceNumber();
                            var capture = await ClipboardTransfer.Capture(handle, bound);
                            if (capture.Item1 == ClipboardResult.Protected)
                            {
                                Check(ClipboardTransfer.GetClipboardSequenceNumber() == before);
                                Pass("protected clipboard left untouched");
                                Console.WriteLine("SKIP clipboard copy and restore needs readable, supported clipboard data");
                            }
                            else
                            {
                                Check(capture.Item1 == ClipboardResult.Captured && capture.Item2 == Sample,
                                    "clipboard result: " + capture.Item1);
                                Pass("clipboard copy and restore transaction");
                            }
                        }
                        TestHotkeyRegistration(handle);
                        docking.Toggle();
                        await Until(() => !Native.IsWindowVisible(handle), "collapse");
                        Check(ReaderCloseVisible(external), "reader title bar remains visible while the workspace is hidden");
                        docking.Toggle();
                        await Until(() => Native.IsWindowVisible(handle) && SideBySide(external, handle), "expand");
                        Check(ReaderCloseVisible(external), "reader title bar remains visible after redocking");
                        Pass("collapse and re-expand");
                    }
                    Check(ReaderCloseVisible(external), "reader title bar remains visible when detached");
                    Pass("the reader keeps its native title bar through docking, hiding and detaching");
                    if (composer)
                    {
                        await VerifyCaptureInsertion(bound);
                        if (clipboard) await VerifyCaptureInsertion(bound, clipboardOnly: true);
                    }
                    await VerifyWorkspaceChrome(bound);
                    await VerifyReaderLaunch();
                }
                finally
                {
                    if (!process.HasExited)
                    {
                        process.CloseMainWindow();
                        if (!process.WaitForExit(2500)) process.Kill();
                    }
                }
            }
        }

        private static async Task VerifyCaptureInsertion(ReaderWindow reader, bool clipboardOnly = false)
        {
            string directory = Path.Combine(Path.GetTempPath(), "AnyMarginCapture-" + Guid.NewGuid());
            var store = new SettingsStore(directory);
            var configuration = new Settings { Provider = clipboardOnly ? ChatProvider.Gemini.Id : ChatProvider.ChatGPT.Id };
            configuration.Hotkeys["Capture"] = "Ctrl+Alt+Shift+F23";
            store.Save(configuration);
            var workspace = new MainWindow(store);
            try
            {
                workspace.Show();
                var right = new WindowInteropHelper(workspace).Handle;
                Check(await workspace.LoadOfflineComposerFixture(), "offline composer fixture is ready");
                await Until(() => Native.GetForegroundWindow() == right || workspace.Activate() || clipboardOnly && reader.IsForeground,
                    "the reader fixture or test workspace owns foreground activation");
                workspace.BindReader(reader);
                await Until(() => SideBySide(reader.Handle, right), "capture workspace is docked");
                if (Native.ProcessId(Native.GetForegroundWindow()) == Native.GetCurrentProcessId())
                    AllowSetForegroundWindow(reader.ProcessId);
                Check(PostMessage(reader.Handle, SelectFixtureText, clipboardOnly ? new IntPtr(1) : IntPtr.Zero, IntPtr.Zero),
                    "ask the fixture to refresh its synthetic selection after changing focus");
                await Until(() => reader.IsForeground || SetForegroundWindow(reader.Handle) && reader.IsForeground,
                    "reader focus before inserting selection");
                using (var probe = new Selection(workspace.Dispatcher))
                {
                    SelectionResult result = null;
                    for (int attempt = 0; attempt < 8; attempt++)
                    {
                        // Cross-process docking can affect the fixture's keyboard focus after its first selection.
                        if (attempt != 0)
                        {
                            if (Native.ProcessId(Native.GetForegroundWindow()) == Native.GetCurrentProcessId())
                                AllowSetForegroundWindow(reader.ProcessId);
                            PostMessage(reader.Handle, SelectFixtureText, clipboardOnly ? new IntPtr(1) : IntPtr.Zero, IntPtr.Zero);
                            await Task.Delay(125);
                        }
                        result = await probe.Get(reader, true);
                        if (clipboardOnly ? result.Kind == SelectionKind.NoProvider :
                            result.Kind == SelectionKind.Text && result.Text == Sample) break;
                    }
                    Check(clipboardOnly ? result?.Kind == SelectionKind.NoProvider :
                        result?.Kind == SelectionKind.Text && result.Text == Sample,
                        "the fixture returned " + result?.Kind + " with " + (result?.Text?.Length ?? 0) + " characters");
                }
                var original = clipboardOnly ? ClipboardFingerprint() : null;
                uint originalSequence = ClipboardTransfer.GetClipboardSequenceNumber();
                if (!clipboardOnly)
                    await Until(() => Native.GetForegroundWindow() == right || workspace.Activate() &&
                        Native.GetForegroundWindow() == right, "workspace focus before shortcut returns to the bound reader");
                int shortcutId = Array.IndexOf(Settings.Actions, "Capture") + 1;
                Check(PostMessage(right, 0x0312, new IntPtr(shortcutId), IntPtr.Zero),
                    "deliver the registered shortcut through its Windows message handler");
                await Until(() => workspace.CaptureDiagnostic == "InsertedIntoChat" ||
                    workspace.CaptureDiagnostic == "InsertedClipboardNotRestored" ||
                    workspace.CaptureDiagnostic == "ClipboardProtected" || workspace.CaptureDiagnostic == "ClipboardBusy",
                    "shortcut finished through the reader and draft");
                if (workspace.CaptureDiagnostic == "ClipboardProtected" || workspace.CaptureDiagnostic == "ClipboardBusy")
                {
                    Check(ClipboardTransfer.GetClipboardSequenceNumber() == originalSequence && await workspace.OfflineComposerHasDraft(""),
                        "a blocked clipboard was changed or affected the composer");
                    Console.WriteLine("SKIP selection-to-composer fallback because the original clipboard is protected or busy; it was left untouched");
                    return;
                }
                Check(await workspace.OfflineComposerHasDraft(clipboardOnly ? ClipboardSample : Sample),
                    "capturing into the draft returned " + workspace.CaptureDiagnostic);
                if (clipboardOnly)
                {
                    Check(workspace.CaptureDiagnostic == "InsertedIntoChat", "clipboard insertion or restoration was incomplete");
                    var restored = ClipboardFingerprint();
                    if (original == null || restored == null)
                        Console.WriteLine("SKIP clipboard fingerprint comparison because Windows could not reopen it");
                    else
                    {
                        Check(original.Item1.SequenceEqual(restored.Item1), "original clipboard formats were not preserved");
                        if (original.Item2 != null)
                            Check(restored.Item2 != null && original.Item2.SequenceEqual(restored.Item2), "original clipboard text was not preserved");
                        Pass("clipboard format set and readable text fingerprint survived insertion");
                    }
                    Pass("the capture action inserts a fresh ownerless clipboard copy into the offline Gemini draft");
                }
                else Pass("the registered shortcut returns from the workspace to the reader and inserts the cross-process selection");
            }
            finally
            {
                workspace.Close();
                await RemoveFixtureProfile(directory);
            }
        }

        private static Tuple<uint[], byte[]> ClipboardFingerprint()
        {
            const uint unicodeText = 13;
            if (!OpenClipboard(IntPtr.Zero)) return null;
            try
            {
                var formats = new List<uint>();
                for (uint format = EnumClipboardFormats(0); format != 0; format = EnumClipboardFormats(format))
                    if (ClipboardTransfer.SupportsSnapshotFormat(format)) formats.Add(format);

                // Compare a bounded in-memory digest. Never log or retain a user's clipboard text.
                var value = formats.Contains(unicodeText) ? GetClipboardData(unicodeText) : IntPtr.Zero;
                byte[] digest = null;
                ulong length = value == IntPtr.Zero ? 0 : GlobalSize(value).ToUInt64();
                if (length >= 2 && length <= 65536)
                {
                    IntPtr pinned = GlobalLock(value);
                    if (pinned != IntPtr.Zero)
                    {
                        try
                        {
                            var bytes = new byte[(int)length];
                            Marshal.Copy(pinned, bytes, 0, bytes.Length);
                            int end = 0;
                            while (end + 1 < bytes.Length && (bytes[end] != 0 || bytes[end + 1] != 0)) end += 2;
                            using (var hash = SHA256.Create()) digest = hash.ComputeHash(bytes, 0, end);
                        }
                        finally { GlobalUnlock(value); }
                    }
                }
                return Tuple.Create(formats.OrderBy(format => format).ToArray(), digest);
            }
            finally { CloseClipboard(); }
        }

        private static async Task VerifyReaderLaunch()
        {
            string current = Assembly.GetEntryAssembly().Location;
            string fixture = Path.Combine(Path.GetDirectoryName(current), "AnyMargin.ReaderFixture.exe");
            File.Copy(current, fixture, true);
            string directory = Path.Combine(Path.GetTempPath(), "AnyMarginReaderLaunch-" + Guid.NewGuid());
            MainWindow workspace = null;
            Process launched = null;
            try
            {
                Check(ReaderLauncher.Installed().All(item => !string.IsNullOrWhiteSpace(item.Name)));
                var app = new ReaderApplication("Synthetic PDF reader", fixture);
                const string focusScope = "ANYMARGIN_FIXTURE_CONTROLLER";
                string previous = Environment.GetEnvironmentVariable(focusScope);
                ReaderWindow reader;
                Environment.SetEnvironmentVariable(focusScope, Native.GetCurrentProcessId().ToString());
                try { reader = await app.Open(null, CancellationToken.None); }
                finally { Environment.SetEnvironmentVariable(focusScope, previous); }
                Check(reader != null && reader.Adapter == ReaderAdapters.Launched, "the executable did not open a reader window");
                launched = Process.GetProcessById((int)reader.ProcessId);
                bool originalTopmost = Native.IsTopmost(reader.Handle);
                var originalBorder = Native.ReadBorder(reader.Handle);
                var picker = new ReaderPicker(new Strings("en"));
                picker.ContentRendered += (sender, args) => picker.Close();
                Check(picker.ShowDialog() != true && picker.SelectedReader == null);
                Pass("startup reader chooser can close without accepting a reader");
                workspace = new MainWindow(new SettingsStore(directory), reader);
                workspace.Show();
                var right = new WindowInteropHelper(workspace).Handle;
                await Until(() => SideBySide(reader.Handle, right), "newly launched reader and sidebar docked");
                Check(Native.IsTopmost(reader.Handle) == originalTopmost && !Native.IsTopmost(right));
                Pass("launching a reader docks both panes at the exact seam");
                if (originalBorder.HasValue)
                {
                    Check(Native.ReadBorder(reader.Handle) == Native.NoBorder, "reader outline suppressed");
                    Check(Native.ReadBorder(right) == Native.NoBorder, "sidebar outline suppressed");
                    Check(Native.ReadBorder(new WindowInteropHelper(workspace.WorkspaceHeader).Handle) == Native.NoBorder,
                        "header outline suppressed");
                    Pass("all three native outlines are suppressed while docked");
                }
                await VerifyNormalWindowOrdering(workspace, reader.Handle, right);
                workspace.Close();
                workspace = null;
                Check(Native.IsTopmost(reader.Handle) == originalTopmost);
                Check(Native.ReadBorder(reader.Handle) == originalBorder, "reader border preference restored");
            }
            finally
            {
                workspace?.Close();
                if (launched != null)
                {
                    using (launched)
                    {
                        if (!launched.HasExited)
                        {
                            launched.CloseMainWindow();
                            if (!launched.WaitForExit(2500)) launched.Kill();
                        }
                    }
                }
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
            }
        }

        private static async Task RemoveFixtureProfile(string directory)
        {
            const int attempts = 32;
            for (int attempt = 1; attempt <= attempts && Directory.Exists(directory); attempt++)
            {
                try { Directory.Delete(directory, true); }
                catch (IOException) when (attempt < attempts) { await Task.Delay(250); }
            }
        }

        private static async Task VerifyNormalWindowOrdering(MainWindow workspace, IntPtr reader, IntPtr sidebar)
        {
            var other = new Window
            {
                Title = "Unrelated application test",
                Width = 550,
                Height = 380,
                Content = new TextBlock { Text = "Independent foreground window" }
            };
            try
            {
                var header = workspace.WorkspaceHeader;
                IntPtr caption = new WindowInteropHelper(header).Handle;
                other.Show();
                var outside = new WindowInteropHelper(other).Handle;
                await Until(() => Native.GetForegroundWindow() == outside || other.Activate() && Native.GetForegroundWindow() == outside,
                    "unrelated application acquires focus");
                await Until(() => IsAbove(outside, reader) && IsAbove(outside, sidebar) && IsAbove(outside, caption),
                    "unrelated window can cover all workspace surfaces");
                await Until(() => Native.GetForegroundWindow() == sidebar || workspace.Activate() && Native.GetForegroundWindow() == sidebar,
                    "sidebar acquires focus");
                await Until(() => IsAbove(reader, outside) && IsAbove(caption, outside),
                    "activating the sidebar brings the reader along");
                await Until(() => (Native.GetForegroundWindow() == outside || other.Activate() && Native.GetForegroundWindow() == outside) &&
                    IsAbove(outside, sidebar), "switch away again");
                await Until(() => Native.GetForegroundWindow() == reader || SetForegroundWindow(reader) && Native.GetForegroundWindow() == reader,
                    "reader acquires focus");
                await Until(() => IsAbove(sidebar, outside) && IsAbove(caption, outside),
                    "activating the reader brings the sidebar along");
                Check(!Native.IsTopmost(reader) && !Native.IsTopmost(sidebar) && !Native.IsTopmost(caption),
                    "Reader, sidebar and title bar stay in the ordinary window band");
                Pass("other applications can cover the workspace and activating either pane brings both forward");
            }
            finally { other.Close(); }
        }

        private static bool IsAbove(IntPtr above, IntPtr below)
        {
            for (var window = GetWindow(below, 3); window != IntPtr.Zero; window = GetWindow(window, 3))
                if (window == above) return true;
            return false;
        }

        [DllImport("user32")]
        private static extern IntPtr GetWindow(IntPtr hwnd, uint command);

        [StructLayout(LayoutKind.Sequential)]
        private struct TitleBarInfo
        {
            internal uint Size;
            internal Native.Rect Bounds;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)] internal uint[] States;
        }

        [DllImport("user32")]
        private static extern bool GetTitleBarInfo(IntPtr hwnd, ref TitleBarInfo info);

        private static bool ReaderCloseVisible(IntPtr hwnd)
        {
            var info = new TitleBarInfo { Size = (uint)Marshal.SizeOf(typeof(TitleBarInfo)), States = new uint[6] };
            Check(GetTitleBarInfo(hwnd, ref info), "the fixture exposes native title bar state");
            const uint notVisible = 0x8000 | 0x10000;
            return (info.States[5] & notVisible) == 0;
        }

        private static async Task VerifyWorkspaceChrome(ReaderWindow reader)
        {
            var directory = Path.Combine(Path.GetTempPath(), "AnyMarginWorkspaceTests-" + Guid.NewGuid());
            var sidebar = new MainWindow(new SettingsStore(directory));
            try
            {
                sidebar.Show();
                sidebar.BindReader(reader);
                Window header = null;
                await Until(() =>
                {
                    header = sidebar.WorkspaceHeader;
                    return header?.IsVisible == true;
                }, "shared workspace caption");
                var headerHwnd = new WindowInteropHelper(header).Handle;
                var sideHwnd = new WindowInteropHelper(sidebar).Handle;
                await Until(() =>
                {
                    if (!Native.GetVisibleBounds(headerHwnd, out var title) || !Native.GetVisibleBounds(sideHwnd, out var side) ||
                        !Native.GetVisibleBounds(reader.Handle, out var document)) return false;
                    return title.Left == document.Left && title.Right == side.Right &&
                        Math.Abs(title.Bottom - document.Top) < 4 && SideBySide(reader.Handle, sideHwnd);
                }, "caption spans the reader and embedded sidebar");
                var size = ((DockPanel)header.Content).Children.OfType<StackPanel>().First().Children.OfType<Button>()
                    .Single(button => System.Windows.Automation.AutomationProperties.GetAutomationId(button) == "workspace-size-toggle");
                var dock = (Docking)typeof(MainWindow).GetField("docking", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(sidebar);
                var full = dock.Bounds;
                size.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Until(() => !dock.Maximized && dock.Bounds.Width < full.Width && SideBySide(reader.Handle, sideHwnd),
                    "restore both panes with the caption button");
                var smaller = dock.Bounds;
                var edges = (List<Window>)typeof(MainWindow).GetField("resizeEdges", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(sidebar);
                var handles = edges.Select(edge => new WindowInteropHelper(edge).Handle).ToArray();
                int centerX = smaller.Left + smaller.Width / 2, centerY = smaller.Top + smaller.Height / 2;
                var points = new[]
                {
                    new Native.Point { X = centerX, Y = smaller.Top + 1 },
                    new Native.Point { X = centerX, Y = smaller.Bottom - 2 },
                    new Native.Point { X = smaller.Left + 1, Y = centerY },
                    new Native.Point { X = smaller.Right - 2, Y = centerY },
                    new Native.Point { X = smaller.Left + 1, Y = smaller.Top + 1 },
                    new Native.Point { X = smaller.Right - 2, Y = smaller.Top + 1 },
                    new Native.Point { X = smaller.Left + 1, Y = smaller.Bottom - 2 },
                    new Native.Point { X = smaller.Right - 2, Y = smaller.Bottom - 2 }
                };
                // Isolate hit testing from unrelated foreground windows on a shared test desktop.
                foreach (var edge in edges) edge.Topmost = true;
                try
                {
                    await Until(() => points.All(point => handles.Contains(Native.WindowFromPoint(point))),
                        "the outer frame receives pointer input across both processes and corners");
                }
                finally { foreach (var edge in edges) edge.Topmost = false; }
                var resized = Layout.Resize(smaller, full, -1, -1, -35, -35, dock.Scale);
                dock.ResizeWorkspace(resized);
                await Until(() => dock.Bounds.Equals(resized) && Native.GetVisibleBounds(reader.Handle, out var left) &&
                    left.Left == resized.Left && SideBySide(reader.Handle, sideHwnd), "resize both panes from the top left");
                smaller = resized;
                size.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Until(() => dock.Maximized && dock.Bounds.Equals(full) && SideBySide(reader.Handle, sideHwnd),
                    "maximize the whole workspace");
                size.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Until(() => dock.Bounds.Equals(smaller) && SideBySide(reader.Handle, sideHwnd), "restore previous bounds");
                size.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Until(() => dock.Maximized && SideBySide(reader.Handle, sideHwnd), "return to maximized layout");
                Pass("maximize and restore preserve the workspace and sidebar seam");
                await VerifyNativeSplitGuide(sidebar, reader.Handle, sideHwnd);
                Native.ShowWindowAsync(reader.Handle, 6);
                await Until(() => !header.IsVisible, "workspace caption follows minimize");
                Native.ShowWindowAsync(reader.Handle, 9);
                await Until(() => header.IsVisible && SideBySide(reader.Handle, sideHwnd), "workspace caption follows restore");
                Pass("production shared title bar spans both panes and follows reader state");
                await VerifySidebarButton(header, reader.Handle, sideHwnd);
                await VerifyDocumentTabSwitch(sidebar, header, sideHwnd, reader, directory);
                await VerifyReaderSwitch(sidebar, header, sideHwnd);
            }
            finally
            {
                sidebar.Close();
                await RemoveFixtureProfile(directory);
            }
        }

        private static async Task VerifyDocumentTabSwitch(MainWindow workspace, Window header, IntPtr sidebar,
            ReaderWindow window, string directory)
        {
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, window.Title);
            File.WriteAllText(path, "Synthetic document");
            var document = DocumentFile.FromSelection(path);
            Check(document != null);
            var reader = new ReaderWindow(window.Handle, window.ProcessId, window.Title, ReaderAdapters.Launched, document);
            var scoped = new ReaderWindow(window.Handle, window.ProcessId, window.Title, ReaderAdapters.Generic, document);
            workspace.BindReader(reader);
            Check(scoped.IsCurrent && reader.DocumentPath == path, "the document opened by AnyMargin has its confirmed path");
            Check(PostMessage(window.Handle, SelectFixtureTab, new IntPtr(1), IntPtr.Zero));
            await Until(() => Native.Title(window.Handle) == "Other.pdf" && header.IsVisible &&
                SideBySide(window.Handle, sidebar) && reader.IsCurrent, "the second document tab stays docked");
            Check(!scoped.IsCurrent, "manually scoped windows still require the same document");
            Check(reader.DocumentPath == null, "the old attachment is not reused");
            Check(PostMessage(window.Handle, SelectFixtureTab, IntPtr.Zero, IntPtr.Zero));
            await Until(() => Native.Title(window.Handle) == window.Title && SideBySide(window.Handle, sidebar),
                "the first document tab can be restored");
            Check(reader.DocumentPath == null, "returning to a matching title does not restore the old path");
            Pass("switching tabs in an opened native reader keeps the same sidebar and clears the old document path");
        }

        private static async Task VerifyNativeSplitGuide(MainWindow workspace, IntPtr reader, IntPtr sidebar)
        {
            var docking = (Docking)typeof(MainWindow).GetField("docking", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(workspace);
            Check(Native.GetVisibleBounds(reader, out var document));
            Check(Native.GetVisibleBounds(sidebar, out var panel));
            IntPtr foreground = Native.GetForegroundWindow();
            int target = document.Right - 25;
            docking.BeginSplitMove(document.Right);
            docking.ResizeTo(target);
            HwndSource source = null;
            try
            {
                await Until(() =>
                {
                    source = PresentationSource.CurrentSources.OfType<HwndSource>()
                        .SingleOrDefault(item => Native.Title(item.Handle) == "AnyMargin divider preview");
                    return source != null && Native.IsWindowVisible(source.Handle) &&
                        Native.GetWindowRect(source.Handle, out var bounds) && bounds.Left == target &&
                        bounds.Width == 2 && bounds.Height == panel.Height;
                }, "the production divider renders an owned native line at the latest pointer position");
                Check(!Native.IsTopmost(source.Handle) && Native.GetForegroundWindow() == foreground &&
                    Native.GetVisibleBounds(reader, out var duringDrag) && duringDrag.Equals(document) &&
                    Native.GetVisibleBounds(sidebar, out var duringPanel) && duringPanel.Equals(panel),
                    "the native preview leaves the two panes and focus undisturbed");
            }
            finally { docking.EndSplitMove(true); }
            await Until(() => source != null && !Native.IsWindowVisible(source.Handle), "divider hides after cancel");
            Pass("the real workspace uses a narrow non-activating preview and does not resize during drag");
        }

        private static async Task VerifySidebarButton(Window header, IntPtr reader, IntPtr sidebar)
        {
            var controls = ((DockPanel)header.Content).Children.OfType<StackPanel>().First();
            var button = controls.Children.OfType<Button>()
                .Single(item => System.Windows.Automation.AutomationProperties.GetAutomationId(item) == "chat-sidebar-toggle");
            var caption = new WindowInteropHelper(header).Handle;
            Check(Native.GetVisibleBounds(sidebar, out var first));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Until(() => !Native.IsWindowVisible(sidebar) && Native.IsWindowVisible(caption) &&
                Native.GetVisibleBounds(reader, out var full) && full.Right == first.Right,
                "top toggle collapses only the sidebar");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Until(() => Native.IsWindowVisible(sidebar) && SideBySide(reader, sidebar) &&
                Native.GetVisibleBounds(sidebar, out var restored) && restored.Equals(first), "top toggle restores sidebar width");
            Pass("the common title bar can hide and restore the same sidebar");
        }

        private static async Task VerifyReaderSwitch(MainWindow sidebar, Window header, IntPtr sideHwnd)
        {
            using (var process = Process.Start(new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, "--fixture") { UseShellExecute = false }))
            {
                try
                {
                    await Until(() => { process.Refresh(); return process.MainWindowHandle != IntPtr.Zero; }, "second reader");
                    var next = process.MainWindowHandle;
                    sidebar.BindReader(new ReaderWindow(next, (uint)process.Id, Native.Title(next), ReaderAdapters.Generic));
                    await Until(() => SideBySide(next, sideHwnd) && header.IsVisible &&
                        new WindowInteropHelper(sidebar).Handle == sideHwnd, "reader switched in the same shell");
                    Pass("switching reader windows keeps the workspace header and chat pane");
                }
                finally
                {
                    if (!process.HasExited)
                    {
                        process.CloseMainWindow();
                        if (!process.WaitForExit(2500)) process.Kill();
                    }
                }
            }
        }

        private static void TestHotkeyRegistration(IntPtr handle)
        {
            const int id = 137;
            const uint keys = 1 | 2 | 4 | 0x4000;
            uint testKey = Enumerable.Range(125, 11).Select(key => (uint)key)
                .FirstOrDefault(key => Native.RegisterHotKey(handle, id, keys, key));
            int error = Marshal.GetLastWin32Error();
            if (testKey == 0 && error == 5)
            {
                Console.WriteLine("SKIP Windows blocked global shortcut registration (ERROR_ACCESS_DENIED)");
                return;
            }
            Check(testKey != 0, "test shortcut unavailable: " + error);
            var competitor = new Window();
            try
            {
                var competitorHandle = new WindowInteropHelper(competitor).EnsureHandle();
                Check(!Native.RegisterHotKey(competitorHandle, id + 1, keys, testKey));
            }
            finally
            {
                competitor.Close();
                Native.UnregisterHotKey(handle, id);
            }
            Check(Native.RegisterHotKey(handle, id, keys, testKey));
            Native.UnregisterHotKey(handle, id);
            Pass("Windows rejects duplicate shortcut registration");
        }

        private static bool SideBySide(IntPtr reader, IntPtr sidebar) =>
            Native.GetVisibleBounds(reader, out var left) && Native.GetVisibleBounds(sidebar, out var right) &&
            right.Left == left.Right && left.Top == right.Top && left.Bottom == right.Bottom;

        private static async Task VerifySplit(Docking docking, IntPtr reader, IntPtr sidebar)
        {
            Check(Native.GetVisibleBounds(reader, out var left));
            Check(Native.GetVisibleBounds(sidebar, out var right));
            int wider = left.Right + 45;
            Native.Rect? guide = null;
            int guideMoves = 0;
            Action<Native.Rect?> onGuide = bounds => { guide = bounds; if (bounds.HasValue) guideMoves++; };
            docking.SplitPreviewChanged += onGuide;
            docking.BeginSplitMove(left.Right);
            for (int i = 0; i < 480; i++) docking.ResizeTo(left.Right + 5 + i % 40);
            docking.ResizeTo(wider);
            Check(guideMoves == 1, "raw mouse updates do not move the preview window directly");
            await Task.Delay(85);
            Check(guideMoves == 2 && guide?.Left == wider && Native.GetVisibleBounds(reader, out var dragging) && dragging.Equals(left) &&
                Native.GetVisibleBounds(sidebar, out var draggingPanel) && draggingPanel.Equals(right),
                "cross-process windows stay put while the divider guide follows the pointer");
            docking.EndSplitMove();
            Check(guide == null);
            docking.SplitPreviewChanged -= onGuide;
            await Until(() => SideBySide(reader, sidebar) && Native.GetVisibleBounds(reader, out var resized) &&
                Native.GetVisibleBounds(sidebar, out var panel) && resized.Left == left.Left &&
                resized.Right == wider && panel.Right == right.Right, "split grows reader without changing total width");
            Check(Native.GetWindowRect(reader, out var raw));
            Native.Place(reader, new Native.Rect(raw.Left, raw.Top, raw.Width - 100, raw.Height));
            await Until(() => SideBySide(reader, sidebar) && Native.GetVisibleBounds(reader, out var resized) &&
                Native.GetVisibleBounds(sidebar, out var panel) && resized.Left == left.Left &&
                resized.Right == wider - 100 && panel.Right == right.Right, "reader resize grows sidebar without changing total width");
            Pass("both resize directions keep exact visible contact and a fixed outer width");
        }

        private static async Task VerifyDragCollapse(Docking docking, IntPtr reader, IntPtr sidebar)
        {
            Check(Native.GetVisibleBounds(sidebar, out var original));
            docking.BeginSplitMove(original.Left);
            docking.ResizeTo(original.Right - 2);
            docking.EndSplitMove();
            await Until(() => docking.SidebarCollapsed && !Native.IsWindowVisible(sidebar) &&
                Native.GetVisibleBounds(reader, out var full) && full.Right == original.Right,
                "dragging to the far right gives the reader all of the space");
            Check(ReaderCloseVisible(reader), "collapsing the sidebar preserves the native reader title bar");
            docking.SetSidebarCollapsed(false);
            await Until(() => Native.IsWindowVisible(sidebar) && SideBySide(reader, sidebar) &&
                Native.GetVisibleBounds(sidebar, out var restored) && restored.Equals(original), "drag collapse restores the pre-drag width");
            Pass("dragging to the far right hides the sidebar and preserves its previous width");
        }

        private static async Task Until(Func<bool> condition, string operation, int timeout = 4500)
        {
            var clock = Stopwatch.StartNew();
            while (!condition() && clock.ElapsedMilliseconds < timeout) await Task.Delay(45);
            Check(condition(), "Timed out: " + operation);
        }

        private static void Fixture()
        {
            var app = new Application();
            var text = new RichTextBox { IsReadOnly = true, Margin = new Thickness(15), FontSize = 18 };
            var run = new Run(Sample + ". Synthetic document for automated testing.");
            text.Document = new FlowDocument(new Paragraph(run));
            var readerContent = new DockPanel();
            var toolbar = new Border { Height = 72, Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(34, 40, 46)) };
            DockPanel.SetDock(toolbar, Dock.Top);
            readerContent.Children.Add(toolbar);
            readerContent.Children.Add(text);
            var fixture = new Window { Content = readerContent, Title = "AnyMargin synthetic reader.pdf",
                Width = 750, Height = 650, Left = 40, Top = 40, WindowStartupLocation = WindowStartupLocation.Manual };
            var clipboardFocus = new Button { Content = ClipboardSample, Margin = new Thickness(15),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            bool clipboardOnly = false;
            Action select = () =>
            {
                if (clipboardOnly) clipboardFocus.Focus();
                else
                {
                    text.Focus();
                    text.Selection.Select(run.ContentStart, run.ContentStart.GetPositionAtOffset(Sample.Length));
                }
            };
            fixture.SourceInitialized += (sender, args) =>
            {
                var source = HwndSource.FromHwnd(new WindowInteropHelper(fixture).Handle);
                source.AddHook((IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled) =>
                {
                    if (message == SelectFixtureTab)
                    {
                        fixture.Title = wParam == IntPtr.Zero ? "AnyMargin synthetic reader.pdf" : "Other.pdf";
                        handled = true;
                    }
                    if (message == SelectFixtureText)
                    {
                        bool newMode = wParam != IntPtr.Zero;
                        if (newMode != clipboardOnly)
                        {
                            clipboardOnly = newMode;
                            readerContent.Children.RemoveAt(1);
                            readerContent.Children.Add(clipboardOnly ? (UIElement)clipboardFocus : text);
                        }
                        fixture.Activate();
                        select();
                        handled = true;
                    }
                    return IntPtr.Zero;
                });
            };
            if (uint.TryParse(Environment.GetEnvironmentVariable("ANYMARGIN_FIXTURE_CONTROLLER"), out uint controller))
            {
                // A foreground fixture can grant just its test driver the normal right to switch
                // windows. Borrowing focus from the active desktop application would make the test flaky.
                var focus = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(25) };
                focus.Tick += (sender, args) =>
                {
                    if (Native.GetForegroundWindow() == new WindowInteropHelper(fixture).Handle)
                        AllowSetForegroundWindow(controller);
                };
                fixture.Loaded += (sender, args) => focus.Start();
                fixture.Closed += (sender, args) => focus.Stop();
            }
            fixture.ContentRendered += (sender, e) =>
            {
                fixture.Activate();
                select();
            };
            fixture.PreviewKeyDown += (sender, e) =>
            {
                if (e.Key != Key.C || Keyboard.Modifiers != ModifierKeys.Control) return;
                if (clipboardOnly)
                {
                    var publisher = new HwndSourceParameters("Transient synthetic clipboard owner", 1, 1)
                    {
                        WindowStyle = unchecked((int)0x80000000)
                    };
                    using (var owner = new HwndSource(publisher))
                        Check(ClipboardTransfer.CopyDraft(owner.Handle, ClipboardSample), "publish synthetic clipboard text");
                    Check(GetClipboardOwner() == IntPtr.Zero, "fixture must really leave the copied text ownerless");
                }
                else ClipboardTransfer.CopyDraft(new WindowInteropHelper(fixture).Handle, text.Selection.Text);
                e.Handled = true;
            };
            app.Run(fixture);
        }

        private static int ProbeReader(string[] args)
        {
            if (args.Length < 2 || !long.TryParse(args[1], out long value)) return 2;
            var hwnd = new IntPtr(value);
            var reader = new ReaderWindow(hwnd, Native.ProcessId(hwnd), Native.Title(hwnd), ReaderAdapters.Generic);
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.Dispatcher.BeginInvoke(new Action(async () =>
            {
                using (var selection = new Selection(app.Dispatcher))
                {
                    var result = await selection.Get(reader, true);
                    Console.WriteLine("UIA selection: " + result.Kind + ", chars: " + (result.Text?.Length ?? 0));
                }
                app.Shutdown();
            }));
            return app.Run();
        }

        private static void Run(string label, Action test)
        {
            try { test(); Pass(label); }
            catch (Exception error) { failed++; Console.Error.WriteLine("FAIL " + label + " — " + error.Message); }
        }

        private static void Pass(string label) { passed++; Console.WriteLine("PASS " + label); }
        private static void Check(bool condition, string reason = "assertion failed") { if (!condition) throw new InvalidOperationException(reason); }

        [DllImport("user32")] private static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32")] private static extern bool AllowSetForegroundWindow(uint processId);
        [DllImport("user32")] private static extern bool PostMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32")] private static extern IntPtr GetClipboardOwner();
    }
}

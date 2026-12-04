using System;
using System.Threading;
using System.Windows;

namespace AnyMargin
{
    internal static class Program
    {
        // Retain the old identifier only at the upgrade boundary.
        internal const string LegacyName = "UniversalPdfAiSidebar";

        [STAThread]
        private static int Main(string[] args)
        {
            bool webSmoke = Array.IndexOf(args, "--web-smoke") >= 0;
            bool siteSmoke = Array.IndexOf(args, "--site-smoke") >= 0;
            bool smoke = webSmoke || siteSmoke || Array.IndexOf(args, "--smoke") >= 0;
            string suffix = smoke ? ".Smoke" : "";
            using (var instance = new Mutex(true, @"Local\AnyMargin" + suffix, out bool owns))
            using (var previous = new Mutex(true, @"Local\" + LegacyName + suffix, out bool ownsPrevious))
            {
                if (!owns) return 0;
                if (!ownsPrevious)
                {
                    if (!smoke) MessageBox.Show(new Strings("system")["ExitPrevious"], "AnyMargin",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return 0;
                }
                string directory = smoke ? System.IO.Path.Combine(System.IO.Path.GetTempPath(), "AnyMargin-Smoke-" + Guid.NewGuid()) :
                    SettingsStore.DefaultDirectory;
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var store = new SettingsStore(directory);
                ReaderWindow reader = null;
                if (!smoke)
                {
                    Startup.Upgrade();
                    var picker = new ReaderPicker(new Strings(store.Load(out _).Language));
                    if (picker.ShowDialog() != true) { app.Shutdown(); return 0; }
                    reader = picker.SelectedReader;
                    ReaderLauncher.Activate(reader);
                }
                var window = new MainWindow(store, reader);
                app.MainWindow = window;
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                bool webReady = false;
                ChatState siteState = ChatState.Loading;
                if (smoke)
                {
                    window.ContentRendered += async (sender, e) =>
                    {
                        if (webSmoke) webReady = await window.RunWebSmoke();
                        if (siteSmoke) siteState = await window.ProbeOfficialLogin();
                        window.Close();
                    };
                }
                int result = app.Run(window);
                if (smoke && System.IO.Directory.Exists(directory))
                {
                    try { System.IO.Directory.Delete(directory, true); }
                    catch (System.IO.IOException) when (webSmoke || siteSmoke) { /* The browser process may still be releasing its disposable profile. */ }
                }
                if (siteSmoke)
                {
                    Console.WriteLine("Official login navigation: " + siteState);
                    return siteState == ChatState.Ready ? result : 4;
                }
                return webSmoke && !webReady ? 3 : result;
            }
        }
    }
}

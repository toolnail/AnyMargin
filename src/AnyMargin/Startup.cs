using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace AnyMargin
{
    internal static class Startup
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ApprovalKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        private const string Name = "AnyMargin";

        internal static bool IsPreviousCommand(string command)
        {
            // The previous app wrote a quoted, absolute executable path with no arguments.
            return !string.IsNullOrEmpty(command) && command.Length > 4 && command[0] == '"' &&
                command.IndexOf('"', 1) == command.Length - 1 &&
                (command[2] == ':' && command[3] == '\\' || command.StartsWith("\"\\\\", StringComparison.Ordinal)) &&
                command.EndsWith("\\" + Program.LegacyName + ".exe\"", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsCurrent(object value) =>
            string.Equals(value as string, Command, StringComparison.OrdinalIgnoreCase);

        private static bool HasPreviousEntry(RegistryKey key)
        {
            var value = key?.GetValue(Program.LegacyName);
            return IsPreviousCommand(value as string) || IsCurrent(value);
        }

        internal static void Upgrade()
        {
            try
            {
                using (var run = Registry.CurrentUser.OpenSubKey(RunKey, writable: true))
                {
                    if (!HasPreviousEntry(run) || run.GetValue(Name) != null) return;
                    SetEntry(run, true);
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                error is System.Security.SecurityException)
            {
                // A managed machine can restrict Run. Starting the app manually still works.
            }
        }

        internal static bool Enabled
        {
            get
            {
                try
                {
                    using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                        return IsCurrent(key?.GetValue(Name)) || IsCurrent(key?.GetValue(Program.LegacyName));
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                    error is System.Security.SecurityException) { return false; }
            }
        }

        internal static void Set(bool value)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                SetEntry(key, value);
        }

        private static void SetEntry(RegistryKey key, bool enabled)
        {
            bool previous = HasPreviousEntry(key);
            if (!enabled)
            {
                key.DeleteValue(Name, false);
                if (previous) key.DeleteValue(Program.LegacyName, false);
                return;
            }
            if (previous && key.GetValue(Name) == null)
            {
                // Windows associates Task Manager's startup choice with the value name.
                // Keep that name if renaming it could override the user's choice.
                using (var approval = Registry.CurrentUser.OpenSubKey(ApprovalKey))
                    if (approval?.GetValue(Program.LegacyName) != null)
                    {
                        if (!IsCurrent(key.GetValue(Program.LegacyName))) key.SetValue(Program.LegacyName, Command);
                        return;
                    }
            }
            key.SetValue(Name, Command);
            if (previous) key.DeleteValue(Program.LegacyName, false);
        }

        private static string Command
        {
            get
            {
                using (var process = Process.GetCurrentProcess()) return "\"" + process.MainModule.FileName + "\"";
            }
        }
    }
}

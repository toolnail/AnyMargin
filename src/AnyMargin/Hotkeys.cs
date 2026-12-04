using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace AnyMargin
{
    internal sealed class Hotkeys : IDisposable
    {
        private readonly IntPtr window;
        private readonly HwndSource source;
        private readonly Dictionary<int, string> actions = new Dictionary<int, string>();
        private readonly Dictionary<string, int> failures = new Dictionary<string, int>();
        internal event Action<string> Invoked;

        internal Hotkeys(IntPtr hwnd)
        {
            window = hwnd;
            source = HwndSource.FromHwnd(window);
            source.AddHook(HandleMessage);
        }

        internal void Configure(Settings settings)
        {
            Clear();
            int id = 1;
            foreach (string action in Settings.Actions)
            {
                int registrationId = id++;
                string value = settings.Hotkeys[action];
                if (string.IsNullOrWhiteSpace(value)) continue;
                if (!TryParse(value, out uint modifiers, out uint key)) failures.Add(action, 87);
                else if (!Native.RegisterHotKey(window, registrationId, modifiers | 0x4000, key))
                    failures.Add(action, Marshal.GetLastWin32Error());
                else actions.Add(registrationId, action);
            }
        }

        internal int? ErrorFor(string action) => failures.TryGetValue(action, out int code) ? (int?)code : null;

        internal static bool TryParse(string value, out uint modifiers, out uint virtualKey)
        {
            modifiers = 0;
            virtualKey = 0;
            var parts = (value ?? "").Split('+');
            if (parts.Length < 2) return false;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                uint modifier;
                switch (parts[i].Trim().ToUpperInvariant())
                {
                    case "ALT": modifier = 1; break;
                    case "CTRL": modifier = 2; break;
                    case "SHIFT": modifier = 4; break;
                    case "WIN": modifier = 8; break;
                    default: return false;
                }
                if ((modifiers & modifier) != 0) return false;
                modifiers |= modifier;
            }
            string name = parts[parts.Length - 1].Trim().ToUpperInvariant();
            if (name.Length == 1 && (name[0] >= 'A' && name[0] <= 'Z' || name[0] >= '0' && name[0] <= '9'))
                virtualKey = name[0];
            else if (name.Length > 1 && name[0] == 'F' && int.TryParse(name.Substring(1), out int function) && function >= 1 && function <= 24)
                virtualKey = (uint)(111 + function);
            return virtualKey != 0;
        }

        private IntPtr HandleMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == 0x0312 && actions.TryGetValue(wParam.ToInt32(), out string action))
            {
                Invoked?.Invoke(action);
                handled = true;
            }
            return IntPtr.Zero;
        }

        private void Clear()
        {
            foreach (int id in actions.Keys) Native.UnregisterHotKey(window, id);
            actions.Clear();
            failures.Clear();
        }

        public void Dispose() { Clear(); source.RemoveHook(HandleMessage); }
    }
}

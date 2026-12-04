using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace AnyMargin
{
    // A packaged reader can delegate Ctrl+C to another process. A broker PID or
    // window class alone does not identify the application that supplied the copy.
    internal static class PackagedClipboard
    {
        [DllImport("kernel32")] private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, uint id);
        [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int GetPackageFamilyName(SafeProcessHandle process, ref uint length, StringBuilder name);

        private static string Family(uint id)
        {
            if (id == 0) return null;
            using (var process = OpenProcess(0x1000, false, id)) // PROCESS_QUERY_LIMITED_INFORMATION
            {
                if (process.IsInvalid) return null;
                var name = new StringBuilder(256);
                uint length = (uint)name.Capacity;
                return GetPackageFamilyName(process, ref length, name) == 0 ? name.ToString() : null;
            }
        }

        internal static bool IsDrawboardBroker(ReaderWindow reader, IntPtr source)
        {
            if (!reader.IsForeground || source == IntPtr.Zero || Native.ClassName(source) != "CLIPBRDWNDCLASS") return false;
            uint hosted = Native.HostedReaderProcess(reader.Handle);
            string package = Family(hosted == 0 ? reader.ProcessId : hosted);
            if (!string.Equals(package, "DRAWBOARD.DRAWBOARDPDF_az88965nfbvjc", StringComparison.OrdinalIgnoreCase)) return false;
            return string.Equals(Native.ProcessImagePath(Native.ProcessId(source)),
                Path.Combine(Environment.SystemDirectory, "svchost.exe"), StringComparison.OrdinalIgnoreCase);
        }
    }
}

using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace AnyMargin
{
    internal sealed class SelectionGesture : IDisposable
    {
        [DllImport("user32")] private static extern int GetSystemMetrics(int index);

        private const int SwapButtons = 23;
        private const int LeftButton = 1;
        private const int RightButton = 2;
        private static readonly int CursorInfoSize = Marshal.SizeOf(typeof(Native.CursorInfo));
        private readonly DispatcherTimer sampler;
        private readonly IntPtr textCursorHandle = Native.LoadCursor(IntPtr.Zero, new IntPtr(32513));
        private IntPtr reader;
        private Native.Point? start;
        private int button;
        private int distance;
        private bool buttonDown, textCursor;

        internal event Action<bool> DragEnded;

        internal SelectionGesture()
        {
            sampler = new DispatcherTimer(DispatcherPriority.Background, Dispatcher.CurrentDispatcher)
            {
                Interval = TimeSpan.FromMilliseconds(32)
            };
            sampler.Tick += Sample;
        }

        internal void Observe(IntPtr hwnd, int dragDistance)
        {
            distance = dragDistance;
            if (reader == hwnd) return;

            reader = hwnd;
            ResetGesture();
            if (hwnd == IntPtr.Zero)
            {
                sampler.Stop();
                return;
            }
            button = GetSystemMetrics(SwapButtons) == 0 ? LeftButton : RightButton;
            sampler.Start();
        }

        private void Sample(object sender, EventArgs args)
        {
            if (reader == IntPtr.Zero || Native.GetForegroundWindow() != reader)
            {
                ResetGesture();
                return;
            }

            // The OS does not wait for this sampler before dispatching pointer input.
            // Position and cursor shape matter only on button transitions.
            bool pressed = (Native.GetAsyncKeyState(button) & 0x8000) != 0;
            if (pressed == buttonDown) return;
            buttonDown = pressed;

            var cursor = new Native.CursorInfo { Size = CursorInfoSize };
            if (!Native.GetCursorInfo(ref cursor) ||
                Native.GetAncestor(Native.WindowFromPoint(cursor.Position), 2) != reader)
            {
                start = null;
                return;
            }
            bool overText = textCursorHandle != IntPtr.Zero && cursor.Handle == textCursorHandle;
            if (pressed)
            {
                start = cursor.Position;
                textCursor = overText;
                return;
            }

            var from = start;
            start = null;
            if (from.HasValue && Math.Max(Math.Abs(from.Value.X - cursor.Position.X),
                    Math.Abs(from.Value.Y - cursor.Position.Y)) >= distance)
                DragEnded?.Invoke(textCursor && overText);
        }

        private void ResetGesture()
        {
            buttonDown = false;
            start = null;
            textCursor = false;
        }

        public void Dispose()
        {
            Observe(IntPtr.Zero, 0);
            sampler.Tick -= Sample;
        }
    }
}

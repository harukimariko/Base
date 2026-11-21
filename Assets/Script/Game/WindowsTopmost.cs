#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Base
{
    internal static class WindowsTopmost
    {
        private const uint KeepPositionAndSize = 0x0001 | 0x0002;
        private const uint KeepFocus = 0x0010;

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter,
            int x, int y, int width, int height, uint flags);

        public static void Apply(bool topmost)
        {
            using var process = Process.GetCurrentProcess();
            var window = process.MainWindowHandle;
            if (window != IntPtr.Zero)
                SetWindowPos(window, new IntPtr(topmost ? -1 : -2), 0, 0, 0, 0, KeepPositionAndSize | KeepFocus);
        }
    }
}
#endif

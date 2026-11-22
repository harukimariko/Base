#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Base
{
    internal sealed class WindowsWindowPlacement
    {
        private const uint MoveOnly = 0x0001 | 0x0004 | 0x0010;
        private const int SnapDistance = 18;
        private IntPtr _window;
        private double _nextPoll;
        private double _restoreAt = double.PositiveInfinity;
        private double _settleAt;
        private bool _positionChanged;
        private Vector2Int? _observed;

        [StructLayout(LayoutKind.Sequential)]
        private struct Bounds
        {
            public int Left, Top, Right, Bottom;
            public int Width => Right - Left;
            public int Height => Bottom - Top;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            public int Size;
            public Bounds Monitor, Work;
            public uint Flags;
        }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr window, out Bounds bounds);
        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")]
        private static extern bool IsZoomed(IntPtr window);
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromRect(ref Bounds bounds, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

        public void RestoreWhenReady()
        {
            _restoreAt = Time.unscaledTimeAsDouble + 0.35;
            _observed = null;
            _positionChanged = false;
        }

        public bool Tick(GameSettingsData data)
        {
            var now = Time.unscaledTimeAsDouble;
            if (now < _nextPoll)
                return false;
            _nextPoll = now + 0.12;
            if (data.Fullscreen || Screen.fullScreen || !TryGetWindow(out var bounds))
                return false;

            if (!double.IsPositiveInfinity(_restoreAt))
            {
                if (now < _restoreAt)
                    return false;
                _restoreAt = double.PositiveInfinity;
                if (!data.ForgetWindowPosition && data.HasWindowPosition)
                {
                    var preferred = new Bounds
                    {
                        Left = data.WindowX, Top = data.WindowY,
                        Right = data.WindowX + bounds.Width, Bottom = data.WindowY + bounds.Height,
                    };
                    if (TryGetWorkArea(preferred, out var work))
                    {
                        var x = Mathf.Clamp(preferred.Left, work.Left, Math.Max(work.Left, work.Right - bounds.Width));
                        var y = Mathf.Clamp(preferred.Top, work.Top, Math.Max(work.Top, work.Bottom - bounds.Height));
                        if (Move(x, y))
                            return StorePosition(data, x, y);
                    }
                }
            }

            var current = new Vector2Int(bounds.Left, bounds.Top);
            if (_observed != current)
            {
                _observed = current;
                _positionChanged = true;
                _settleAt = now + 0.18;
            }
            if (!_positionChanged || now < _settleAt || (GetAsyncKeyState(1) & 0x8000) != 0)
                return false;

            _positionChanged = false;
            if (data.SnapWindowEdges && TryGetWorkArea(bounds, out var area))
            {
                var snapped = new Vector2Int(
                    Snap(bounds.Left, area.Left, area.Right - bounds.Width),
                    Snap(bounds.Top, area.Top, area.Bottom - bounds.Height));
                if (snapped != current && Move(snapped.x, snapped.y))
                    current = snapped;
            }
            return StorePosition(data, current.x, current.y);
        }

        public bool Remember(GameSettingsData data) => !data.Fullscreen && !Screen.fullScreen
            && double.IsPositiveInfinity(_restoreAt) && TryGetWindow(out var bounds) && StorePosition(data, bounds.Left, bounds.Top);

        private bool TryGetWindow(out Bounds bounds)
        {
            if (_window == IntPtr.Zero || !IsWindow(_window))
            {
                using var process = Process.GetCurrentProcess();
                _window = process.MainWindowHandle;
            }

            bounds = default;
            return _window != IntPtr.Zero && !IsIconic(_window) && !IsZoomed(_window)
                && GetWindowRect(_window, out bounds) && bounds.Width > 0 && bounds.Height > 0;
        }

        private static bool TryGetWorkArea(Bounds bounds, out Bounds work)
        {
            var monitor = MonitorFromRect(ref bounds, 2);
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            var success = monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info);
            work = info.Work;
            return success;
        }

        private static int Snap(int position, int start, int end)
        {
            if (end < start)
                return position;
            if (Math.Abs(position - start) <= SnapDistance)
                return start;
            return Math.Abs(position - end) <= SnapDistance ? end : position;
        }

        private bool Move(int x, int y)
        {
            if (!SetWindowPos(_window, IntPtr.Zero, x, y, 0, 0, MoveOnly))
                return false;
            _observed = new Vector2Int(x, y);
            return true;
        }

        private static bool StorePosition(GameSettingsData data, int x, int y)
        {
            if (data.ForgetWindowPosition || (data.HasWindowPosition && data.WindowX == x && data.WindowY == y))
                return false;
            data.HasWindowPosition = true;
            data.WindowX = x;
            data.WindowY = y;
            return true;
        }
    }
}
#endif

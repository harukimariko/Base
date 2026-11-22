using System;
using MessagePack;
using UnityEngine;

namespace Base
{
    [Serializable]
    [MessagePackObject]
    public partial class GameSettingsData
    {
        public static readonly int[] ActiveFrameRates = { 24, 30, 45, 60, 90, 120 };
        public static readonly int[] InactiveFrameRates = { 24, 30, 45, 60 };
        public static readonly Vector2Int[] WindowSizes = { new(1280, 720), new(1600, 900), new(1920, 1080) };
        public const int MinBrightness = 50;
        public const int MaxBrightness = 150;

        [Key(0)] public bool AlwaysOnTop;
        [Key(1)] public int ActiveFps = 60;
        [Key(2)] public int InactiveFps = 30;
        [Key(3)] public int WindowSizeIndex;
        [Key(4)] public bool Fullscreen;
        [Key(5)] public int RenderPercent = 100;
        [Key(6)] public int MasterVolume = 100;
        [Key(7)] public int BGMVolume = 100;
        [Key(8)] public int SystemSEVolume = 100;
        [Key(9)] public bool AutoSaveEnabled = true;
        [Key(10)] public bool MasterMuted;
        [Key(11)] public bool BGMMuted;
        [Key(12)] public bool SystemSEMuted;
        [Key(13)] public bool PauseOnFocusLoss;
        [Key(14)] public int BrightnessPercent = 100;
        [Key(15)] public bool ForgetWindowPosition;
        [Key(16)] public bool SnapWindowEdges;
        [Key(17)] public bool HasWindowPosition;
        [Key(18)] public int WindowX;
        [Key(19)] public int WindowY;
        [Key(20)] public bool ShowFps;

        public void Normalize()
        {
            if (Array.IndexOf(ActiveFrameRates, ActiveFps) < 0)
                ActiveFps = 60;
            if (Array.IndexOf(InactiveFrameRates, InactiveFps) < 0)
                InactiveFps = 30;
            WindowSizeIndex = Mathf.Clamp(WindowSizeIndex, 0, WindowSizes.Length - 1);
            RenderPercent = Mathf.Clamp(RenderPercent, 35, 150);
            MasterVolume = Mathf.Clamp(MasterVolume, 0, 200);
            BGMVolume = Mathf.Clamp(BGMVolume, 0, 200);
            SystemSEVolume = Mathf.Clamp(SystemSEVolume, 0, 200);
            BrightnessPercent = BrightnessPercent == 0 ? 100 : Mathf.Clamp(BrightnessPercent, MinBrightness, MaxBrightness);
            if (Math.Abs((long)WindowX) > 1000000 || Math.Abs((long)WindowY) > 1000000)
                HasWindowPosition = false;
        }
    }
}

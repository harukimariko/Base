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
        }
    }
}

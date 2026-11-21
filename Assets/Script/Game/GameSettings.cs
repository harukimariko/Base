using System;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Base
{
    public sealed class GameSettings : MonoBehaviour
    {
        public const string MasterChannel = "MasterVolume";
        public const string BgmChannel = "BGMVolume";
        public const string SystemSeChannel = "SystemSEVolume";

        public static GameSettings Instance { get; private set; }
        public static bool SupportsAlwaysOnTop => Application.platform == RuntimePlatform.WindowsPlayer;
        public static bool SupportsWindowMode => !Application.isEditor &&
            (Application.platform == RuntimePlatform.WindowsPlayer ||
             Application.platform == RuntimePlatform.OSXPlayer ||
             Application.platform == RuntimePlatform.LinuxPlayer);

        public GameSettingsData Data => SaveDataMaster.Instance.Data.Settings;
        public LanguageData Language => SaveDataMaster.Instance.LanguageData;
        public event Action Changed;

        private AudioMixer _mixer;
        private UniversalRenderPipelineAsset _pipeline;
        private RenderPipelineAsset _originalQualityPipeline;
        private float _saveAt = float.PositiveInfinity;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private int _applyTopmostAt;
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            var instance = new GameObject(nameof(GameSettings));
            DontDestroyOnLoad(instance);
            Instance = instance.AddComponent<GameSettings>();
        }

        private void Start()
        {
            Application.runInBackground = true;
            _mixer = Resources.Load<AudioMixer>("Settings/GameAudio");
            ApplyAll();
        }

        internal void ReloadAfterSaveDeletion()
        {
            _saveAt = float.PositiveInfinity;
            ApplyAll();
            Changed?.Invoke();
        }

        private void ApplyAll()
        {
            ApplyFrameRate(Application.isFocused);
            ApplyWindow();
            ApplyRenderScale();
            ApplyAudio();
        }

        public void ApplyFrameRate() => ApplyFrameRate(Application.isFocused);

        private void ApplyFrameRate(bool focused)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = focused ? Data.ActiveFps : Data.InactiveFps;
        }

        public void ApplyWindow()
        {
            if (!SupportsWindowMode)
                return;

            var size = Data.Fullscreen
                ? new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height)
                : GameSettingsData.WindowSizes[Data.WindowSizeIndex];
            Screen.SetResolution(size.x, size.y,
                Data.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            ApplyAlwaysOnTop();
        }

        public void ApplyAlwaysOnTop()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            _applyTopmostAt = Time.frameCount + 2;
#endif
        }

        public void ApplyRenderScale()
        {
            if (_pipeline == null && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset source)
            {
                _originalQualityPipeline = QualitySettings.renderPipeline;
                _pipeline = Instantiate(source);
                QualitySettings.renderPipeline = _pipeline;
            }

            if (_pipeline != null)
                _pipeline.renderScale = Data.RenderPercent / 100f;
        }

        public void ApplyAudio()
        {
            if (_mixer == null)
                return;

            _mixer.SetFloat(MasterChannel, ToDecibels(Data.MasterVolume));
            _mixer.SetFloat(BgmChannel, ToDecibels(Data.BGMVolume));
            _mixer.SetFloat(SystemSeChannel, ToDecibels(Data.SystemSEVolume));
        }

        private static float ToDecibels(int volume) => volume == 0 ? -80f : 20f * Mathf.Log10(volume / 100f);

        public void NotifyChanged()
        {
            _saveAt = Time.unscaledTime + 0.4f;
            Changed?.Invoke();
        }

        public void FlushSave()
        {
            if (float.IsPositiveInfinity(_saveAt))
                return;

            _saveAt = float.PositiveInfinity;
            if (!SaveDataMaster.Instance.Save())
                _saveAt = Time.unscaledTime + 5f;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (SupportsWindowMode && Application.isFocused && keyboard != null && keyboard.altKey.isPressed &&
                (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
            {
                Data.Fullscreen = !Data.Fullscreen;
                ApplyWindow();
                NotifyChanged();
            }

            if (Time.unscaledTime >= _saveAt)
                FlushSave();

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (_applyTopmostAt > 0 && Time.frameCount >= _applyTopmostAt)
            {
                _applyTopmostAt = 0;
                WindowsTopmost.Apply(Data.AlwaysOnTop);
            }
#endif
        }

        private void OnApplicationFocus(bool focused)
        {
            ApplyFrameRate(focused);
            if (focused)
                ApplyAlwaysOnTop();
            else
                FlushSave();
        }

        private void OnApplicationQuit() => FlushSave();

        private void OnDestroy()
        {
            if (_pipeline != null)
            {
                QualitySettings.renderPipeline = _originalQualityPipeline;
                Destroy(_pipeline);
            }
        }
    }
}

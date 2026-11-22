using System;
using System.Linq;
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
        private VolumeProfile _brightnessProfile;
        private ColorAdjustments _brightness;
        private AudioSource _previewSource;
        private AudioClip _musicPreview;
        private AudioClip _effectPreview;
        private float _saveAt = float.PositiveInfinity;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private int _applyTopmostAt;
        private readonly WindowsWindowPlacement _windowPlacement = new();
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
            ApplyBrightness();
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
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            _windowPlacement.RestoreWhenReady();
#endif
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

        public void ApplyBrightness()
        {
            if (_brightness == null)
            {
                _brightnessProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                _brightness = _brightnessProfile.Add<ColorAdjustments>();
                _brightness.postExposure.overrideState = true;
                var volume = gameObject.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 1000;
                volume.sharedProfile = _brightnessProfile;
            }

            _brightness.postExposure.value = Mathf.Log(Data.BrightnessPercent / 100f, 2f);
        }

        public void ApplyAudio()
        {
            if (_mixer == null)
                return;

            _mixer.SetFloat(MasterChannel, ToDecibels(Data.MasterMuted ? 0 : Data.MasterVolume));
            _mixer.SetFloat(BgmChannel, ToDecibels(Data.BGMMuted ? 0 : Data.BGMVolume));
            _mixer.SetFloat(SystemSeChannel, ToDecibels(Data.SystemSEMuted ? 0 : Data.SystemSEVolume));
        }

        private static float ToDecibels(int volume) => volume == 0 ? -80f : 20f * Mathf.Log10(volume / 100f);

        internal void PreviewAudio(string group)
        {
            if (_mixer == null)
                return;

            var output = _mixer.FindMatchingGroups(group).FirstOrDefault(candidate => candidate.name == group);
            if (output == null)
                return;

            if (_previewSource == null)
            {
                _previewSource = gameObject.AddComponent<AudioSource>();
                _previewSource.playOnAwake = false;
            }

            _previewSource.Stop();
            _previewSource.outputAudioMixerGroup = output;
            if (group == "SystemSE")
                _previewSource.clip = _effectPreview ??= CreateAudioPreview(false);
            else
                _previewSource.clip = _musicPreview ??= CreateAudioPreview(true);
            _previewSource.Play();
        }

        internal void StopAudioPreview() => _previewSource?.Stop();

        private static AudioClip CreateAudioPreview(bool music)
        {
            const int sampleRate = 24000;
            var notes = music ? new[] { 261.63f, 329.63f, 392f, 523.25f } : new[] { 880f };
            var noteSamples = sampleRate * (music ? 220 : 150) / 1000;
            var samples = new float[noteSamples * notes.Length];
            for (var note = 0; note < notes.Length; note++)
            {
                for (var sample = 0; sample < noteSamples; sample++)
                {
                    var time = (float)sample / sampleRate;
                    var envelope = Mathf.Min(1, time * 120) * (1f - (float)sample / noteSamples);
                    samples[note * noteSamples + sample] = 0.18f * envelope * Mathf.Sin(2 * Mathf.PI * notes[note] * time);
                }
            }

            var clip = AudioClip.Create(music ? "Music Preview" : "Sound Effect Preview", samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public void NotifyChanged()
        {
            ScheduleSave();
            Changed?.Invoke();
        }

        private void ScheduleSave() => _saveAt = Time.unscaledTime + 0.4f;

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
            if (_windowPlacement.Tick(Data))
                ScheduleSave();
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

        private void OnApplicationQuit()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (_windowPlacement.Remember(Data))
                ScheduleSave();
#endif
            FlushSave();
        }

        private void OnDestroy()
        {
            if (_effectPreview != null)
                Destroy(_effectPreview);
            if (_musicPreview != null)
                Destroy(_musicPreview);
            if (_brightnessProfile != null)
            {
                Destroy(_brightness);
                Destroy(_brightnessProfile);
            }
            if (_pipeline != null)
            {
                QualitySettings.renderPipeline = _originalQualityPipeline;
                Destroy(_pipeline);
            }
        }
    }
}

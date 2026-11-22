using System;
using System.Collections;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Base.GameSettingsMenu;

namespace Base
{
    internal sealed class ScreenTools : MonoBehaviour
    {
        public static ScreenTools Instance { get; private set; }

        private TMP_Text _fpsLabel;
        private TMP_Text _captureLabel;
        private Canvas _saveStatusCanvas;
        private LocalizationIndex _translations;
        private int _frames;
        private double _sampleAt;
        private float _hideNoticeAt;
        private bool _preview;
        private bool _capturing;

        internal static void Create(Transform owner, TMP_FontAsset font)
        {
            var overlay = new GameObject("Screen Tools", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            overlay.transform.SetParent(owner, false);
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 610;
            var scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 1;
            Instance = overlay.AddComponent<ScreenTools>();
            Instance.Initialize(font);
        }

        private void Initialize(TMP_FontAsset font)
        {
            _translations = Resources.Load<LocalizationIndex>("MasterData/LocalizationIndex");
            _saveStatusCanvas = transform.parent.GetComponentInChildren<SaveStatusView>(true)?.GetComponent<Canvas>();
            var overlay = (RectTransform)transform;
            _fpsLabel = AddPanel(overlay, font, "FPS", 122, 18);
            _captureLabel = AddPanel(overlay, font, "Screenshot", 440, 63);
        }

        private static TMP_Text AddPanel(RectTransform parent, TMP_FontAsset font, string name, int width, int top)
        {
            var panel = Box(parent, name, 0, 0, width, 38);
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.up;
            panel.anchoredPosition = new Vector2(18, -top);
            AddImage(panel, new Color32(22, 29, 41, 232));
            var label = MakeLabel(Box(panel, "Label", 10, 0, width - 20, 38), font, 16);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = 12;
            label.fontSizeMax = 16;
            panel.gameObject.SetActive(false);
            return label;
        }

        internal void SetPreview(bool preview)
        {
            _preview = preview;
            RefreshSaveStatusVisibility();
        }

        internal void Capture()
        {
            if (!_capturing)
                StartCoroutine(CaptureFrame());
        }

        private void Update()
        {
            if (Application.isFocused && Keyboard.current?.f12Key.wasPressedThisFrame == true)
                Capture();

            var now = Time.realtimeSinceStartupAsDouble;
            _frames++;
            if (now >= _sampleAt + 0.5)
            {
                _fpsLabel.text = $"{Mathf.RoundToInt((float)(_frames / (now - _sampleAt)))} FPS";
                _sampleAt = now;
                _frames = 0;
            }
            _fpsLabel.transform.parent.gameObject.SetActive(!_preview && !_capturing && GameSettings.Instance.Data.ShowFps);
            if (Time.unscaledTime >= _hideNoticeAt)
                _captureLabel.transform.parent.gameObject.SetActive(false);
        }

        private IEnumerator CaptureFrame()
        {
            _capturing = true;
            RefreshSaveStatusVisibility();
            _fpsLabel.transform.parent.gameObject.SetActive(false);
            _captureLabel.transform.parent.gameObject.SetActive(false);
            yield return new WaitForEndOfFrame();
            SaveFrame();
            _capturing = false;
            RefreshSaveStatusVisibility();
        }

        private void RefreshSaveStatusVisibility()
        {
            if (_saveStatusCanvas != null)
                _saveStatusCanvas.enabled = !_preview && !_capturing;
        }

        private void SaveFrame()
        {
            Texture2D image = null;
            try
            {
                var folder = Path.Combine(SaveDataMaster.Instance.SaveDirectory, "Screenshots");
                Directory.CreateDirectory(folder);
                var name = $"Screenshot_{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}_{Guid.NewGuid():N}.png";
                image = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder, name), image.EncodeToPNG());
                ShowNotice("screenshot_saved");
            }
            catch (Exception exception)
            {
                Debug.LogWarning(exception.Message, this);
                ShowNotice("screenshot_failed");
            }
            finally
            {
                if (image != null)
                    Destroy(image);
            }
        }

        private void ShowNotice(string id)
        {
            var language = SaveDataMaster.Instance.LanguageData.SavedLanguage;
            _captureLabel.text = _translations.TryGetText(id, language, out var value) ? value : id;
            _captureLabel.transform.parent.gameObject.SetActive(true);
            _hideNoticeAt = Time.unscaledTime + 3;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }
    }
}

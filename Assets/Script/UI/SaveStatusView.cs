using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Base.GameSettingsMenu;

namespace Base
{
    internal sealed class SaveStatusView : MonoBehaviour
    {
        private SaveDataMaster _save;
        private LocalizationIndex _translations;
        private TMP_Text _label;
        private GameObject _panel;
        private SaveStatus? _result;
        private float _nextUpdate;
        private bool _saving;

        internal static void Create(Transform owner, TMP_FontAsset font)
        {
            var canvasObject = new GameObject("Save Status", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(owner, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 600;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 1;
            canvasObject.AddComponent<SaveStatusView>().Initialize(font);
        }

        private void Initialize(TMP_FontAsset font)
        {
            var panel = Box((RectTransform)transform, "Status", 0, 0, 290, 42);
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.one;
            panel.anchoredPosition = new Vector2(-24, -18);
            AddImage(panel, new Color32(22, 29, 41, 242));
            _label = MakeLabel(Box(panel, "Label", 16, 0, 258, 42), font, 20);
            _label.textWrappingMode = TextWrappingModes.NoWrap;
            _label.enableAutoSizing = true;
            _label.fontSizeMin = 14;
            _label.fontSizeMax = 20;
            _panel = panel.gameObject;
            _panel.SetActive(false);
            _translations = Resources.Load<LocalizationIndex>("MasterData/LocalizationIndex");
            _save = SaveDataMaster.Instance;
            _save.StatusChanged += Display;
        }

        private void Display(SaveStatus status)
        {
            if (status == SaveStatus.Saving)
            {
                _saving = true;
                _result = null;
                _nextUpdate = Time.unscaledTime + 0.25f;
                Show("save_status_saving");
            }
            else if (_saving && (status == SaveStatus.Saved || status == SaveStatus.ManualSaved || status == SaveStatus.Failed))
            {
                _result = status;
            }
            else
            {
                ShowResult(status);
            }
        }

        private void ShowResult(SaveStatus status)
        {
            _result = null;
            _saving = false;
            if (status == SaveStatus.Saved)
            {
                _panel.SetActive(false);
                return;
            }

            _nextUpdate = Time.unscaledTime + (status == SaveStatus.Failed || status == SaveStatus.DeleteFailed ? 5f : 2.5f);
            Show(status switch
            {
                SaveStatus.ManualSaved => "save_status_saved",
                SaveStatus.Failed => "save_status_failed",
                SaveStatus.Deleted => "save_status_deleted",
                _ => "save_status_delete_failed",
            });
        }

        private void Show(string id)
        {
            _label.text = _translations.TryGetText(id, _save.LanguageData.SavedLanguage, out var text) ? text : id;
            _panel.SetActive(true);
        }

        private void Update()
        {
            if (!_panel.activeSelf || Time.unscaledTime < _nextUpdate)
                return;

            if (_result.HasValue)
                ShowResult(_result.Value);
            else if (!_saving)
                _panel.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_save != null)
                _save.StatusChanged -= Display;
        }
    }
}

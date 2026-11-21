using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Base.GameSettingsMenu;
using Object = UnityEngine.Object;

namespace Base
{
    internal sealed class TitleScreenControls
    {
        private readonly RectTransform _title;
        private readonly TMP_FontAsset _font;
        private readonly LocalizationIndex _translations;
        private readonly Action _refreshTitle;
        private readonly TMP_Text _lastPlayed;
        private RectTransform _settingsRoot;
        private CanvasGroup _settingsGroup;
        private GameSettingsMenu _settingsMenu;
        private RectTransform _confirmationRoot;
        private bool _deleteChordHeld;

        public bool IsModalOpen => _confirmationRoot != null || SettingsOpen;
        private bool SettingsOpen => _settingsRoot != null && _settingsRoot.gameObject.activeSelf;

        public TitleScreenControls(RectTransform title, TMP_FontAsset font, Action refreshTitle)
        {
            _title = title;
            _font = font;
            _refreshTitle = refreshTitle;
            _translations = Resources.Load<LocalizationIndex>("MasterData/LocalizationIndex");
            var rect = Box(title, "Last Played", 0, 0, 600, 36);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(32, 18);
            _lastPlayed = MakeLabel(rect, font, 22);
            Refresh();
        }

        public void Tick(bool canOpen)
        {
            _settingsMenu?.Tick();
            if (Keyboard.current is not Keyboard keyboard)
                return;

            var chordHeld = (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed)
                && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed)
                && keyboard.lKey.isPressed && keyboard.dKey.isPressed && !keyboard.altKey.isPressed;
            var chordPressed = chordHeld && !_deleteChordHeld;
            _deleteChordHeld = chordHeld;
            if (!canOpen)
                return;

            if (chordPressed)
                OpenConfirmation();
            else if (keyboard.escapeKey.wasPressedThisFrame)
            {
                if (_confirmationRoot != null)
                    CloseConfirmation();
                else if (SettingsOpen)
                    CloseSettings();
            }
        }

        public void OpenSettings()
        {
            if (IsModalOpen)
                return;

            if (_settingsRoot == null)
            {
                _settingsRoot = Cover("Title Settings");
                _settingsGroup = _settingsRoot.gameObject.AddComponent<CanvasGroup>();
                _settingsMenu = new GameSettingsMenu(_settingsRoot, _font, CloseSettings, deleteSave: OpenConfirmation);
                GameSettings.Instance.Changed += _settingsMenu.Refresh;
            }
            _settingsRoot.gameObject.SetActive(true);
            _settingsMenu.Open();
            _refreshTitle();
        }

        public void Refresh()
        {
            var progress = SaveDataMaster.Instance.Data.Progress;
            _lastPlayed.gameObject.SetActive(progress != null);
            if (progress == null)
                return;

            var language = SaveDataMaster.Instance.LanguageData.SavedLanguage;
            var date = "—";
            if (progress.LastPlayedUnixSeconds > 0 && progress.LastPlayedUnixSeconds <= 253402300799)
            {
                var culture = CultureInfo.GetCultureInfo(language == LanguageData.LanguageType.Japanese ? "ja-JP" : "en-US");
                date = DateTimeOffset.FromUnixTimeSeconds(progress.LastPlayedUnixSeconds).ToLocalTime().ToString("g", culture);
            }
            _lastPlayed.text = string.Format(Translate("title_last_played"), date);
        }

        public void Close()
        {
            if (_confirmationRoot != null)
                CloseConfirmation();
            if (SettingsOpen)
                CloseSettings();
        }

        public void Dispose()
        {
            if (_settingsMenu != null && GameSettings.Instance != null)
                GameSettings.Instance.Changed -= _settingsMenu.Refresh;
        }

        private void CloseSettings()
        {
            _settingsMenu.Close();
            _settingsRoot.gameObject.SetActive(false);
            _refreshTitle();
        }

        private void OpenConfirmation()
        {
            if (_confirmationRoot != null)
                return;

            if (SettingsOpen)
                _settingsGroup.interactable = false;

            _confirmationRoot = Cover("Delete Save Confirmation");
            AddImage(_confirmationRoot, new Color32(6, 10, 17, 192), true);
            var dialog = Box(_confirmationRoot, "Dialog", 0, 0, 520, 230);
            dialog.anchorMin = dialog.anchorMax = dialog.pivot = new Vector2(0.5f, 0.5f);
            dialog.anchoredPosition = Vector2.zero;
            AddImage(dialog, new Color32(22, 29, 41, 255), true);
            var heading = MakeLabel(Box(dialog, "Title", 24, 14, 472, 50), _font, 28);
            heading.text = Translate("save_delete_action");
            var prompt = MakeLabel(Box(dialog, "Prompt", 24, 68, 472, 82), _font, 20);
            prompt.text = Translate("save_delete_prompt");
            var cancel = DialogButton(dialog, "save_delete_no", 260, CloseConfirmation);
            DialogButton(dialog, "save_delete_yes", 24, DeleteSave).image.color = new Color32(129, 50, 55, 255);
            _refreshTitle();
            EventSystem.current?.SetSelectedGameObject(cancel.gameObject);
        }

        private Button DialogButton(RectTransform dialog, string id, float x, Action clicked)
        {
            var rect = Box(dialog, id, x, 164, 220, 44);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = AddImage(rect, new Color32(45, 59, 77, 255), true);
            button.onClick.AddListener(() => clicked());
            var label = MakeLabel(Box(rect, "Label", 0, 0, 220, 44), _font, 20);
            label.text = Translate(id);
            label.alignment = TextAlignmentOptions.Center;
            return button;
        }

        private void CloseConfirmation()
        {
            _confirmationRoot.gameObject.SetActive(false);
            Object.Destroy(_confirmationRoot.gameObject);
            _confirmationRoot = null;
            if (SettingsOpen)
                _settingsGroup.interactable = true;
            _refreshTitle();
        }

        private void DeleteSave()
        {
            if (SaveDataMaster.Instance.Delete())
            {
                GameSettings.Instance.ReloadAfterSaveDeletion();
                CloseConfirmation();
            }
        }

        private RectTransform Cover(string name)
        {
            var rect = Box(_title, name, 0, 0, 0, 0);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            return rect;
        }

        private string Translate(string id) => _translations.TryGetText(id,
            SaveDataMaster.Instance.LanguageData.SavedLanguage, out var text) ? text : id;
    }
}

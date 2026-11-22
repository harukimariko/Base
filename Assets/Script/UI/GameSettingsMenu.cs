using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Base
{
    internal sealed class GameSettingsMenu
    {
        private const float WindowWidth = 1160;
        private const float WindowHeight = 650;
        private const float ViewHeight = 532;
        private const float SectionWidth = 826;
        private const float ScrollDuration = 0.2f;
        private const float ScrollPixelsPerTick = 44;
        private static readonly Vector3 ExpandedScrollbarThumbScale = new Vector3(2.25f, 1.25f, 1);

        private static readonly Color Panel = new Color32(22, 29, 41, 255);
        private static readonly Color Surface = new Color32(31, 41, 56, 255);
        private static readonly Color Control = new Color32(45, 59, 77, 255);
        private static readonly Color Accent = new Color32(38, 94, 115, 255);
        private static readonly Color Text = new Color32(240, 245, 250, 255);
        private static readonly Color Muted = new Color32(190, 206, 222, 255);

        private readonly GameSettings _settings;
        private readonly LocalizationIndex _localization;
        private readonly TMP_FontAsset _font;
        private readonly RectTransform _root;
        private readonly RectTransform _window;
        private readonly RectTransform _navigation;
        private readonly RectTransform _content;
        private readonly ScrollRect _scroll;
        private readonly Scrollbar _scrollbar;
        private readonly Button _dropdownFrame;
        private readonly Button _dropdownOption;
        private readonly RectTransform _dropdownList;
        private readonly Slider _slider;
        private readonly TMP_InputField _search;
        private readonly ScrollRect _resultsScroll;
        private readonly RectTransform _resultsContent;
        private readonly TMP_Text _noResults;
        private readonly List<Section> _sections = new();
        private readonly List<SearchEntry> _searchEntries = new();
        private readonly List<Action> _refresh = new();

        private RectTransform _popup;
        private float _popupScrollPosition;
        private float _scrollFrom;
        private float _scrollTo;
        private float _scrollPosition;
        private double _scrollStartedAt;
        private bool _scrolling;
        private int _selectedSection = -1;

        private GameSettingsData Data => _settings.Data;

        private sealed class Section
        {
            public string LabelId;
            public RectTransform Root;
            public Button Navigation;
            public float Top;
            public float Height;
            public float NextRow = 62;
        }

        private sealed class SearchEntry
        {
            public string LabelId;
            public Section Section;
            public float Offset;
            public RectTransform Result;
            public TMP_Text Label;
        }

        public GameSettingsMenu(RectTransform root, TMP_FontAsset font, Action close, Action returnToTitle = null,
            Action deleteSave = null, Action manualSave = null, Action preview = null)
        {
            _settings = GameSettings.Instance;
            _root = root;
            _font = font;
            _localization = Resources.Load<LocalizationIndex>("MasterData/LocalizationIndex");
            _dropdownFrame = Resources.Load<GameObject>("Settings/DropdownFrame").GetComponent<Button>();
            _dropdownOption = Resources.Load<GameObject>("Settings/DropdownOption").GetComponent<Button>();
            _dropdownList = Resources.Load<GameObject>("Settings/DropdownList").GetComponent<RectTransform>();
            _slider = Resources.Load<GameObject>("Settings/SettingsSlider").GetComponent<Slider>();

            AddImage(root, new Color32(6, 10, 17, 192), true);
            _window = Box(root, "Settings Window", 0, 0, WindowWidth, WindowHeight);
            _window.anchorMin = _window.anchorMax = _window.pivot = new Vector2(0.5f, 0.5f);
            _window.anchoredPosition = Vector2.zero;
            AddImage(_window, Panel, true);
            LocalizedLabel(_window, "settings_title", 28, 13, 330, 58, 34);
            _search = CreateSearchField();
            if (preview != null)
                MakeButton(_window, "settings_preview_game", 765, 24, 175, 38, preview);
            MakeButton(_window, returnToTitle != null ? "pause_resume" : "settings_close", 956, 24, 176, 38, close);

            var navigationPanel = Box(_window, "Categories", 24, 86, 234, ViewHeight);
            AddImage(navigationPanel, Surface);
            var navigationScroll = CreateScroll(navigationPanel, 12, 12, 210, manualSave != null ? 354 : 402, out _navigation);
            navigationScroll.scrollSensitivity = 40;
            if (manualSave != null)
                MakeButton(navigationPanel, "pause_save_game", 12, 380, 210, 42, manualSave);
            if (returnToTitle != null)
                MakeButton(navigationPanel, "pause_return_to_title", 12, 428, 210, 42, returnToTitle);
            MakeButton(navigationPanel, "settings_quit_game", 12, 476, 210, 42, () =>
            {
                _settings.FlushSave();
                TitleManager.QuitGame();
            }, "ui_title_quitbutton");

            _scroll = CreateScroll(_window, 280, 86, SectionWidth, ViewHeight, out _content);
            var scrollbarPrefab = Resources.Load<GameObject>("Settings/SettingsScrollbar").GetComponent<Scrollbar>();
            _scrollbar = Object.Instantiate(scrollbarPrefab, _window);
            Place((RectTransform)_scrollbar.transform, 1110, 86, 22, ViewHeight);
            _scrollbar.direction = Scrollbar.Direction.BottomToTop;
            _scroll.verticalScrollbar = _scrollbar;
            BindScrollbarInput();
            _scroll.onValueChanged.AddListener(_ =>
            {
                if (_popup != null && Mathf.Abs(_content.anchoredPosition.y - _popupScrollPosition) > 0.5f)
                    DismissDropdown();
                UpdateVisibleSections();
            });

            _resultsScroll = CreateScroll(_window, 280, 86, SectionWidth + 26, ViewHeight, out _resultsContent);
            _resultsScroll.GetComponent<Image>().color = Surface;
            _noResults = LocalizedLabel(_resultsContent, "settings_search_empty", 18, 0, SectionWidth - 36, 58, 21);
            BuildSections(deleteSave);
            BuildSearchResults();
            _search.onValueChanged.AddListener(_ => UpdateSearch());
            _navigation.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, _sections.Count * 54);
            var last = _sections[_sections.Count - 1];
            _content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, last.Top + Mathf.Max(last.Height, ViewHeight));
            Refresh();
            UpdateVisibleSections();
        }

        public void Open()
        {
            var input = EventSystem.current?.GetComponent<InputSystemUIInputModule>();
            _scroll.scrollSensitivity = input != null && input.scrollDeltaPerTick > 0
                ? ScrollPixelsPerTick / input.scrollDeltaPerTick
                : ScrollPixelsPerTick;
            _resultsScroll.scrollSensitivity = _scroll.scrollSensitivity;
            Resize();
            Refresh();
            UpdateVisibleSections();
        }

        public void Close()
        {
            _scrolling = false;
            SetScrollbarThumbExpanded(false);
            DismissDropdown();
            _search.DeactivateInputField();
            _settings.StopAudioPreview();
            _settings.FlushSave();
        }

        public void Tick()
        {
            if (!_root.gameObject.activeInHierarchy)
                return;

            Resize();
            if (!_scrolling)
                return;

            if (Mathf.Abs(_content.anchoredPosition.y - _scrollPosition) > 0.5f)
            {
                _scrolling = false;
                return;
            }

            var elapsed = Time.realtimeSinceStartupAsDouble - _scrollStartedAt;
            var t = Mathf.Clamp01((float)(elapsed / ScrollDuration));
            _scrollPosition = Mathf.Lerp(_scrollFrom, _scrollTo, Mathf.SmoothStep(0, 1, t));
            _scroll.verticalNormalizedPosition = 1 - _scrollPosition / (_content.rect.height - ViewHeight);
            _scrolling = t < 1;
            UpdateVisibleSections();
        }

        public void Refresh()
        {
            foreach (var refresh in _refresh)
                refresh();
            UpdateSearch();
        }

        private TMP_InputField CreateSearchField()
        {
            var rect = Box(_window, "Settings Search", 375, 24, 374, 38);
            var background = AddImage(rect, Control, true);
            var textArea = Box(rect, "Text Area", 9, 1, 356, 36);
            textArea.gameObject.AddComponent<RectMask2D>();
            var text = Label(textArea, "Text", 0, 0, 356, 36, 19);
            text.richText = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            var input = rect.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = background;
            input.textViewport = textArea;
            input.textComponent = text;
            input.placeholder = LocalizedLabel(textArea, "settings_search", 0, 0, 356, 36, 19);
            input.characterLimit = 80;
            return input;
        }

        private void BuildSearchResults()
        {
            foreach (var entry in _searchEntries)
            {
                entry.Result = Box(_resultsContent, entry.LabelId, 10, 0, SectionWidth, 42);
                var button = entry.Result.gameObject.AddComponent<Button>();
                button.targetGraphic = AddImage(entry.Result, Control, true);
                button.onClick.AddListener(() => JumpTo(entry.Section, entry.Offset - 14));
                entry.Label = Label(entry.Result, "Label", 14, 0, SectionWidth - 28, 42, 19);
            }
        }

        private void UpdateSearch()
        {
            var query = _search.text.Trim();
            var searching = query.Length > 0;
            _resultsScroll.gameObject.SetActive(searching);
            _scroll.gameObject.SetActive(!searching);
            _scrollbar.gameObject.SetActive(!searching);
            if (!searching)
                return;

            DismissDropdown();
            _scrolling = false;
            var top = 10f;
            foreach (var entry in _searchEntries)
            {
                var name = Localize(entry.LabelId);
                var category = Localize(entry.Section.LabelId);
                var match = name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    category.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                entry.Result.gameObject.SetActive(match);
                if (!match)
                    continue;

                entry.Label.text = $"{category}   ›   {name}";
                entry.Result.anchoredPosition = new Vector2(10, -top);
                top += 48;
            }
            _noResults.gameObject.SetActive(top == 10);
            _resultsContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(ViewHeight, top));
            _resultsScroll.StopMovement();
            _resultsScroll.verticalNormalizedPosition = 1;
        }

        private void BindScrollbarInput()
        {
            var hitArea = _scrollbar.handleRect;
            AddImage(hitArea, Color.clear, true);
            var trigger = _scrollbar.gameObject.AddComponent<EventTrigger>();
            Register(EventTriggerType.PointerDown, data =>
            {
                var pointer = (PointerEventData)data;
                if (pointer.button != PointerEventData.InputButton.Left)
                    return;

                _scrolling = false;
                SetScrollbarThumbExpanded(pointer.pointerPressRaycast.gameObject == hitArea.gameObject);
            });
            Register(EventTriggerType.BeginDrag, data =>
            {
                if (((PointerEventData)data).button == PointerEventData.InputButton.Left)
                    SetScrollbarThumbExpanded(true);
            });
            Register(EventTriggerType.Deselect, _ => SetScrollbarThumbExpanded(false));
            Register(EventTriggerType.Scroll, data =>
            {
                _scrolling = false;
                _scroll.OnScroll((PointerEventData)data);
            });

            void Register(EventTriggerType eventId, UnityEngine.Events.UnityAction<BaseEventData> callback)
            {
                var entry = new EventTrigger.Entry { eventID = eventId };
                entry.callback.AddListener(callback);
                trigger.triggers.Add(entry);
            }
        }

        private void SetScrollbarThumbExpanded(bool expanded)
        {
            _scrollbar.targetGraphic.rectTransform.localScale = expanded ? ExpandedScrollbarThumbScale : Vector3.one;
        }

        private void BuildSections(Action deleteSave)
        {
            var defaults = new GameSettingsData();
            var game = AddSection("settings_game");
            AddDropdown(game, "settings_language", new[] { "日本語", "English" },
                () => (int)_settings.Language.Language.Value,
                index => _settings.Language.Language.Value = (LanguageData.LanguageType)index);
            AddOnOffButtons(game, "settings_topmost", () => Data.AlwaysOnTop, enabled =>
                {
                    Data.AlwaysOnTop = enabled;
                    _settings.ApplyAlwaysOnTop();
                }, GameSettings.SupportsAlwaysOnTop || Application.isEditor);
            AddOnOffButtons(game, "settings_auto_save", () => Data.AutoSaveEnabled, SetAutoSave);
            AddOnOffButtons(game, "settings_pause_on_focus_loss", () => Data.PauseOnFocusLoss,
                enabled => Data.PauseOnFocusLoss = enabled);
            var windows = GameSettings.SupportsAlwaysOnTop || Application.platform == RuntimePlatform.WindowsEditor;
            AddOnOffButtons(game, "settings_remember_window", () => !Data.ForgetWindowPosition, enabled =>
            {
                Data.ForgetWindowPosition = !enabled;
                Data.HasWindowPosition = false;
            }, windows);
            AddOnOffButtons(game, "settings_snap_window", () => Data.SnapWindowEdges,
                enabled => Data.SnapWindowEdges = enabled, windows);
            if (deleteSave != null)
            {
                var row = AddRow(game, "settings_save_data");
                MakeButton(row, "save_delete_action", 474, 8, 302, 39, deleteSave);
            }
            FinishSection(game, () =>
            {
                Data.AlwaysOnTop = defaults.AlwaysOnTop;
                _settings.ApplyAlwaysOnTop();
                SetAutoSave(defaults.AutoSaveEnabled);
                Data.PauseOnFocusLoss = defaults.PauseOnFocusLoss;
                Data.ForgetWindowPosition = defaults.ForgetWindowPosition;
                Data.SnapWindowEdges = defaults.SnapWindowEdges;
            });

            var graphics = AddSection("settings_graphics");
            AddSlider(graphics, "settings_brightness", GameSettingsData.MinBrightness, GameSettingsData.MaxBrightness,
                () => Data.BrightnessPercent, value =>
                {
                    Data.BrightnessPercent = value;
                    _settings.ApplyBrightness();
                });
            AddOnOffButtons(graphics, "settings_show_fps", () => Data.ShowFps, enabled => Data.ShowFps = enabled);
            AddFrameRate(graphics, "settings_active_fps", GameSettingsData.ActiveFrameRates,
                () => Data.ActiveFps, fps => Data.ActiveFps = fps);
            AddFrameRate(graphics, "settings_inactive_fps", GameSettingsData.InactiveFrameRates,
                () => Data.InactiveFps, fps => Data.InactiveFps = fps);
            AddDropdown(graphics, "settings_window_size",
                GameSettingsData.WindowSizes.Select(size => $"{size.x} × {size.y}").ToArray(),
                () => Data.WindowSizeIndex, index =>
                {
                    Data.WindowSizeIndex = index;
                    if (!Data.Fullscreen)
                        _settings.ApplyWindow();
                });
            AddDropdown(graphics, "settings_window_mode", () => Options("settings_windowed", "settings_fullscreen"),
                () => Data.Fullscreen ? 1 : 0, index =>
                {
                    Data.Fullscreen = index == 1;
                    _settings.ApplyWindow();
                });
            AddSlider(graphics, "settings_render_scale", 35, 150, () => Data.RenderPercent, value =>
            {
                Data.RenderPercent = value;
                _settings.ApplyRenderScale();
            });
            FinishSection(graphics, () =>
            {
                Data.BrightnessPercent = defaults.BrightnessPercent;
                Data.ShowFps = defaults.ShowFps;
                Data.ActiveFps = defaults.ActiveFps;
                Data.InactiveFps = defaults.InactiveFps;
                Data.WindowSizeIndex = defaults.WindowSizeIndex;
                Data.Fullscreen = defaults.Fullscreen;
                Data.RenderPercent = defaults.RenderPercent;
                _settings.ApplyFrameRate();
                _settings.ApplyWindow();
                _settings.ApplyRenderScale();
                _settings.ApplyBrightness();
            });

            var sound = AddSection("settings_sound");
            AddVolume(sound, "settings_master_volume", () => Data.MasterVolume, value => Data.MasterVolume = value,
                () => Data.MasterMuted, muted => Data.MasterMuted = muted, "Master");
            AddVolume(sound, "settings_bgm_volume", () => Data.BGMVolume, value => Data.BGMVolume = value,
                () => Data.BGMMuted, muted => Data.BGMMuted = muted, "BGM");
            AddVolume(sound, "settings_system_se_volume", () => Data.SystemSEVolume, value => Data.SystemSEVolume = value,
                () => Data.SystemSEMuted, muted => Data.SystemSEMuted = muted, "SystemSE");
            FinishSection(sound, () =>
            {
                Data.MasterVolume = defaults.MasterVolume;
                Data.BGMVolume = defaults.BGMVolume;
                Data.SystemSEVolume = defaults.SystemSEVolume;
                Data.MasterMuted = defaults.MasterMuted;
                Data.BGMMuted = defaults.BGMMuted;
                Data.SystemSEMuted = defaults.SystemSEMuted;
                _settings.ApplyAudio();
            });

            var help = AddSection("settings_help");
            AddRow(help, "settings_controls");
            AddRow(help, "settings_screenshot");
            FinishSection(help, null);
        }

        private void AddOnOffButtons(Section section, string id, Func<bool> get, Action<bool> set, bool interactable = true)
        {
            var row = AddRow(section, id);
            var on = MakeButton(row, "settings_on", 474, 8, 146, 39, () => Select(true));
            var off = MakeButton(row, "settings_off", 630, 8, 146, 39, () => Select(false));
            on.interactable = off.interactable = interactable;
            _refresh.Add(() =>
            {
                var enabled = get();
                on.image.color = enabled ? Accent : Control;
                off.image.color = enabled ? Control : Accent;
            });

            void Select(bool enabled)
            {
                if (enabled == get())
                    return;

                set(enabled);
                _settings.NotifyChanged();
            }
        }

        private void SetAutoSave(bool enabled)
        {
            if (Data.AutoSaveEnabled == enabled)
                return;

            Data.AutoSaveEnabled = enabled;
            if (enabled)
                GameProgress.Instance.AutoSave();
        }

        private void AddFrameRate(Section section, string id, int[] choices, Func<int> get, Action<int> set)
        {
            AddDropdown(section, id, choices.Select(fps => $"{fps} FPS").ToArray(),
                () => Array.IndexOf(choices, get()), index =>
                {
                    set(choices[index]);
                    _settings.ApplyFrameRate();
                });
        }

        private void AddVolume(Section section, string id, Func<int> getVolume, Action<int> setVolume,
            Func<bool> getMuted, Action<bool> setMuted, string previewGroup)
        {
            var row = AddRow(section, id);
            var slider = AddPercentSlider(row, 0, 200, () => getMuted() ? 0 : getVolume(), value =>
                {
                    setVolume(value);
                    _settings.ApplyAudio();
                }, sliderX: 492, sliderWidth: 128, percentX: 625);
            var button = MakeButton(row, "settings_mute", 350, 8, 134, 39, () =>
                {
                    setMuted(!getMuted());
                    _settings.ApplyAudio();
                    _settings.NotifyChanged();
                }, getLabelId: () => getMuted() ? "settings_unmute" : "settings_mute");
            MakeButton(row, "settings_audio_preview", 704, 8, 72, 39, () => _settings.PreviewAudio(previewGroup));
            _refresh.Add(() =>
            {
                var isMuted = getMuted();
                slider.interactable = !isMuted;
                button.image.color = isMuted ? Accent : Control;
            });
        }

        private Section AddSection(string id)
        {
            var top = _sections.Count == 0 ? 0 : _sections[_sections.Count - 1].Top + _sections[_sections.Count - 1].Height + 14;
            var section = new Section { LabelId = id, Top = top, Root = Box(_content, id, 0, top, SectionWidth, 0) };
            AddImage(section.Root, Surface);
            LocalizedLabel(section.Root, id, 22, 10, 770, 46, 29);
            section.Navigation = MakeButton(_navigation, id, 0, _sections.Count * 54, 210, 46, () => JumpTo(section));
            _sections.Add(section);
            return section;
        }

        private RectTransform AddRow(Section section, string id)
        {
            _searchEntries.Add(new SearchEntry { LabelId = id, Section = section, Offset = section.NextRow });
            var row = Box(section.Root, id, 18, section.NextRow, 790, 55);
            AddImage(row, Panel);
            LocalizedLabel(row, id, 14, 0, 370, 55, 21);
            section.NextRow += 61;
            return row;
        }

        private void FinishSection(Section section, Action reset)
        {
            var button = MakeButton(section.Root, "settings_reset", 18, section.NextRow + 6, 230, 40, () =>
            {
                reset?.Invoke();
                _settings.NotifyChanged();
            });
            button.interactable = reset != null;
            section.Height = section.NextRow + 64;
            section.Root.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, section.Height);
        }

        private void AddDropdown(Section section, string id, string[] options, Func<int> get, Action<int> set)
            => AddDropdown(section, id, () => options, get, set);

        private void AddDropdown(Section section, string id, Func<string[]> options, Func<int> get, Action<int> set, bool interactable = true)
        {
            var row = AddRow(section, id);
            var frame = Object.Instantiate(_dropdownFrame, row);
            var rect = (RectTransform)frame.transform;
            Place(rect, 474, 8, 302, 39);
            var label = Label(rect, "Value", 12, 0, 248, 39, 20);
            Label(rect, "Expand", 268, 0, 25, 39, 15).text = "▼";
            frame.interactable = interactable;
            _refresh.Add(() => label.text = options()[get()]);
            frame.onClick.AddListener(() => ShowDropdown(rect, options(), get(), index =>
            {
                set(index);
                _settings.NotifyChanged();
            }));
        }

        private void AddSlider(Section section, string id, int min, int max, Func<int> get, Action<int> set)
            => AddPercentSlider(AddRow(section, id), min, max, get, set);

        private Slider AddPercentSlider(RectTransform row, int min, int max, Func<int> get, Action<int> set,
            float sliderX = 414, float sliderWidth = 282, float percentX = 708)
        {
            var slider = Object.Instantiate(_slider, row);
            Place((RectTransform)slider.transform, sliderX, 9, sliderWidth, 37);
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = true;
            var label = Label(row, "Percent", percentX, 0, 68, 55, 20);
            label.alignment = TextAlignmentOptions.MidlineRight;
            label.color = Muted;
            _refresh.Add(() =>
            {
                var value = get();
                slider.SetValueWithoutNotify(value);
                label.text = $"{value}%";
            });
            slider.onValueChanged.AddListener(value =>
            {
                set(Mathf.RoundToInt(value));
                _settings.NotifyChanged();
            });
            return slider;
        }

        private void ShowDropdown(RectTransform anchor, string[] options, int selected, Action<int> choose)
        {
            DismissDropdown();
            _scrolling = false;
            _popupScrollPosition = _content.anchoredPosition.y;
            _popup = Box(_window, "Dropdown Overlay", 0, 0, WindowWidth, WindowHeight);
            var blocker = _popup.gameObject.AddComponent<Button>();
            blocker.targetGraphic = AddImage(_popup, Color.clear, true);
            blocker.transition = Selectable.Transition.None;
            blocker.navigation = new Navigation { mode = Navigation.Mode.None };
            blocker.onClick.AddListener(DismissDropdown);

            var point = _window.InverseTransformPoint(anchor.TransformPoint(new Vector3(0, -anchor.rect.height)));
            var height = options.Length * 39 + 8;
            var y = WindowHeight / 2 - point.y + 3;
            if (y + height > WindowHeight - 18)
                y -= height + anchor.rect.height + 6;
            var list = Object.Instantiate(_dropdownList, _popup);
            Place(list, point.x + WindowWidth / 2, y, 302, height);
            for (var i = 0; i < options.Length; i++)
            {
                var index = i;
                var option = Object.Instantiate(_dropdownOption, list);
                var rect = (RectTransform)option.transform;
                Place(rect, 4, 4 + i * 39, 294, 38);
                if (i == selected)
                    option.image.color = Accent;
                Label(rect, "Value", 10, 0, 274, 38, 20).text = options[i];
                option.onClick.AddListener(() =>
                {
                    DismissDropdown();
                    choose(index);
                });
            }
        }

        private void DismissDropdown()
        {
            if (_popup == null)
                return;

            _popup.gameObject.SetActive(false);
            Object.Destroy(_popup.gameObject);
            _popup = null;
        }

        private void JumpTo(Section section, float offset = 0)
        {
            if (_search.text.Length > 0)
                _search.text = "";
            DismissDropdown();
            _scroll.StopMovement();
            _scrollStartedAt = Time.realtimeSinceStartupAsDouble;
            _scrollFrom = _scrollPosition = _content.anchoredPosition.y;
            _scrollTo = Mathf.Clamp(section.Top + offset, 0, _content.rect.height - ViewHeight);
            _scrolling = true;
        }

        private void UpdateVisibleSections()
        {
            var top = _content.anchoredPosition.y;
            var selected = 0;
            for (var i = 0; i < _sections.Count; i++)
            {
                var section = _sections[i];
                section.Root.gameObject.SetActive(section.Top < top + ViewHeight && section.Top + section.Height > top);
                if (section.Top <= top + 1)
                    selected = i;
            }

            if (_selectedSection == selected)
                return;

            if (_selectedSection >= 0)
                _sections[_selectedSection].Navigation.image.color = Control;
            _sections[selected].Navigation.image.color = Accent;
            _selectedSection = selected;
        }

        private void Resize()
        {
            var scale = Mathf.Min(_root.rect.width * 0.92f / WindowWidth, _root.rect.height * 0.90f / WindowHeight);
            if (scale > 0 && !Mathf.Approximately(_window.localScale.x, scale))
                _window.localScale = new Vector3(scale, scale, 1);
        }

        private string Localize(string id, string fallbackId = null)
        {
            var language = _settings.Language.Language.Value;
            if (_localization.TryGetText(id, language, out var text))
                return text;
            if (fallbackId != null && _localization.TryGetText(fallbackId, language, out var fallback))
                return fallback;
            return id;
        }

        private string[] Options(params string[] ids) => ids.Select(id => Localize(id)).ToArray();

        private TMP_Text LocalizedLabel(RectTransform parent, string id, float x, float y, float width, float height, float size,
            string fallbackId = null)
        {
            var label = Label(parent, id, x, y, width, height, size);
            _refresh.Add(() => label.text = Localize(id, fallbackId));
            return label;
        }

        private TMP_Text Label(RectTransform parent, string name, float x, float y, float width, float height, float size)
        {
            return MakeLabel(Box(parent, name, x, y, width, height), _font, size);
        }

        internal static TMP_Text MakeLabel(RectTransform rect, TMP_FontAsset font, float size)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.color = Text;
            label.raycastTarget = false;
            return label;
        }

        private Button MakeButton(RectTransform parent, string id, float x, float y, float width, float height, Action clicked,
            string fallbackId = null, Func<string> getLabelId = null)
        {
            var rect = Box(parent, id, x, y, width, height);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = AddImage(rect, Control, true);
            button.onClick.AddListener(() => clicked());
            var label = Label(rect, id, 8, 0, width - 16, height, 19);
            label.alignment = TextAlignmentOptions.Center;
            _refresh.Add(() => label.text = Localize(getLabelId?.Invoke() ?? id, fallbackId));
            return button;
        }

        private static ScrollRect CreateScroll(RectTransform parent, float x, float y, float width, float height, out RectTransform content)
        {
            var viewport = Box(parent, "Viewport", x, y, width, height);
            AddImage(viewport, Color.clear, true);
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Box(viewport, "Content", 0, 0, width, 0);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.inertia = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = ScrollPixelsPerTick;
            return scroll;
        }

        internal static RectTransform Box(RectTransform parent, string name, float x, float y, float width, float height)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            Place(rect, x, y, width, height);
            return rect;
        }

        internal static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        internal static Image AddImage(RectTransform rect, Color color, bool raycast = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }
    }
}

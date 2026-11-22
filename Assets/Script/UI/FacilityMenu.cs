using Cysharp.Threading.Tasks;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Base.GameSettingsMenu;

namespace Base
{
    public class FacilityMenu : MonoBehaviour, IUserInterface
    {
        [SerializeField] private Button _openButton;
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private float _fadeDuration = 0.3f;
        [SerializeField] private TMP_FontAsset _font;

        private Tween _tween;
        private GameSettingsMenu _menu;
        private GameManager _gameManager;
        private bool _open;
        private bool _returningToTitle;
        private GameObject _previewInput;

        void IUserInterface.Start()
        {
            _gameManager = GetComponentInParent<GameManager>();
            _openButton.OnClickAsObservable().Subscribe(_ =>
            {
                OpenCanvas().Forget();
            }).AddTo(this);
            _canvasGroup.alpha = 0.0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.gameObject.SetActive(false);
        }

        void IUserInterface.Update()
        {
            if (_previewInput != null && _previewInput.activeSelf)
            {
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true ||
                    Gamepad.current?.startButton.wasPressedThisFrame == true)
                    SetPreview(false);
                return;
            }
            _menu?.Tick();
            if (_returningToTitle || (Keyboard.current?.escapeKey.wasPressedThisFrame != true
                && Gamepad.current?.startButton.wasPressedThisFrame != true))
                return;

            if (_open)
                CloseCanvas().Forget();
            else
                OpenCanvas().Forget();
        }

        private async UniTask OpenCanvas()
        {
            if (_open || _returningToTitle)
                return;

            if (_menu == null)
            {
                _menu = new GameSettingsMenu((RectTransform)_canvasGroup.transform, _font,
                    () => CloseCanvas().Forget(), () => ReturnToTitleAsync().Forget(),
                    manualSave: GameProgress.Instance.ManualSave, preview: () => SetPreview(true));
                GameSettings.Instance.Changed += _menu.Refresh;
            }

            _open = true;
            _gameManager.SetPaused(true);
            _tween.Kill();
            _tween = null;

            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = true;
            _canvasGroup.gameObject.SetActive(true);
            _menu.Open();

            var sequence = DOTween.Sequence().SetUpdate(true);
            _tween = sequence.Join(_canvasGroup.DOFade(1.0f, _fadeDuration));
            await sequence.ToUniTask();

            if (this != null && _tween == sequence)
            {
                _canvasGroup.interactable = true;
            }
        }

        private void SetPreview(bool enabled)
        {
            if (enabled && (!_open || _returningToTitle))
                return;
            if (_previewInput == null)
            {
                if (!enabled)
                    return;
                var rect = Box((RectTransform)_canvasGroup.transform.parent, "Restore Pause Menu", 0, 0, 0, 0);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.SetAsLastSibling();
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = AddImage(rect, Color.clear, true);
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => SetPreview(false));
                _previewInput = rect.gameObject;
            }

            EventSystem.current?.SetSelectedGameObject(null);
            if (enabled)
                _menu.Close();
            _previewInput.SetActive(enabled);
            _canvasGroup.gameObject.SetActive(!enabled);
            _openButton.gameObject.SetActive(!enabled);
            ScreenTools.Instance?.SetPreview(enabled);
            if (!enabled)
                _menu.Open();
        }

        private async UniTask CloseCanvas()
        {
            if (!_open || _returningToTitle)
                return;

            _open = false;
            _tween.Kill();
            _tween = null;

            _canvasGroup.interactable = false;
            _menu.Close();

            var sequence = DOTween.Sequence().SetUpdate(true);
            _tween = sequence.Join(_canvasGroup.DOFade(0.0f, _fadeDuration));
            await sequence.ToUniTask();

            if (this != null && _tween == sequence)
            {
                _canvasGroup.blocksRaycasts = false;
                _canvasGroup.gameObject.SetActive(false);
                _gameManager.SetPaused(false);
            }
        }

        private async UniTask ReturnToTitleAsync()
        {
            if (_returningToTitle)
                return;

            _returningToTitle = true;
            _canvasGroup.interactable = false;
            try
            {
                await _gameManager.ReturnToTitleAsync();
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception, this);
            }
            finally
            {
                _returningToTitle = false;
                if (this != null && _open)
                    _canvasGroup.interactable = true;
            }
        }

        private void OnDisable()
        {
            if (_menu == null)
                return;

            if (_previewInput != null && _previewInput.activeSelf)
            {
                _previewInput.SetActive(false);
                _openButton.gameObject.SetActive(true);
                ScreenTools.Instance?.SetPreview(false);
            }
            _open = false;
            _gameManager.SetPaused(false);
            _tween.Kill();
            _tween = null;
            _menu.Close();
            _canvasGroup.alpha = 0;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_menu != null && GameSettings.Instance != null)
                GameSettings.Instance.Changed -= _menu.Refresh;
        }
    }
}

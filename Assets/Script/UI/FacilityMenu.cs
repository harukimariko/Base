using Cysharp.Threading.Tasks;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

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
                    () => CloseCanvas().Forget(), () => ReturnToTitleAsync().Forget());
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

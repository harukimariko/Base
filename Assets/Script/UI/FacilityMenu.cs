using Cysharp.Threading.Tasks;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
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

        void IUserInterface.Start()
        {
            _openButton.OnClickAsObservable().Subscribe(_ =>
            {
                OpenCanvas().Forget();
            }).AddTo(this);
            _canvasGroup.alpha = 0.0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.gameObject.SetActive(false);
        }

        void IUserInterface.Update() => _menu?.Tick();

        private async UniTask OpenCanvas()
        {
            if (_menu == null)
            {
                _menu = new GameSettingsMenu((RectTransform)_canvasGroup.transform, _font, () => CloseCanvas().Forget());
                GameSettings.Instance.Changed += _menu.Refresh;
            }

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
            }
        }

        private void OnDisable()
        {
            if (_menu == null)
                return;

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

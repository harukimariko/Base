using R3;
using UnityEngine;
using UnityEngine.UI;

namespace Base
{
    public class InteractableUI : MonoBehaviour
    {
        [SerializeField] private RectTransform _rect;
        [SerializeField] Button _button;
        [SerializeField] private Image _baseImage;
        [SerializeField] private Image _activeImage;
        private bool _active = false;

        // Start is called once before the first execution of Update after the MonoBehaviour is created
        void Start()
        {
            _button.OnClickAsObservable().Subscribe(_ =>
            {
                if (_active) Deactivate();
                else Activate();
            }).AddTo(this);
        }

        private void Activate()
        {

            _active = true;
        }

        private void Deactivate()
        {

            _active = true;
        }
    }
}
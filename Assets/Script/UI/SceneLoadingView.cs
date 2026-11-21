using System;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;

namespace Base
{
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class SceneLoadingView : MonoBehaviour, IProgress<float>
    {
        [SerializeField] private RectTransform _progressFill;
        [SerializeField, Min(0)] private float _fadeSeconds = 0.18f;

        public void Report(float value)
        {
            if (_progressFill != null)
                _progressFill.anchorMax = new Vector2(Mathf.Clamp01(value), _progressFill.anchorMax.y);
        }

        public static async UniTask LoadAsync(SceneLoadingView prefab, Transform owner, string sceneName, Action onLoaded)
        {
            if (prefab == null)
            {
                await AdditiveSceneLoader.SwitchSceneAsync(sceneName);
                onLoaded();
                return;
            }

            var view = Instantiate(prefab, owner);
            var group = view.GetComponent<CanvasGroup>();
            group.alpha = 0;
            group.blocksRaycasts = true;
            view.Report(0);
            try
            {
                await group.DOFade(1, view._fadeSeconds).SetUpdate(true).SetLink(view.gameObject).ToUniTask();
                await AdditiveSceneLoader.SwitchSceneAsync(sceneName, view);
                onLoaded();
            }
            finally
            {
                if (view != null)
                {
                    await group.DOFade(0, view._fadeSeconds).SetUpdate(true).SetLink(view.gameObject).ToUniTask();
                    if (view != null)
                        Destroy(view.gameObject);
                }
            }
        }
    }
}

using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Base
{
    [RequireComponent(typeof(CanvasGroup), typeof(Animator))]
    public sealed class SceneLoadingView : MonoBehaviour, IProgress<float>
    {
        private static readonly int StartState = Animator.StringToHash("Base Layer.Start");
        private static readonly int LoopState = Animator.StringToHash("Base Layer.Loop");
        private static readonly int EndState = Animator.StringToHash("Base Layer.End");

        [SerializeField] private RectTransform _progressFill;
        private Animator _animator;
        private bool _loopStarted;

        public void Report(float value)
        {
            if (_progressFill != null)
                _progressFill.anchorMax = new Vector2(Mathf.Clamp01(value), _progressFill.anchorMax.y);
        }

        public static async UniTask LoadAsync(SceneLoadingView prefab, Transform owner, string sceneName, Action onLoaded)
        {
            await UniTask.SwitchToMainThread();
            if (prefab == null)
            {
                await AdditiveSceneLoader.SwitchSceneAsync(sceneName);
                onLoaded?.Invoke();
                return;
            }

            var view = Instantiate(prefab, owner);
            try
            {
                view.Begin();
                await AdditiveSceneLoader.SwitchSceneAsync(sceneName, view, view.CanActivateScene);
                onLoaded?.Invoke();
            }
            finally
            {
                if (view != null)
                {
                    try
                    {
                        await view.PlayEndAsync();
                    }
                    finally
                    {
                        if (view != null)
                            Destroy(view.gameObject);
                    }
                }
            }
        }

        private void Begin()
        {
            _animator = GetComponent<Animator>();
            var group = GetComponent<CanvasGroup>();
            group.blocksRaycasts = true;
            Report(0);

            if (!HasLoadingStates())
            {
                // 設定不足でも遷移を止めず、画面を覆ったまま読み込みます。
                Debug.LogWarning("ローディング用 Animator に Start・Loop・End ステートを設定してください。", this);
                _animator = null;
                group.alpha = 1;
                return;
            }

            Play(StartState);
        }

        private bool HasLoadingStates() => _animator.isActiveAndEnabled
            && _animator.runtimeAnimatorController != null
            && _animator.HasState(0, StartState)
            && _animator.HasState(0, LoopState)
            && _animator.HasState(0, EndState);

        private bool CanActivateScene()
        {
            if (this == null || _animator == null || !_animator.isActiveAndEnabled || _loopStarted)
                return true;

            if (HasFinished(StartState))
            {
                Play(LoopState);
                _loopStarted = true;
            }

            // 読み込みが早い場合も、Loop を表示してからシーンを有効化します。
            return false;
        }

        private async UniTask PlayEndAsync()
        {
            if (_animator == null || !_animator.isActiveAndEnabled)
                return;

            await UniTask.WaitUntil(CanActivateScene);
            if (this == null || _animator == null || !_animator.isActiveAndEnabled)
                return;

            Play(EndState);
            await UniTask.WaitUntil(() => this == null || _animator == null || !_animator.isActiveAndEnabled || HasFinished(EndState));
        }

        private void Play(int state)
        {
            _animator.Play(state, 0, 0);
            _animator.Update(0);
        }

        private bool HasFinished(int state)
        {
            var info = _animator.GetCurrentAnimatorStateInfo(0);
            return info.fullPathHash != state || info.normalizedTime >= 1;
        }
    }
}

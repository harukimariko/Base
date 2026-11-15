using System;
using Cysharp.Threading.Tasks;
using R3;
using UnityDebugSheet;
using UnityEngine;

namespace Base
{
    public class DebugSystem : MonoBehaviour
    {
        [SerializeField] private GameManager _gameManager;
        [SerializeField] private DebugSheet _debugSheetPrefab;

        private DebugSheet _debugSheet;
        private DefaultDebugPageBase _page;
        private int _titleButtonId = -1;
        private bool _isReturningToTitle;
        private IDisposable _cursorVisibilitySubscription;

        private void Start()
        {
            if (_gameManager == null)
                _gameManager = GetComponentInParent<GameManager>();

            if (_gameManager == null)
            {
                Debug.LogError("DebugSystemにGameManagerを設定してください。", this);
                return;
            }

            _debugSheet = DebugSheet.Instance;
            if (_debugSheet == null)
            {
                if (_debugSheetPrefab == null)
                {
                    Debug.LogError("DebugSystemにDebugSheetCanvasのPrefabを設定してください。", this);
                    return;
                }

                _debugSheet = Instantiate(_debugSheetPrefab);
            }

            var drawer = _debugSheet.GetComponentInChildren<DebugSheetDrawer>(true);
            if (drawer != null)
            {
                _cursorVisibilitySubscription = Observable.FromEvent<float>(
                        handler => drawer.ProgressUpdated += handler,
                        handler => drawer.ProgressUpdated -= handler)
                    .Select(progress => progress > drawer.MinProgress && !Mathf.Approximately(progress, drawer.MinProgress))
                    .DistinctUntilChanged()
                    .Subscribe(MouseController.SetSystemCursorVisibilityOverride);

                MouseController.SetSystemCursorVisibilityOverride(drawer.Progress > drawer.MinProgress);
            }

            if (_debugSheet.InitialDebugPage != null)
                RegisterButtons(_debugSheet.InitialDebugPage as DefaultDebugPageBase);
            else
                _debugSheet.GetOrCreateInitialPage<DebugPage>(onLoad: result =>
                {
                    if (this != null)
                        RegisterButtons(result.page);
                });
        }

        private void RegisterButtons(DefaultDebugPageBase page)
        {
            if (page == null)
            {
                Debug.LogError("デバッグボタンの登録先にはDefaultDebugPageBaseを使用してください。", this);
                return;
            }

            _page = page;
            _titleButtonId = _page.AddButton("Return to Title", clicked: () => ReturnToTitleAsync().Forget());
            _page.Reload();
        }

        private async UniTask ReturnToTitleAsync()
        {
            if (_isReturningToTitle || _gameManager == null)
                return;

            _isReturningToTitle = true;
            try
            {
                await _gameManager.ReturnToTitleAsync();
                if (this != null && _debugSheet != null)
                    _debugSheet.Hide();
            }
            finally
            {
                _isReturningToTitle = false;
            }
        }

        private void OnDestroy()
        {
            _cursorVisibilitySubscription?.Dispose();
            MouseController.SetSystemCursorVisibilityOverride(false);

            // DebugSheetはシーンを越えて残るため、このコンポーネントのボタンだけ解除します。
            if (_page != null && _titleButtonId >= 0)
                _page.RemoveItem(_titleButtonId);
        }
    }
}

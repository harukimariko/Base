using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;


namespace Base
{
    public class GameManager : MonoBehaviour
    {
        [SerializeField] private TitleManager _titleManager;
        [SerializeField] private GameObject _gameUI;

        private async void Start()
        {
            if (!ValidateUIReferences())
                return;

            _gameUI.SetActive(false);

            // タイトルのロードを命令する前に、ゲームシーンのロード完了を購読します。
            _titleManager.IsGameSceneLoaded
                .Where(isLoaded => isLoaded)
                .Subscribe(_ => SetUIVisibility(true))
                .AddTo(this);

            await Entry();
            if (this != null)
                await ReturnToTitleAsync();
        }

        /// <summary>
        /// ゲームシーンをタイトルシーンに交換し、タイトルUIを表示します。
        /// 起動時と、外部からタイトルに戻るときに使用します。
        /// </summary>
        public async UniTask ReturnToTitleAsync()
        {
            if (!ValidateUIReferences())
                return;

            // 非アクティブでもメソッドは呼べるため、ロードが成功してからUIを切り替えます。
            await _titleManager.LoadTitleSceneAsync();
            if (this != null && _titleManager != null && _gameUI != null)
                SetUIVisibility(false);
        }

        private void SetUIVisibility(bool showGameUI)
        {
            _titleManager.gameObject.SetActive(!showGameUI);
            _gameUI.SetActive(showGameUI);
        }

        private bool ValidateUIReferences()
        {
            if (_titleManager != null && _gameUI != null)
                return true;

            Debug.LogError("TitleManagerとゲーム画面用UIを設定してください。", this);
            return false;
        }

        private UniTask Entry()
        {
            return UniTask.CompletedTask;
        }
    }
}

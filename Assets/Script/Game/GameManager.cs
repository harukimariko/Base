using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;


namespace Base
{
    public class GameManager : MonoBehaviour
    {
        [SerializeField] private TitleManager _titleManager;
        [SerializeField] private GameObject _gameUI;
        private bool _returningToTitle;
        private float _previousTimeScale;

        public bool IsPaused { get; private set; }

        private void Start()
        {
            if (!ValidateUIReferences())
                return;

            _gameUI.SetActive(false);

            // タイトルのロードを命令する前に、ゲームシーンのロード完了を購読します。
            _titleManager.IsGameSceneLoaded
                .Where(isLoaded => isLoaded)
                .Subscribe(_ => SetUIVisibility(true))
                .AddTo(this);

            ReturnToTitleAsync().Forget();
        }

        /// <summary>
        /// ゲームシーンをタイトルシーンに交換し、タイトルUIを表示します。
        /// 起動時と、外部からタイトルに戻るときに使用します。
        /// </summary>
        public async UniTask ReturnToTitleAsync()
        {
            if (_returningToTitle || !ValidateUIReferences())
                return;

            _returningToTitle = true;
            try
            {
                GameProgress.Instance.AutoSave();
                await _titleManager.LoadTitleSceneAsync(() =>
                {
                    if (this == null)
                        return;

                    GameProgress.Instance.End();
                    SetUIVisibility(false);
                    SetPaused(false);
                });
            }
            finally
            {
                _returningToTitle = false;
            }
        }

        public void SetPaused(bool paused)
        {
            if (IsPaused == paused)
                return;

            if (paused)
                _previousTimeScale = Time.timeScale;

            IsPaused = paused;
            Time.timeScale = paused ? 0 : _previousTimeScale;
        }

        private void Update()
        {
            if (!_returningToTitle)
                GameProgress.Instance.Tick(Time.deltaTime);
        }

        private void OnApplicationQuit() => GameProgress.Instance.AutoSave();

        private void OnDestroy() => SetPaused(false);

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

    }
}

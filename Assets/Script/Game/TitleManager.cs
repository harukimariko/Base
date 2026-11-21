using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;


namespace Base
{
    public class TitleManager : MonoBehaviour
    {
        [FormerlySerializedAs("_sceneName")]
        [SerializeField] private string _titleSceneName = "Title";
        [SerializeField] private GameObject _titleUI;
        [SerializeField] private Button _startButton;
        [SerializeField] private Button _quitButton;
        [SerializeField] private string _loadGameSceneName = "FirstStep";

        public readonly ReactiveProperty<bool> IsGameSceneLoaded = new ReactiveProperty<bool>(false);

        private bool _isLoading;
        private bool _titleSceneLoaded;

        private void Awake()
        {
            _startButton.OnClickAsObservable().Subscribe(_ =>
            {
                StartGame().Forget();
            }).AddTo(this);
            _quitButton.OnClickAsObservable().Subscribe(_ =>
            {
                QuitGame();
            }).AddTo(this);
        }

        private void OnEnable()
        {
            if (_titleUI != null)
                _titleUI.SetActive(true);
        }

        private void OnDisable()
        {
            if (_titleUI != null)
                _titleUI.SetActive(false);
        }

        private void OnDestroy() => IsGameSceneLoaded.Dispose();

        public async UniTask LoadTitleSceneAsync()
        {
            // ゲーム開始中に戻る要求が来た場合も、開始処理の完了後にタイトルへ交換します。
            if (_isLoading)
                await UniTask.WaitUntil(() => this == null || !_isLoading);

            if (this == null || _titleSceneLoaded)
                return;

            _isLoading = true;
            _startButton.interactable = false;
            try
            {
                await AdditiveSceneLoader.SwitchSceneAsync(_titleSceneName);
                if (this == null)
                    return;

                _titleSceneLoaded = true;
                IsGameSceneLoaded.Value = false;
            }
            finally
            {
                _isLoading = false;
                if (this != null)
                    _startButton.interactable = _titleSceneLoaded;
            }
        }

        public async UniTask StartGame()
        {
            if (_isLoading || !_titleSceneLoaded || IsGameSceneLoaded.Value)
                return;

            _isLoading = true;
            _startButton.interactable = false;
            try
            {
                await Entry();
                if (this == null)
                    return;

                // タイトルシーンをアンロードしてから、ゲームシーンをAdditiveでロードします。
                await AdditiveSceneLoader.SwitchSceneAsync(_loadGameSceneName);
                if (this == null)
                    return;

                _titleSceneLoaded = false;
                IsGameSceneLoaded.Value = true;
            }
            finally
            {
                _isLoading = false;
                if (this != null)
                    _startButton.interactable = !IsGameSceneLoaded.Value;
            }
        }

        private UniTask Entry()
        {
            return UniTask.CompletedTask;
        }

        public static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
        }
    }
}

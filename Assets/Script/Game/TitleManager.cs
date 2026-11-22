using System;
using Cysharp.Threading.Tasks;
using R3;
using TMPro;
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
        [SerializeField] private SceneLoadingView _loadingView;

        public readonly ReactiveProperty<bool> IsGameSceneLoaded = new ReactiveProperty<bool>(false);

        private bool _isLoading;
        private bool _titleSceneLoaded;
        private Button _continueButton;
        private Button _optionButton;
        private TitleScreenControls _controls;

        private GameProgressData SavedProgress => SaveDataMaster.Instance.Data.Progress;
        private bool CanContinue => SavedProgress != null
            && string.Equals(SavedProgress.SceneName, _loadGameSceneName, StringComparison.OrdinalIgnoreCase)
            && AdditiveSceneLoader.CanLoad(SavedProgress.SceneName);

        private void Awake()
        {
            _startButton.OnClickAsObservable().Subscribe(_ =>
            {
                StartGame().Forget();
            }).AddTo(this);
            var title = (RectTransform)_startButton.transform.parent;
            _continueButton = title.Find("ContinueButton")?.GetComponent<Button>();
            if (_continueButton != null)
                _continueButton.onClick.AddListener(() => ContinueGame().Forget());
            _quitButton.OnClickAsObservable().Subscribe(_ =>
            {
                QuitGame();
            }).AddTo(this);
            _optionButton = title.Find("OptionButton")?.GetComponent<Button>();
            var label = _startButton.GetComponentInChildren<TMP_Text>();
            if (_optionButton != null && label != null)
            {
                var continueLabel = _continueButton != null ? _continueButton.GetComponentInChildren<TMP_Text>() : null;
                _controls = new TitleScreenControls(title, label.font, continueLabel, RefreshButtons);
                _optionButton.onClick.AddListener(_controls.OpenSettings);
                SaveDataMaster.Instance.LanguageData.Language.Subscribe(_ => RefreshButtons()).AddTo(this);
                SaveStatusView.Create(transform.root, label.font);
                ScreenTools.Create(transform.root, label.font);
            }
            RefreshButtons();
        }

        private void OnEnable()
        {
            if (_titleUI != null)
                _titleUI.SetActive(true);
        }

        private void OnDisable()
        {
            _controls?.Close();
            if (_titleUI != null)
                _titleUI.SetActive(false);
        }

        private void Update() => _controls?.Tick(_titleSceneLoaded && !_isLoading);

        private void OnDestroy()
        {
            _controls?.Dispose();
            IsGameSceneLoaded.Dispose();
        }

        public async UniTask LoadTitleSceneAsync(Action onLoaded = null)
        {
            // ゲーム開始中に戻る要求が来た場合も、開始処理の完了後にタイトルへ交換します。
            if (_isLoading)
                await UniTask.WaitUntil(() => this == null || !_isLoading);

            if (this == null)
                return;

            if (_titleSceneLoaded)
            {
                onLoaded?.Invoke();
                return;
            }

            _isLoading = true;
            RefreshButtons();
            try
            {
                await SceneLoadingView.LoadAsync(_loadingView, transform.root, _titleSceneName, () =>
                {
                    if (this == null)
                        return;

                    _titleSceneLoaded = true;
                    IsGameSceneLoaded.Value = false;
                    onLoaded?.Invoke();
                });
            }
            finally
            {
                _isLoading = false;
                if (this != null)
                    RefreshButtons();
            }
        }

        public UniTask StartGame() => StartGameAsync(null);

        public UniTask ContinueGame() => CanContinue ? StartGameAsync(SavedProgress) : UniTask.CompletedTask;

        private async UniTask StartGameAsync(GameProgressData checkpoint)
        {
            if (_isLoading || !_titleSceneLoaded || IsGameSceneLoaded.Value || _controls?.IsModalOpen == true)
                return;

            _isLoading = true;
            RefreshButtons();
            GameProgress.Instance.Begin(checkpoint?.SceneName ?? _loadGameSceneName, checkpoint);
            try
            {
                await SceneLoadingView.LoadAsync(_loadingView, transform.root, checkpoint?.SceneName ?? _loadGameSceneName, () =>
                {
                    if (this == null)
                        return;

                    _titleSceneLoaded = false;
                    GameProgress.Instance.SceneReady();
                    IsGameSceneLoaded.Value = true;
                });
            }
            catch
            {
                if (this != null && !IsGameSceneLoaded.Value)
                    GameProgress.Instance.End();
                throw;
            }
            finally
            {
                _isLoading = false;
                if (this != null)
                    RefreshButtons();
            }
        }

        private void RefreshButtons()
        {
            var canStart = _titleSceneLoaded && !_isLoading && _controls?.IsModalOpen != true;
            var canContinue = CanContinue;
            _startButton.interactable = canStart;
            if (_continueButton != null)
                _continueButton.interactable = canStart && canContinue;
            if (_optionButton != null)
                _optionButton.interactable = canStart;
            _quitButton.interactable = !_isLoading && _controls?.IsModalOpen != true;
            _controls?.Refresh(canContinue ? SavedProgress : null);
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

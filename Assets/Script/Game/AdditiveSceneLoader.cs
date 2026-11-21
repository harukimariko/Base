using System;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Base
{
    /// <summary>
    /// このクラスで読み込んだシーンを、アンロード後に次のシーンへ交換します。
    /// 管理用のシーンは別にロードしたままにしてください。アタッチは不要です。
    /// </summary>
    public static class AdditiveSceneLoader
    {
        private static Scene _loadedScene;
        private static SemaphoreSlim _switchLock = new SemaphoreSlim(1, 1);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            _loadedScene = default;
            _switchLock = new SemaphoreSlim(1, 1);
        }

        /// <summary>
        /// 初回はAdditiveロードのみ、以降は前回のシーンをアンロードしてからロードします。
        /// 連続した呼び出しは順番に処理します。同じシーンの指定は何もしません。
        /// </summary>
        /// <param name="sceneName">Build ProfilesのScene Listに登録したシーン名、またはフルパス。</param>
        /// <param name="progress">ロードとアンロード全体の進捗。</param>
        public static async UniTask SwitchSceneAsync(string sceneName, IProgress<float> progress = null)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
                throw new ArgumentException("シーン名を指定してください。", nameof(sceneName));

            await UniTask.SwitchToMainThread();

            var switchLock = _switchLock;
            await switchLock.WaitAsync();
            try
            {
                await UniTask.SwitchToMainThread();

                var buildIndex = FindBuildIndex(sceneName);
                if (buildIndex < 0)
                    throw new ArgumentException($"シーン '{sceneName}' が Build Profiles に登録されていません。", nameof(sceneName));

                var targetScene = SceneManager.GetSceneByBuildIndex(buildIndex);
                if (targetScene.IsValid() && targetScene.isLoaded)
                {
                    if (_loadedScene.IsValid() && targetScene == _loadedScene)
                    {
                        progress?.Report(1);
                        return;
                    }

                    throw new InvalidOperationException(
                        $"シーン '{sceneName}' は既に別の処理でロードされています。");
                }

                var previous = _loadedScene;
                var hasPrevious = previous.IsValid() && previous.isLoaded;
                if (hasPrevious)
                {
                    if (SceneManager.loadedSceneCount <= 1)
                        throw new InvalidOperationException("交換対象とは別に、管理用シーンをロードしたままにしてください。");

                    var unloadOperation = SceneManager.UnloadSceneAsync(previous);
                    if (unloadOperation == null)
                        throw new InvalidOperationException($"シーン '{previous.name}' をアンロードできませんでした。");

                    await TrackAsync(unloadOperation, progress, 0, 0.15f);
                    _loadedScene = default;
                }

                var loadOperation = SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Additive);
                if (loadOperation == null)
                    throw new InvalidOperationException($"シーン '{sceneName}' をロードできませんでした。");

                await TrackAsync(loadOperation, progress, hasPrevious ? 0.15f : 0, 1);
                targetScene = SceneManager.GetSceneByBuildIndex(buildIndex);
                if (!targetScene.IsValid() || !targetScene.isLoaded)
                    throw new InvalidOperationException($"シーン '{sceneName}' のロードが完了しませんでした。");

                _loadedScene = targetScene;
                SceneManager.SetActiveScene(targetScene);
            }
            finally
            {
                switchLock.Release();
            }
        }

        public static bool CanLoad(string sceneName) => FindBuildIndex(sceneName) >= 0;

        private static async UniTask TrackAsync(AsyncOperation operation, IProgress<float> progress, float from, float to)
        {
            while (!operation.isDone)
            {
                progress?.Report(Mathf.Lerp(from, to, operation.progress));
                await UniTask.Yield();
            }
            progress?.Report(to);
        }

        private static int FindBuildIndex(string sceneName)
        {
            for (var index = 0; index < SceneManager.sceneCountInBuildSettings; index++)
            {
                var path = SceneUtility.GetScenePathByBuildIndex(index);
                if (string.Equals(path, sceneName, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(Path.GetFileNameWithoutExtension(path), sceneName, StringComparison.OrdinalIgnoreCase))
                    return index;
            }

            return -1;
        }
    }
}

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
        public static async UniTask SwitchSceneAsync(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
                throw new ArgumentException("シーン名を指定してください。", nameof(sceneName));

            await UniTask.SwitchToMainThread();

            var switchLock = _switchLock;
            await switchLock.WaitAsync();
            try
            {
                await UniTask.SwitchToMainThread();

                // ロード先を検証してから、現在のシーンをアンロードします。
                var buildIndex = FindBuildIndex(sceneName);
                var targetScene = SceneManager.GetSceneByBuildIndex(buildIndex);
                if (targetScene.IsValid() && targetScene.isLoaded)
                {
                    if (_loadedScene.IsValid() && targetScene == _loadedScene)
                        return;

                    throw new InvalidOperationException(
                        $"シーン '{sceneName}' は既に別の処理でロードされています。");
                }

                if (_loadedScene.IsValid() && _loadedScene.isLoaded)
                {
                    if (SceneManager.loadedSceneCount <= 1)
                        throw new InvalidOperationException("交換対象とは別に、管理用シーンをロードしたままにしてください。");

                    var unloadOperation = SceneManager.UnloadSceneAsync(_loadedScene);
                    if (unloadOperation == null)
                        throw new InvalidOperationException($"シーン '{_loadedScene.name}' をアンロードできませんでした。");

                    await unloadOperation;
                    _loadedScene = default;
                }

                var loadOperation = SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Additive);
                if (loadOperation == null)
                    throw new InvalidOperationException($"シーン '{sceneName}' をロードできませんでした。");

                await loadOperation;
                _loadedScene = SceneManager.GetSceneByBuildIndex(buildIndex);
            }
            finally
            {
                switchLock.Release();
            }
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

            throw new ArgumentException(
                $"シーン '{sceneName}' がBuild ProfilesのScene Listに登録されていません。", nameof(sceneName));
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Base
{
    /// <summary>
    /// 次のシーンをバックグラウンドで読み込み、このクラスで以前読み込んだシーンと交換します。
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
        /// Additiveで次のシーンを読み込み、有効化した後で前回のシーンをアンロードします。
        /// 連続した呼び出しは順番に処理します。同じシーンの指定は何もしません。
        /// </summary>
        /// <param name="sceneName">Build ProfilesのScene Listに登録したシーン名、またはフルパス。</param>
        /// <param name="progress">ロードとアンロード全体の進捗。</param>
        public static UniTask SwitchSceneAsync(string sceneName, IProgress<float> progress = null)
            => SwitchSceneAsync(sceneName, progress, null);

        internal static async UniTask SwitchSceneAsync(string sceneName, IProgress<float> progress, Func<bool> canActivate)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
                throw new ArgumentException("シーン名を指定してください。", nameof(sceneName));

            await UniTask.SwitchToMainThread();

            var switchLock = _switchLock;
            await switchLock.WaitAsync();
            var suspendedListeners = new List<AudioListener>();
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
                if (hasPrevious && SceneManager.loadedSceneCount <= 1)
                    throw new InvalidOperationException("交換対象とは別に、管理用シーンをロードしたままにしてください。");

                var loadOperation = SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Additive);
                if (loadOperation == null)
                    throw new InvalidOperationException($"シーン '{sceneName}' をロードできませんでした。");

                if (canActivate != null || hasPrevious)
                    await WaitForActivationAsync(loadOperation, progress, canActivate, previous, suspendedListeners);

                await TrackAsync(loadOperation, progress, 0, 0.9f);
                targetScene = SceneManager.GetSceneByBuildIndex(buildIndex);
                if (!targetScene.IsValid() || !targetScene.isLoaded)
                    throw new InvalidOperationException($"シーン '{sceneName}' のロードが完了しませんでした。");

                _loadedScene = targetScene;
                SceneManager.SetActiveScene(targetScene);

                if (hasPrevious)
                {
                    var unloadOperation = SceneManager.UnloadSceneAsync(previous);
                    if (unloadOperation == null)
                        throw new InvalidOperationException($"シーン '{previous.name}' をアンロードできませんでした。");

                    await TrackAsync(unloadOperation, progress, 0.9f, 1);
                }
                else
                {
                    progress?.Report(1);
                }
            }
            finally
            {
                foreach (var listener in suspendedListeners)
                    if (listener != null)
                        listener.enabled = true;

                switchLock.Release();
            }
        }

        public static bool CanLoad(string sceneName) => FindBuildIndex(sceneName) >= 0;

        private static async UniTask WaitForActivationAsync(AsyncOperation operation, IProgress<float> progress,
            Func<bool> canActivate, Scene previous, List<AudioListener> suspendedListeners)
        {
            operation.allowSceneActivation = false;
            try
            {
                while (!operation.isDone)
                {
                    var ready = canActivate?.Invoke() ?? true;
                    if (ready && operation.progress >= 0.9f)
                        break;

                    progress?.Report(operation.progress * 0.9f);
                    await UniTask.NextFrame();
                }

                if (previous.IsValid() && previous.isLoaded)
                {
                    // Additiveの有効化からアンロードまで、前のシーンと音声リスナーが重複するのを防ぎます。
                    foreach (var root in previous.GetRootGameObjects())
                    {
                        foreach (var listener in root.GetComponentsInChildren<AudioListener>())
                        {
                            if (!listener.isActiveAndEnabled)
                                continue;

                            suspendedListeners.Add(listener);
                            listener.enabled = false;
                        }
                    }
                }
            }
            finally
            {
                // 有効化待ちの間はUnityの非同期ロードキュー全体が止まります。
                operation.allowSceneActivation = true;
            }
        }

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

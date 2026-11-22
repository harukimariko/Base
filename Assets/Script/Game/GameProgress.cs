using System;
using UnityEngine;

namespace Base
{
    public sealed class GameProgress
    {
        private const float AutoSaveInterval = 60f;
        public static GameProgress Instance { get; private set; } = new();

        public string CheckpointId { get; private set; }
        private string _sceneName;
        private float _playedSeconds;
        private float _nextSave;
        private bool _ready;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Instance = new GameProgress();

        internal void Begin(string sceneName, GameProgressData checkpoint)
        {
            _sceneName = sceneName;
            CheckpointId = checkpoint?.CheckpointId;
            _playedSeconds = Mathf.Max(0, checkpoint?.PlayedSeconds ?? 0);
            _nextSave = _playedSeconds + AutoSaveInterval;
            _ready = false;
        }

        internal void SceneReady()
        {
            _ready = true;
            AutoSave();
        }

        internal void End()
        {
            _ready = false;
            _sceneName = null;
            CheckpointId = null;
        }

        internal void Tick(float seconds)
        {
            if (!_ready)
                return;

            _playedSeconds += seconds;
            if (_playedSeconds >= _nextSave)
                AutoSave();
        }

        /// <summary>ゲーム側でチェックポイントに到達したときに呼びます。</summary>
        public void ReachCheckpoint(string checkpointId)
        {
            if (_sceneName == null)
                return;

            CheckpointId = checkpointId;
            AutoSave();
        }

        internal void AutoSave()
        {
            _nextSave = _playedSeconds + AutoSaveInterval;
            if (_ready && SaveDataMaster.Instance.Data.Settings.AutoSaveEnabled && !SaveProgress())
                _nextSave = _playedSeconds + 5f;
        }

        internal void ManualSave()
        {
            if (_ready && SaveProgress(showSuccess: true))
                _nextSave = _playedSeconds + AutoSaveInterval;
        }

        private bool SaveProgress(bool showSuccess = false)
        {
            var save = SaveDataMaster.Instance;
            var previous = save.Data.Progress;
            save.Data.Progress = new GameProgressData
            {
                SceneName = _sceneName,
                CheckpointId = CheckpointId,
                PlayedSeconds = Mathf.FloorToInt(_playedSeconds),
                LastPlayedUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            };
            if (save.Save(showSuccess))
                return true;

            save.Data.Progress = previous;
            return false;
        }
    }
}

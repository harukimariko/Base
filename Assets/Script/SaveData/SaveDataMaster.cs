using System;
using System.IO;
using UnityEngine;

namespace Base
{
    internal enum SaveStatus
    {
        Saving,
        Saved,
        ManualSaved,
        Failed,
        Deleted,
        DeleteFailed,
    }

    public sealed class SaveDataMaster
    {
        private static SaveDataMaster _instance;
        private readonly SaveData _saveData;

        public static SaveDataMaster Instance => _instance ??= new SaveDataMaster();

        public SaveDataContents Data => _saveData.Data;
        public LanguageData LanguageData => _saveData.LanguageData;
        public string SaveFilePath => _saveData.SaveFilePath;
        internal event Action<SaveStatus> StatusChanged;

        public string SaveDirectory
        {
            get => _saveData.SaveDirectory;
            set => _saveData.SaveDirectory = value;
        }

        private SaveDataMaster()
        {
            var path = SaveLocation.ResolveFilePath(SaveLocation.ConfiguredPath);
            _saveData = new SaveData(Path.GetDirectoryName(path), Path.GetFileName(path));
            _saveData.Load();
        }

        public bool Save() => Save(showSuccess: false);

        internal bool Save(bool showSuccess)
        {
            StatusChanged?.Invoke(SaveStatus.Saving);
            var success = _saveData.Save();
            var savedStatus = showSuccess ? SaveStatus.ManualSaved : SaveStatus.Saved;
            StatusChanged?.Invoke(success ? savedStatus : SaveStatus.Failed);
            return success;
        }

        public bool Delete()
        {
            var success = _saveData.Delete();
            StatusChanged?.Invoke(success ? SaveStatus.Deleted : SaveStatus.DeleteFailed);
            return success;
        }
        public bool Load() => _saveData.Load();

        // ドメイン再読み込みを無効にした場合も前回の再生状態を持ち越しません。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetInstance()
        {
            _instance?._saveData.Dispose();
            _instance = null;
        }
    }
}

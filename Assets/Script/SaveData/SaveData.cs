using System;
using System.IO;
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
using System.ComponentModel;
using System.Runtime.InteropServices;
#endif
using MessagePack;
using UnityEngine;

namespace Base
{
    public class SaveData : IDisposable
    {
        public const string DefaultFileName = "save.msgpack";

        private string _saveDirectory;
        private readonly string _fileName;
        private readonly SaveDataContents _data = new SaveDataContents();

        private static readonly MessagePackSerializerOptions SerializerOptions =
            MessagePackSerializerOptions.Standard.WithSecurity(MessagePackSecurity.UntrustedData);

        public SaveDataContents Data => _data;
        public LanguageData LanguageData => _data.LanguageData;

        public SaveData(string saveDirectory = null, string fileName = DefaultFileName)
        {
            _saveDirectory = saveDirectory ?? "";
            _fileName = fileName;
        }

        public string SaveDirectory
        {
            get
            {
                if (string.IsNullOrWhiteSpace(_saveDirectory))
                    return Application.persistentDataPath;

                return Path.GetFullPath(Path.IsPathRooted(_saveDirectory)
                    ? _saveDirectory
                    : Path.Combine(Application.persistentDataPath, _saveDirectory));
            }
            set => _saveDirectory = value ?? "";
        }

        public string SaveFilePath
        {
            get
            {
                if (string.IsNullOrWhiteSpace(_fileName) ||
                    _fileName != Path.GetFileName(_fileName) ||
                    _fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                {
                    throw new ArgumentException("File Name にはフォルダーを含まない有効なファイル名を指定してください。");
                }

                return Path.Combine(SaveDirectory, _fileName);
            }
        }

        public bool Save()
        {
            string temporaryPath = null;
            try
            {
                Validate(_data);
                var bytes = MessagePackSerializer.Serialize(_data, SerializerOptions);
                var path = SaveFilePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));

                // 書き込みが完了するまでは既存のセーブファイルを置き換えません。
                temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllBytes(temporaryPath, bytes);
                CommitFile(temporaryPath, path);

                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError($"セーブに失敗しました: {exception.Message}");
                return false;
            }
            finally
            {
                if (temporaryPath != null)
                {
                    try
                    {
                        if (File.Exists(temporaryPath))
                            File.Delete(temporaryPath);
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        private static void CommitFile(string temporaryPath, string path)
        {
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
            // 一時ファイルは同じディレクトリにあるため、保存先を削除せずに名前を置き換えます。
            const uint replaceExisting = 0x1;
            if (!MoveFileEx(temporaryPath, path, replaceExisting))
                throw new Win32Exception(Marshal.GetLastWin32Error());
#else
            if (File.Exists(path))
                File.Replace(temporaryPath, path, null);
            else
                File.Move(temporaryPath, path);
#endif
        }

#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
        [DllImport("kernel32.dll", EntryPoint = "MoveFileExW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MoveFileEx(string existingPath, string newPath, uint flags);
#endif

        public bool Load()
        {
            try
            {
                var path = SaveFilePath;
                if (!File.Exists(path))
                    return false;

                var loaded = MessagePackSerializer.Deserialize<SaveDataContents>(
                    File.ReadAllBytes(path), SerializerOptions);
                try
                {
                    Validate(loaded);
                    // 参照を置き換えずに更新し、外部の購読を維持します。
                    _data.Version = loaded.Version;
                    _data.Settings = loaded.Settings;
                    _data.Progress = loaded.Progress;
                    if (_data.LanguageData == null)
                        _data.LanguageData = new LanguageData();
                    _data.LanguageData.Language.Value = loaded.LanguageData.Language.Value;
                    return true;
                }
                finally
                {
                    loaded?.LanguageData?.Dispose();
                }
            }
            catch (Exception exception)
            {
                Debug.LogError($"ロードに失敗しました。現在のデータは維持します: {exception.Message}");
                return false;
            }
        }

        public void Dispose() => _data.LanguageData?.Dispose();

        public bool Delete()
        {
            try
            {
                try
                {
                    File.Delete(SaveFilePath);
                }
                catch (DirectoryNotFoundException)
                {
                    // 保存フォルダーが未作成の場合も、削除対象はありません。
                }
                _data.Version = 1;
                _data.Progress = null;
                _data.Settings = new GameSettingsData();
                _data.LanguageData.SavedLanguage = Base.LanguageData.DefaultLanguage;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError($"セーブデータを削除できませんでした: {exception.Message}");
                return false;
            }
        }

        private static void Validate(SaveDataContents data)
        {
            if (data == null || data.Version != 1)
                throw new InvalidDataException("対応していないセーブデータです。");

            if (data.LanguageData == null)
                data.LanguageData = new LanguageData();

            if (!Enum.IsDefined(typeof(LanguageData.LanguageType), data.LanguageData.Language.Value))
                throw new InvalidDataException("保存された言語の値が正しくありません。");

            data.Settings ??= new GameSettingsData();
            data.Settings.Normalize();
        }
    }

    [Serializable]
    [MessagePackObject]
    public partial class SaveDataContents
    {
        [Key(0)] public int Version = 1;
        [Key(1)] public LanguageData LanguageData = new LanguageData();
        [Key(2)] public GameSettingsData Settings = new GameSettingsData();
        [Key(3)] public GameProgressData Progress;
        // 今後のセーブ項目は新しい Key を付けてここに追加します。
    }
}

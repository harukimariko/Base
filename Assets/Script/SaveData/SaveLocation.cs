using System;
using System.IO;
using UnityEngine;

namespace Base
{
    public sealed class SaveLocation : ScriptableObject
    {
        public const string ResourceName = "SaveLocation";
        [SerializeField] private string _filePath;

        public static string ConfiguredPath
        {
            get
            {
                var asset = Resources.Load<SaveLocation>(ResourceName);
                return asset != null ? asset._filePath : null;
            }
        }

        public static string ResolveFilePath(string filePath)
        {
            var path = string.IsNullOrWhiteSpace(filePath) ? SaveData.DefaultFileName : filePath.Trim();
            var fileName = Path.GetFileName(path);
            if (string.IsNullOrWhiteSpace(fileName) || fileName == "." || fileName == ".." ||
                fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException("保存先にはファイル名を含むパスを指定してください。");

            if (Path.IsPathRooted(path) && !Path.IsPathFullyQualified(path))
                throw new ArgumentException("ドライブを指定する場合は絶対パスを入力してください。");

            return Path.GetFullPath(path, Application.persistentDataPath);
        }
    }
}

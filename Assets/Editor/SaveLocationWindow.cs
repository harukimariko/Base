using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Base
{
    public sealed class SaveLocationWindow : EditorWindow
    {
        private const string AssetPath = "Assets/Resources/SaveLocation.asset";
        private string _path;
        private string _message;
        private MessageType _messageType;

        [MenuItem("Base/Setting")]
        private static void Open() => GetWindow<SaveLocationWindow>("Base Setting");

        private void OnEnable()
        {
            _path = SaveLocation.ConfiguredPath ?? string.Empty;
            minSize = new Vector2(420, 190);
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("セーブデータ", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("空欄は save.msgpack。相対パスは Unity の永続データフォルダーを基準にします。", MessageType.Info);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    _path = EditorGUILayout.TextField("ファイルパス", _path);
                    if (GUILayout.Button("参照…", GUILayout.Width(72)))
                    {
                        var selected = EditorUtility.SaveFilePanel("セーブ先を選択", Application.persistentDataPath, "save", "msgpack");
                        if (!string.IsNullOrEmpty(selected))
                        {
                            _path = selected;
                            GUI.FocusControl(null);
                        }
                    }
                }

                var configuredPath = SaveLocation.ResolveFilePath(SaveLocation.ConfiguredPath);
                EditorGUILayout.LabelField("現在の保存先", EditorStyles.boldLabel);
                EditorGUILayout.SelectableLabel(configuredPath, EditorStyles.textField, GUILayout.Height(EditorGUIUtility.singleLineHeight));
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("パスを適用"))
                        Run(Apply);

                    using (new EditorGUI.DisabledScope(!File.Exists(configuredPath)))
                    {
                        if (GUILayout.Button("セーブデータを削除") && EditorUtility.DisplayDialog(
                                "セーブデータを削除", configuredPath, "削除する", "キャンセル"))
                            Run(() =>
                            {
                                File.Delete(configuredPath);
                                return "セーブデータを削除しました。";
                            });
                    }
                }
            }

            if (!string.IsNullOrEmpty(_message))
                EditorGUILayout.HelpBox(_message, _messageType);
        }

        private string Apply()
        {
            SaveLocation.ResolveFilePath(_path);
            var asset = AssetDatabase.LoadAssetAtPath<SaveLocation>(AssetPath);
            if (asset == null)
            {
                asset = CreateInstance<SaveLocation>();
                AssetDatabase.CreateAsset(asset, AssetPath);
            }

            var serialized = new SerializedObject(asset);
            serialized.FindProperty("_filePath").stringValue = _path.Trim();
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return "保存先を更新しました。次回の起動から使用します。";
        }

        private void Run(Func<string> action)
        {
            try
            {
                _message = action();
                _messageType = MessageType.Info;
            }
            catch (Exception exception)
            {
                _message = exception.Message;
                _messageType = MessageType.Error;
            }
        }
    }
}

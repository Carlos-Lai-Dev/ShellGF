using System;
using System.IO;
using ShellGF.Runtime.Saving;
using UnityEditor;
using UnityEngine;

namespace ShellGF.Editor.Saving
{
    /// <summary>总存档仅配置数据子 SO 引用；运行时文件操作通过当前激活的 SaveInspectorSession。</summary>
    [CustomEditor(typeof(SaveRoot), true)]
    public sealed class SaveRootInspector : UnityEditor.Editor
    {
        private string message;
        private MessageType messageType;

        public override void OnInspectorGUI()
        {
            bool persistent = EditorUtility.IsPersistent(target);
            bool isTemplate = ((SaveRoot)target).Defaults == null;
            var session = SaveInspectorSession.Active;
            bool ready = EditorApplication.isPlaying && session != null && session.IsInitialized;
            EditorGUILayout.HelpBox(isTemplate
                ? "这是独立的初始模板，用于新游戏默认值；当前玩家数据保存在另一组 SO 中。"
                : "这是当前游戏数据。点击数据 SO 查看其自身状态；Defaults 保存独立的初始模板。", MessageType.Info);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || !persistent))
                DrawDefaultInspector();

            if (isTemplate) return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("整份存档操作", EditorStyles.boldLabel);
            if (ready)
            {
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.ObjectField("当前存档 SO", session.Current, session.Current.GetType(), false);
                if (!string.IsNullOrEmpty(session.FilePath))
                    EditorGUILayout.LabelField("存档文件", session.FilePath);
            }
            using (new EditorGUI.DisabledScope(!ready))
            {
                if (GUILayout.Button("查看当前存档 SO")) Selection.activeObject = session.Current;
                if (GUILayout.Button("保存当前整份存档")) Perform(() => { session.Save(); return "整份存档已保存。"; });
                if (GUILayout.Button("读取存档")) Perform(() => session.Load() ? "整份存档已读取。" : "没有存档，当前数据未改变。");
                if (GUILayout.Button("新建游戏数据（不写文件）"))
                    Perform(() => { session.NewGame(); return "已将初始值写入当前 SO，尚未保存。"; });
                if (GUILayout.Button("恢复存档备份"))
                    Perform(() => session.RestoreBackup() ? "备份已恢复；原正式文件已保留副本。" : "没有存档备份。");
                if (GUILayout.Button("打开存档目录"))
                    EditorUtility.RevealInFinder(!string.IsNullOrEmpty(session.DirectoryPath) && Directory.Exists(session.DirectoryPath)
                        ? session.DirectoryPath : Application.persistentDataPath);
            }
            if (!ready) EditorGUILayout.HelpBox("进入 Play Mode 且框架就绪后，可查看、保存或读取当前存档。", MessageType.Info);
            EditorGUILayout.HelpBox("加密密钥保存在当前总存档资产的隐藏字段中。请备份该资产；替换密钥后旧档无法读取。", MessageType.None);
            if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, messageType);
        }

        private void Perform(Func<string> action)
        {
            try
            {
                message = action();
                messageType = MessageType.Info;
            }
            catch (Exception error)
            {
                // Inspector 交互明确显示错误；不更改文件或重试。
                message = error.Message;
                messageType = MessageType.Error;
            }
            Repaint();
        }
    }
}

using UnityEditor;
#if !SHELLGF_UNITASK
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;
#endif

namespace ShellGF.Editor.Dependencies
{
    /// <summary>
    /// 检测前置 Git 依赖 UniTask；当用户仅通过单个 ShellGF Git URL 安装包时，
    /// 配合各程序集的 defineConstraints 实现零红错导入，并自动调用 UPM 补装 UniTask。
    /// </summary>
    [InitializeOnLoad]
    internal static class UniTaskDependencyBootstrap
    {
#if !SHELLGF_UNITASK
        private const string UniTaskGitUrl =
            "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.11";
        private const string SessionAttemptedKey = "ShellGF.UniTaskDependencyBootstrap.Attempted";

        private static AddRequest activeAddRequest;
#endif

        static UniTaskDependencyBootstrap()
        {
#if !SHELLGF_UNITASK
            EditorApplication.delayCall += TryAutoInstallOnce;
#endif
        }

        [MenuItem("ShellGF/工具/安装前置依赖 (UniTask)", false, 201)]
        private static void InstallUniTaskMenu()
        {
#if SHELLGF_UNITASK
            EditorUtility.DisplayDialog("ShellGF 依赖检查", "UniTask (com.cysharp.unitask) 已安装，无需重复安装。", "确定");
#else
            StartInstall();
#endif
        }

#if !SHELLGF_UNITASK
        private static void TryAutoInstallOnce()
        {
            if (SessionState.GetBool(SessionAttemptedKey, false))
                return;

            SessionState.SetBool(SessionAttemptedKey, true);
            StartInstall();
        }

        private static void StartInstall()
        {
            if (activeAddRequest != null && !activeAddRequest.IsCompleted)
                return;

            Debug.Log($"[ShellGF] 未检测到前置依赖 com.cysharp.unitask，正在通过 UPM 自动安装：{UniTaskGitUrl}");
            activeAddRequest = Client.Add(UniTaskGitUrl);
            EditorApplication.update -= PollAddRequest;
            EditorApplication.update += PollAddRequest;
        }

        private static void PollAddRequest()
        {
            if (activeAddRequest == null)
            {
                EditorApplication.update -= PollAddRequest;
                return;
            }

            if (!activeAddRequest.IsCompleted)
                return;

            EditorApplication.update -= PollAddRequest;
            AddRequest completed = activeAddRequest;
            activeAddRequest = null;

            if (completed.Status == StatusCode.Success)
            {
                Debug.Log($"[ShellGF] UniTask ({completed.Result?.version}) 已自动安装完成，ShellGF 核心程序集将自动激活编译。");
            }
            else
            {
                string reason = completed.Error != null ? completed.Error.message : completed.Status.ToString();
                Debug.LogWarning(
                    $"[ShellGF] 自动安装 UniTask 失败（{reason}）。请检查网络后点击菜单 \"ShellGF/工具/安装前置依赖 (UniTask)\" 重试，" +
                    $"或在 Package Manager 手动添加：{UniTaskGitUrl}");
            }
        }
#endif
    }
}

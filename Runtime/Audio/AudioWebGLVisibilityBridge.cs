using System.Runtime.InteropServices;
using UnityEngine;

namespace ShellGF.Runtime.Audio
{
    /// <summary>WebGL / H5 浏览器切后台（visibilitychange / pagehide）直接挂起与恢复 WebAudio，避免锁屏或切应用后继续出声。</summary>
    public static class AudioWebGLVisibilityBridge
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void ShellGFWebAudio_RegisterVisibilityMute();
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            ShellGFWebAudio_RegisterVisibilityMute();
#endif
        }
    }
}

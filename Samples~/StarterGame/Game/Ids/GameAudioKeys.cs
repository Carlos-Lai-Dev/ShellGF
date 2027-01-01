using ShellGF.Runtime.Audio;

namespace ShellGF.Game.Ids
{
    /// <summary>当前游戏的音频标识常量表；与 AudioCatalog.asset 中的条目 Key 对应。</summary>
    public static class GameAudioKeys
    {
        public static readonly AudioKey ButtonClick = new AudioKey("ButtonClick");
        public static readonly AudioKey MenuMusic = new AudioKey("MenuMusic");
        public static readonly AudioKey GameMusic = new AudioKey("GameMusic");
    }
}

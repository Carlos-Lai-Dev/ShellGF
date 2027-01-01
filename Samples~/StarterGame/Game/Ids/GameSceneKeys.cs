using ShellGF.Runtime.Scenes;

namespace ShellGF.Game.Ids
{
    /// <summary>当前游戏的场景标识常量表；与 SceneCatalog.asset 中的条目 Key 对应。</summary>
    public static class GameSceneKeys
    {
        public static readonly SceneKey MenuScene = new SceneKey("MenuScene");
        public static readonly SceneKey GameScene = new SceneKey("GameScene");
    }
}

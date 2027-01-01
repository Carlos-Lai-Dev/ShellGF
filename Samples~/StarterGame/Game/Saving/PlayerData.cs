using ShellGF.Runtime.Saving;
using UnityEngine;

namespace ShellGF.Game.Saving
{
    /// <summary>玩家属性数据；行为由具体游戏的角色脚本实现。</summary>
    [CreateAssetMenu(menuName = "ShellGF/存档/玩家数据", fileName = "PlayerData")]
    public sealed class PlayerData : SaveData
    {
        public int level = 1;
        public int maxHealth = 100;
        public int health = 100;
        public int attack = 10;
        public int coins;
    }
}

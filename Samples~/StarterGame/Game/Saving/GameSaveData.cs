using ShellGF.Runtime.Saving;
using UnityEngine;

namespace ShellGF.Game.Saving
{
    /// <summary>整份游戏存档；新增模块时在当前 SO 和独立模板中配置各自的数据引用。</summary>
    [CreateAssetMenu(menuName = "ShellGF/存档/游戏存档", fileName = "GameSaveData")]
    public sealed class GameSaveData : SaveRoot
    {
        [SerializeField] private PlayerData player;
        public PlayerData Player => player;
    }
}

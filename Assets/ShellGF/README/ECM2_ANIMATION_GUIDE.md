# ECM2 角色动画

第三人称模板入口：`Assets/Easy Character Movement 2/Characters/Templates/Third Person/Third Person Template.unity`。

## 配置

- 角色保留 `Use Root Motion = false`，由 ECM2 控制移动、加速、冲刺和碰撞。
- 模型上的 Animator 使用 `UnityCharacterController` 和有效的 Humanoid Avatar，保留 `Apply Root Motion` 勾选。`RootMotionController` 读取动画位移，不直接移动模型。
- 模型同时挂载 `UnityCharacterAnimator`，其 Character 引用指向角色控制组件。
- Controller 的 `LocomotionPlaybackSpeed` 为 Float，默认 1；只用于 Grounded、Crouching 状态的 Speed Multiplier，Airborne 不绑定。

## 走跑与步频

`UnityCharacterAnimator` 根据实际平面速度选择待机、行走和跑步混合，不再按当前最大速度归一化。因此按下冲刺键时，同一移动速度不会突然切回行走动作。

示例动画的参考速度已按导入数据配置：Walk 约 1.5584 m/s，Run 约 5.6623 m/s，Crouch 约 1.1208 m/s（包含 Blend Tree 原有的 2 倍速度）。更换动画后，在组件 Inspector 更新这些参考速度。

动画每次求值后，组件用动画位移与角色实际速度计算下一次地面步频；默认最高 5 倍，限制离开待机时的瞬时修正。不要再给同一 Animator 额外设置全局 `Animator.speed`。

跳跃、下落保持独立播放速度。启用角色的 `Use Root Motion` 时，步频修正恢复为 1，移动仍由原有 Root Motion 流程处理。

这里只做地面步频同步；转向过渡、斜坡和脚掌贴地仍需结合具体模型与玩法调整。没有额外加入脚部 IK 或运行时创建组件。

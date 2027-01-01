# 场景切换

首次进入菜单时先显示黑幕，菜单 UI 和音乐准备完成后淡入。后续转场保留黑幕淡出、加载场景、准备 UI 和音乐、淡入的流程。
不显示加载文字或进度条，黑幕颜色及动画在 `Prefabs/UI/UIRoot.prefab/Fade` 修改。

## 配置

场景在 `Game/Scenes` 下。启动场景为 MenuScene，游戏场景为 GameScene。
在 `Configs/SceneCatalog.asset` 配置 `SceneKey`（如 `MenuScene`、`GameScene`）对应的场景，并在 Build Settings 中启用；业务代码通过 `GameSceneKeys` 传入。

## 常用代码

框架启动后调用游戏入口：

```csharp
var game = GameApplication.Instance;
game.SwitchScene(GameSceneKeys.GameScene); // 进入游戏
game.SwitchScene(GameSceneKeys.MenuScene); // 返回菜单
```

需要等待转场结束时，用 await game.SwitchSceneAsync(...)，放在 async 方法中。若已有转场正在进行，`SwitchScene` 会安全忽略重复调用，`SwitchSceneAsync` 会复用当前转场任务而不再同步抛异常。

转场会自动完成：锁定输入并清空提示 → 黑幕 → 触发 `OnSceneChanging` → 清理旧对象池与音频 → 卸载旧场景并加载目标场景 → 触发 `OnSceneResourcesReleasing` → 触发 `BeforeScenePreparedAsync` → 准备 UI 和音乐 → 恢复画面。
旧场景会被卸载，不需要自己重复清理 UI、池和音频。

编辑器调试时可直接打开 `GameScene` 启动，入口会自动准备对应 UI、音乐并淡入黑幕。

## 场景资源扩展钩子

业务层可在黑幕期间通过 `GameApplication` 静态钩子挂载场景级自定义预加载与缓存清理（如通过 `ResourceModule` 预加载关卡资源）：

```csharp
GameApplication.OnSceneChanging = () => { /* 在对象池释放与旧场景卸载前停止渲染、归还池对象 */ };
GameApplication.OnSceneResourcesReleasing = () => { /* 在旧场景卸载完成后释放场景级业务缓存与句柄 */ };
GameApplication.BeforeScenePreparedAsync = async scene => { /* 在 UI 打开与淡入前预加载 */ };
```

## 调整效果

- 黑幕颜色和淡入淡出动画：`Prefabs/UI/UIRoot.prefab` 的 Fade 节点。
- 菜单和游戏音乐：AudioCatalog 中的 MenuMusic、GameMusic。
- 没有配置对应音乐时，场景仍正常切换。

新增场景时，除了登记场景，还要在 GameApplication.PrepareSceneAsync 中安排它的 UI 和音乐。

转场结束后再关闭框架，不处理中途退出游戏的情况。

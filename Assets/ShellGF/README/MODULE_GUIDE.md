# 模块组件

在 MenuScene 或 GameScene 中展开 `GameBootstrap/Modules`，即可看到各模块物体。

```text
GameBootstrap
└─ Modules
   ├─ Settings       设置、显示配置
   ├─ Save           当前总存档
   ├─ Resources      资源加载
   ├─ Config         数值配置目录
   ├─ Localization   本地化目录
   ├─ Audio          音频根预制体和目录
   ├─ UI             UI 根、目录和输入预制体
   ├─ Prompts        通用提示
   ├─ Pool           对象池根和目录
   └─ Scenes         场景目录
```

选中节点，在 Inspector 修改该模块的配置。共用配置在 `Prefabs/Bootstrap/GameBootstrap.prefab` 中编辑。

保持职责分离：Component 管配置和登记，Module 管功能逻辑，Host 管生命周期。后续按高内聚、低耦合和 SOLID 调整，不为少一份脚本合并不同职责；完整原则见 README。

启动时按节点顺序登记启用的组件，然后依次初始化；更新统一分发，关闭时反向释放。模块组件不各自实现 Awake、Start 或 Update，运行中也不通过组件勾选框启停模块。
更新回调中发起正常关闭时，本帧剩余模块也立即停止接收 Update。

新增模块：逻辑类实现 IFrameworkModule；组件继承 FrameworkModuleComponent，在 CreateModule 中创建并返回逻辑对象；将组件挂到 Modules 的新子节点，排在依赖的模块后面。需要逐帧执行的逻辑类再实现 IFrameworkUpdateModule。

每个模块都要有简洁的 `…_GUIDE.md`，与本文放在同一目录，主要记录配置、常用代码和必要的生命周期说明。新增模块时同步添加文档及 README、下表中的入口；用法改变时同步更新。

| 模块 | 使用文档 |
| --- | --- |
| Settings | [设置](SETTINGS_GUIDE.md) |
| Save | [存档](SAVE_GUIDE.md) |
| Resources | [资源管理](RESOURCE_GUIDE.md) |
| Config | [数值配置](CONFIG_GUIDE.md) |
| Localization | [本地化](LOCALIZATION_GUIDE.md) |
| Audio | [音频](AUDIO_GUIDE.md) |
| UI | [界面](UI_GUIDE.md)（统一面板 Canvas 配置） |
| Prompts | [通用提示](PROMPT_GUIDE.md) |
| Pool | [对象池](POOL_GUIDE.md) |
| Scenes | [场景](SCENE_GUIDE.md) |

独立视觉插件：[PSX DIY 场景与导出](PSXDIY_GUIDE.md)，不参与 GameBootstrap 模块初始化。

第三方角色插件：[ECM2 角色动画配置](ECM2_ANIMATION_GUIDE.md)，用于示例角色的移动与步频同步，不参与框架模块初始化。

业务仍通过 `GameApplication.Instance.Audio`、`UI` 等原入口使用模块。
手动加载任意资源可直接使用 `GameApplication.Instance.Resources.LoadAsync<T>(资源引用)` 或 `InstantiateAsync(预制体引用)`，默认在请求所属场景卸载后自动释放；需要跨场景保留时传入 `ResourceLifetime.Persistent`。不返回 Handle，普通业务无需手动 Dispose。配置、代码示例与各模块清理时机见 [RESOURCE_GUIDE.md](RESOURCE_GUIDE.md)。

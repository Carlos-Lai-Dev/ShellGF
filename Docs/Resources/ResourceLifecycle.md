# 资源生命周期与自动释放

第一次接入资源模块请先看[资源管理使用教程](../../Assets/ShellGF/RESOURCE_GUIDE.md)，其中包含 Inspector 引用配置和常用加载示例。本文说明各模块的所有权、转场清理和内部实现。

业务通过模块的枚举 API 使用功能，也可以通过 GameApplication.Resources 手动加载任意 Addressables 资源。普通 LoadAsync、InstantiateAsync 直接返回对象，框架记录所有权并按生命周期清理，业务不需要逐次调用 Dispose。

UI、音频和对象池由各自模块管理缓存；手动加载的资源由 ResourceModule 按发起请求时的活动场景或 Persistent 生命周期管理。ResourceHandle、ResourceScope 保留为模块接入底层资源时的所有权工具。

## 业务怎么使用

```csharp
var game = GameApplication.Instance;

await game.UI.OpenAsync(UIId.SettingsWindow);
game.UI.Close(UIId.SettingsWindow); // 结束显示，缓存继续保留。

await game.Audio.PlayMusicAsync(AudioId.GameMusic);
game.Audio.StopMusic(); // 结束播放，AudioClip 缓存继续保留。

await game.SwitchSceneAsync(SceneId.GameScene); // 自动协调旧场景资源清理和目标场景准备。
```

这些调用用于展示各业务入口，带 await 的代码放在 async 方法中。正常业务不需要配套调用 ResourceHandle.Dispose、ResourceScope.Dispose 或 Addressables.Release。

## 手动加载任意资源

在场景组件或 SO 中通过 Inspector 配置 AssetReference，加载时直接取得资源：

```csharp
// 在组件字段中配置引用：
[SerializeField] private AssetReferenceT<TextAsset> dataReference;
[SerializeField] private AssetReferenceGameObject prefabReference;

// 在 async 方法中使用：
var game = GameApplication.Instance;
TextAsset data = await game.Resources.LoadAsync<TextAsset>(dataReference);
GameObject instance = await game.Resources.InstantiateAsync(prefabReference);
```

相关类型来自 UnityEngine、UnityEngine.AddressableAssets、ShellGF.Game.Bootstrap；ResourceLifetime 位于 ShellGF.Runtime.Resources。默认生命周期是 Scene，场景卸载后自动清理，不返回 Handle，也不需要 Value 或 Dispose。

需要跨场景使用时明确指定 Persistent：

```csharp
TextAsset shared = await game.Resources.LoadAsync<TextAsset>(
    dataReference, ResourceLifetime.Persistent);

GameObject persistentInstance = await game.Resources.InstantiateAsync(
    prefabReference, lifetime: ResourceLifetime.Persistent);
```

常驻实例不传 parent，由框架将根对象跨场景保留，资源模块关闭时统一销毁。Scene 实例可以传 parent，自动管理仍归属请求发起时的活动场景，而不是由 parent 推断使用期限。

同一场景中的相同地址、类型共享一次加载和并发请求；Persistent 使用独立缓存，能够与 Scene 缓存安全地持有同一底层资源。InstantiateAsync 每次创建独立实例，每份实例也自动登记释放。失败的加载不会永久缓存，下次调用可以重新请求。

ResourceModule 也保留 string 地址重载，供已解析资源引用的模块或工具调用；常规手动加载优先传 Inspector 中的 AssetReference，不在业务源码写死地址。

只有通过框架入口加载、实例化的结果会纳入这套管理。跨场景使用的资源应选 Persistent；自行调用 UnityEngine.Object.Instantiate 创建的克隆仍由其所在场景或创建者管理，框架不会扫描外部创建的对象。

UI.Close、Audio.StopMusic、Pool.Return 表示结束当前显示、播放或对象使用，由业务决定触发时机；资源缓存的卸载由模块决定。对象池无法推断子弹何时击中、特效何时结束，使用结束仍需由业务或对象自身调用 Return；转场会统一回收遗留的在用对象。对象池用法见[对象池指南](../../Assets/ShellGF/POOL_GUIDE.md)。

## 配置什么时候释放

AudioCatalog、UICatalog、PoolCatalog 中的每条配置通过 Lifetime 指定资源缓存的保留期限；手动加载入口通过 lifetime 参数选择同样的 Scene / Persistent 策略，默认 Scene。

| 生命周期 | 使用期间 | 普通关闭、停止或归还后 | 自动清理时机 |
| --- | --- | --- | --- |
| Scene（随场景释放） | 首次加载，后续复用 | 默认保留缓存 | 模块目录资源在统一转场中清理；手动加载资源在所属场景卸载后清理；框架关闭也会清理剩余资源 |
| Persistent（常驻） | 首次加载或预加载，跨场景复用 | 保留缓存 | 所属模块关闭时释放；正常情况下随框架关闭 |

新增映射默认使用 Scene。经常跨场景使用且体量合适的资源再配置 Persistent；当前 ButtonClick、SettingsWindow、LanguageWindow 为常驻，其他现有界面和音频为随场景释放。

Preload 只决定是否提前加载，与保留期限独立。

对于模块目录，Persistent 表示缓存跨场景保留：常驻 UI 转场时也会关闭，常驻池的在用对象也会归还，音频播放也可能停止；保留的分别是界面缓存、池缓存和音频资源。通用 InstantiateAsync 的 Persistent 根实例则由 ResourceModule 保留整个对象，直到资源模块关闭。

## 转场时如何实现

业务统一使用 GameApplication.SwitchScene 或 SwitchSceneAsync。该入口在当前实现中依次执行：

```text
锁定输入、停止背景音乐
→ UI.PrepareForSceneChangeAsync：通知一次清空提示，淡出并等待下一帧显示黑幕
→ 一次遍历释放 Scene 界面、关闭 Persistent 界面并清空导航
→ Pool.ReleaseSceneResourcesAsync：归还常驻池对象，释放 Scene 池
→ Audio.ReleaseSceneResourcesAsync：停止播放，释放 Scene 音频
→ Scenes.SwitchAsync：原生 Single 场景加载
→ 准备目标界面和音乐
→ 淡入，恢复输入
```

对应实现见 [GameApplication.cs](../../Assets/ShellGF/Game/Bootstrap/GameApplication.cs)。清理放在黑幕下，是为了让正常显示与集中清理分开，避免在旧画面仍可交互时销毁其资源。

这里分为两批清理：UI、音频和对象池是持久模块持有的缓存，由转场入口先处理；手动加载的 Scene 资源由 ResourceModule 订阅 Unity 的 sceneUnloaded 事件，在对应场景卸载后释放。缓存按场景 handle 分组，因此旧场景卸载不会释放新场景已经加载的资源；尚未完成的旧场景请求也随旧集合取消。SceneModule.CurrentResources 是模块内部的场景附加资源集合，在旧场景卸载完成后独立释放。

手动资源的清理由真实 sceneUnloaded 事件触发，直接使用 Unity 场景卸载也能清理对应的手动 Scene 资源；但不会替代 UI、音频、对象池的完整转场编排。普通游戏业务仍使用 GameApplication 的统一转场入口。

## 每个模块负责什么

| 模块 | 内部如何持有资源 | 自动释放做什么 |
| --- | --- | --- |
| UIModule | 每个界面及其附加资源由一个 ResourceScope 持有 | 转场释放 Scene 界面；模块关闭释放全部界面。尚未加载完的界面被关闭时，其 Scope 取消请求并清理已取得的引用 |
| AudioModule | 按 AudioId 缓存 AudioClip 的 ResourceHandle，音源单独复用 | 音效播完归还音源，保留 Clip；转场清理 Scene Clip，模块关闭清理全部 Clip |
| ObjectPoolModule | 每个池持有一个预制体 Handle，并记录其全部克隆实例 | 归还时优先缓存实例，超过闲置上限则销毁；清池时销毁实例，等待必要的销毁帧后再归还预制体句柄 |
| SceneModule | 每个场景拥有一个 CurrentResources 集合 | 旧场景卸载完成后释放旧集合，模块关闭时释放当前集合 |
| ResourceModule | 普通加载按场景或 Persistent 缓存，内部使用 ResourceCache / ResourceScope 登记；底层句柄仍独立跟踪 | 场景卸载清理对应的手动 Scene 缓存；模块关闭清理常驻缓存及所有剩余句柄；不提前清理其他模块独立持有的资源 |

UIModule.Release、ObjectPoolModule.ReleaseAsync 等显式接口保留给确实需要提前清理缓存的场合；它们不需要跟在每次打开、播放或生成调用之后。

## 正常关闭框架

FrameworkHost 按注册顺序的反方向关闭模块。当前顺序会先关闭场景、对象池、提示、UI、音频等使用者，再关闭资源模块；各模块自行归还所持资源，资源模块最后清理仍未归还的 Handle。

当前只考虑启动、使用和正常关闭流程，不为启动、加载或转场途中退出额外添加取消与回退。正常退出入口为 GameApplication.Quit；游戏入口会先保存设置，再等待 ShutdownFrameworkAsync 完成。

## 新资源功能怎么接入

后续增加模块资源时，沿用同一条流程：

1. 用枚举 ID 和 Catalog Entry 配置资源引用与实际需要的生命周期。
2. 模块的业务 API 按 ID 查询配置，首次调用时加载并保存 Handle 或 Scope，后续复用缓存。
3. 模块提供释放 Scene 缓存的入口，并由 GameApplication 的转场编排调用；ShutdownAsync 释放全部缓存。
4. 业务调用模块 API，处理显示、播放、生成、停止、归还等使用行为。

GameApplication.Resources 的 LoadAsync / InstantiateAsync 是自动管理入口。模块若需要按自己的目录生命周期或更短使用期限管理资源，应使用 LoadHandleAsync / InstantiateHandleAsync，将返回的句柄纳入自身缓存或 Scope。ResourceScope 已使用句柄入口，UI、音频和对象池的现有所有权保持独立；普通业务不需要使用句柄入口。

ConfigModule 与 LocalizationModule 当前直接引用 Catalog 中的 TextAsset，不经 Addressables 加载；它们关闭时清理解析缓存，不能套用 Audio/UI/Pool 的 Addressables 句柄释放方式。

## 性能取舍

默认在同一生命周期内保留已加载资源，减少反复加载与卸载。代价是在该生命周期结束前占用缓存内存，所以 Persistent 需要按真实复用需求配置。

生命周期清理由转场和关闭事件触发，不需要为每个资源添加一个 Update 定时检查。AudioModule 的逐帧检查用于回收已经播完的音源，属于播放行为管理。

ResourceModule 按链表节点登记底层句柄，归还时直接移除节点，避免逐个扫描列表；模块关闭时仍按剩余句柄的获取逆序释放。

Handle 与 Scope 是内部的所有权记录；是否由业务手写 Dispose 不改变实际加载、销毁、释放的成本。归还引用也不保证所有相关内存立刻下降，共享资源仍受其他持有者影响。

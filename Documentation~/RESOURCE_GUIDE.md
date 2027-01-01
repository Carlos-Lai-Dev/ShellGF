# 资源管理使用

## 配置

将资源登记到 Addressables，在组件或 SO 中声明字段，并在 Inspector 拖入引用：

```csharp
using UnityEngine;
using UnityEngine.AddressableAssets;

[SerializeField] private AssetReferenceT<TextAsset> textReference;
[SerializeField] private AssetReferenceGameObject prefabReference;
```

AssetReference 只保存资源定位信息，实际加载时由模块取得 RuntimeKey 交给 Addressables，不需要手写路径或 key。Player 发布前需构建 Addressables 内容。

## 常用代码

框架启动后在 Unity 主线程使用；带 await 的代码放在 async 方法中。

```csharp
var resources = GameApplication.Instance.Resources;
TextAsset text = await resources.LoadAsync<TextAsset>(textReference);
GameObject instance = await resources.InstantiateAsync(prefabReference);
```

LoadAsync 返回资源本身；InstantiateAsync 加载预制体并创建实例。UI、音频、对象池已有专用模块，优先使用各模块的枚举入口。

需要常驻时，传入 ShellGF.Runtime.Resources 中的 ResourceLifetime.Persistent：

```csharp
TextAsset shared = await resources.LoadAsync<TextAsset>(
    textReference, ResourceLifetime.Persistent);
GameObject persistentInstance = await resources.InstantiateAsync(
    prefabReference, lifetime: ResourceLifetime.Persistent);
```

## 缓存和清理

- 默认 Scene：归属请求发起时的活动场景，该场景卸载后自动释放，不按调用脚本或父节点所在场景判断。
- Persistent：跨场景保留，到资源模块关闭时释放；常驻实例不传 parent。
- 同一生命周期缓存内，相同 key、类型的资源复用结果，加载中的请求也会合并；InstantiateAsync 每次创建独立实例。
- 业务无需保存 Handle 或逐次 Dispose，不要另外释放框架持有的资源；场景卸载后不能继续使用对应 Scene 资源。

直接调用 AssetReference.LoadAssetAsync 或 Addressables API 会绕过自动管理。Handle、Scope 用于模块内部维护所有权；底层加载抽象由 `IResourceLoader` 提供，`ResourceModule` 实现该接口，`ResourceScope`、`UIModule`、`AudioModule`、`ObjectPoolModule` 与 `SceneModule` 均依赖 `IResourceLoader`，便于离线单元测试或按需替换底层加载后端。

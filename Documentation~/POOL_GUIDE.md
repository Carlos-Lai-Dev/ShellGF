# 对象池使用

对象池用于重复使用特效、飘字等物体，减少反复创建和销毁。

## 配置

选中 `Configs/PoolCatalog.asset`，新增映射 Key（并在 `GamePoolKeys` 添加常量）并拖入 Addressables 预制体。

- Prewarm Count：提前准备几个对象。
- Max Idle Count：归还后最多缓存几个，不限制同时使用数量。
- Lifetime：转场清理，或保留池缓存。

当前目录为空，先添加实际需要的资源。预热数不能超过闲置上限。

## 取出和归还

下面假设你已新增 HitEffect 并配置预制体；spawnPoint 是生成位置的 Transform。

```csharp
var pool = GameApplication.Instance.Pool;
var effect = await pool.SpawnAsync(GamePoolKeys.HitEffect, spawnPoint);
if (effect == null) return; // 等待期间可能已经转场

// 使用结束后归还。
pool.Return(effect);
```

带 await 的代码放在 async 方法中。
已调用 PreloadAsync 准备好的池，也可用 Spawn 同步取出。

## 注意

不要直接 Destroy 池对象，用 Return 归还。
每次取出会恢复预制体的局部位置、旋转和缩放。
自己的脚本可实现 IPoolable，在 OnSpawned 重置数据，在 OnReturned 停止表现、解除监听。

转场时常驻池的在用对象也会被收回；保留的是池缓存。
Return 表示归还对象供后续复用，预制体资源由模块按 Lifetime 自动释放，业务不用逐次释放资源句柄。完整规则见 [RESOURCE_GUIDE.md](RESOURCE_GUIDE.md)。
需要彻底清理某个池时，调用 `ReleaseAsync(对应 PoolKey)`。

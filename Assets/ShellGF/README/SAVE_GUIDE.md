# 存档使用

## 当前数据和初始模板

- `Configs/Saves/GameSaveData.asset` 引用 `PlayerData.asset`，保存当前玩家数据。
- `Configs/Saves/Defaults` 下的两份 SO 保存新游戏初始值。
- 当前总 SO 的 `Defaults` 指向初始模板，两组数据不要共用子 SO。

选中 PlayerData 就能查看它自身的数据。Inspector 只读，游戏代码可以修改。
启动时先恢复初始值；继续游戏需要调用 Load。

## 常用代码

框架启动完成后调用：

```csharp
var game = GameApplication.Instance;
game.SaveData.Player.coins += 100;

game.Save();              // 保存全部数据
game.Load();              // 读取，没有文件返回 false
game.NewGame();           // 恢复初始值，暂不保存
game.RestoreSaveBackup(); // 恢复上一份备份
```

读档和重新开始只更新数值，SO 引用不变。新游戏之后需要 Save 才会替换旧档。

## 保存在哪里（跨平台存储后端）

存档模块通过 `ISaveStorage` 将加密字节持久化与业务解耦，业务代码无需关心平台差异：

- **PC / Android / iOS / 编辑器**（`FileSaveStorage`）：加密文件位于 `Application.persistentDataPath/ShellGF/Saves/save.sav`，备份为同目录的 `save.sav.bak`。
- **WebGL / H5**（`PlayerPrefsSaveStorage`，`SaveComponent` 自动切换）：以 Base64 保存加密字节到 `PlayerPrefs`（底层自动同步浏览器 IndexedDB），主档与备份键分别为 `ShellGF.Save.Main`、`ShellGF.Save.Bak`。
- **云存档扩展**：后续接入平台云存档时，实现 `ISaveStorage` 并通过 `SaveModule(saveData, storage)` 注入即可，无需修改 `SaveModule` 或业务代码。

以上内置后端均为**本地存档**。编辑器中保存或成功读档，也会将当前 SO 资产写盘，方便停止运行后查看；默认切后台与退出不自动保存，如需启用可在 `GameApplication` Inspector 勾选 `autoSaveOnPauseOrQuit`。

`GameApplication` 启动时会自动尝试读档；若主存档损坏或版本不兼容，会自动尝试调用 `RestoreSaveBackup()` 从备份恢复（恢复前会保留原损坏存档副本）；若无可用备份，则自动调用 `Saves.QuarantineCorruptMain(...)` 保留并隔离原文件，再回退初始默认数据以恢复正常写入。底层 `SaveModule` 仍不自动读档、保存或恢复备份。不要更换当前总 SO 的密钥，否则旧档无法读取。
坏档不会自动覆盖；手动处理无备份坏档时，可调用 `Saves.QuarantineCorruptMain()` 保留并移走坏文件后再保存。

## 增加数据

数据类继承 SaveData，在 GameSaveData 增加引用；当前数据和初始模板各建一份子 SO 并绑定。
字段可声明为 SaveData；同一字段的当前 SO 和模板 SO 必须是相同的实际类型、不同的实例。
以后仍只调用 Save，不需要给每个子 SO 单独写保存方法。
子 SO 只存数据值和资源 ID，不存 GameObject、组件或其他 SO 引用。
改变已有存档结构时调整 Version，不同版本暂不支持互读。

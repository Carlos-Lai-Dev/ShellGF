# 设置使用

## 配置

`GameBootstrap/Modules/Settings` 上的 SettingsComponent 登记设置模块，并引用 DisplayCatalog 配置分辨率。
默认三种音量均为 1，音乐、音效和全屏启用，分辨率为 1920×1080，语言为中文。

增加分辨率：选中 `Configs/DisplayCatalog.asset`，填写新成员名称（如 `R2560x1440`），点击“新增枚举并添加映射行”；等 Unity 导入后填写 Size 的宽高，再点“保存当前映射”。列表顺序就是设置下拉框顺序，重复 ID 或非正宽高会提示错误；新增不改变已有编号，编号 0 的默认分辨率保留。

“待删除枚举”默认 None，未选择时禁用删除按钮；None 只用于删除选择器，不加入分辨率枚举。

## 常用代码

框架启动后在 Unity 主线程使用：

```csharp
var settings = GameApplication.Instance.Settings;
settings.SetMasterVolume(0.8f);
settings.SetMusicVolume(0.6f);
settings.SetSoundVolume(0.7f);
settings.SetMusicEnabled(false);
settings.SetSoundEnabled(false);
settings.SetFullScreen(false);
settings.SetResolution(DisplayResolution.R1280x720);
settings.SetLanguage(Language.English);
settings.Save();
```

DisplayResolution、Language 位于 ShellGF.Runtime.Settings。音量范围为 0～1，Current 返回只读快照；修改后通过 Changed 通知订阅者，音频、显示和语言由相应使用者应用。

枚举合法值按类型一次性缓存，创建设置快照时使用泛型集合校验，避免每次调用 Enum.IsDefined 装箱枚举。缓存来自实际枚举定义，支持非连续编号和新增成员。设置窗口的音量百分比直接使用 TMP 数值 SetText，保持取整规则并避免数值经过 object 格式化。

## 保存和恢复

- 持久化通过 `ISettingsStorage` 解耦：`FileSettingsStorage` 读写 `Application.persistentDataPath/ShellGF/settings.json`（PC / 编辑器默认），`PlayerPrefsSettingsStorage` 读写 `PlayerPrefs`（WebGL / H5 由 `SettingsComponent` 自动切换，键 `ShellGF.Settings`，同步浏览器 IndexedDB）；后续如需云设置或测试隔离，实现 `ISettingsStorage` 注入 `SettingsModule(storage)` 即可。
- 初始化时读取设置，缺失或读取失败时使用默认值，缺少字段沿用对应默认值。
- 修改立即更新内存，调用 Save 才写入文件；HasUnsavedChanges 表示是否有未保存内容。
- ResetToDefaults 恢复默认值，需要再调用 Save 才会落盘。
- 当前设置窗口点击“返回”时保存，正常退出入口也保存；设置模块关闭本身不会自动保存。

设置文件只记录设置项，不保存版本号。设置与游戏存档独立，存档用法见 [SAVE_GUIDE.md](SAVE_GUIDE.md)。

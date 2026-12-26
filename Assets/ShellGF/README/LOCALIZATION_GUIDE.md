# 本地化使用

## 新增或修改文案

1. `Configs/LocalizationCatalog.asset` 仅维护运行时「语言 → JSON 资产」数组映射，可直接增删条目或拖拽替换 JSON。
2. 需要从 Excel 导表或批量增删 Key 时，打开菜单 **ShellGF → 工具 → 本地化 Excel 导表**（或点击 SO Inspector 底部的“打开本地化 Excel 导表工具”）。
3. 在窗口中填写 Key、中文及可选译文，点击“新增 Key 并同步所有语言”，工具会自动更新 Excel 和 JSON 并刷新目录引用。
4. 给 UI 的 TMP 文本挂 `LocalizedText`，填写相同 Key。

Key 区分大小写，例如 menu.welcome。缺少译文时显示中文，Key 不存在时显示 [Key]。

批量修改可编辑 `Localization/Editor/Excel` 下的表格，保存后点击“导出各语言 JSON”。
表格保留 Texts 表名及 Key、Context、Text 三列，无背景填充，A1:AZ1000 预铺黑色实线边框；直接在下方空白行填写，导出前先关闭 Excel。
默认字体与输入区统一为微软雅黑 11 号，表头加粗；复制外部内容请使用“仅粘贴值”。
游戏只读导出的 JSON，不直接读 Excel。

## 代码取词和切换语言

框架启动后调用：

```csharp
var game = GameApplication.Instance;
string text = game.Localization.Get("StartGame");

game.Settings.SetLanguage(Language.English); // 立即切换
game.Settings.Save();                       // 保存语言选择
```

Language 在 ShellGF.Runtime.Settings 命名空间。
带参数的文案用 {0}、{1}，调用 Localization.Format(key, 参数)，各语言保留相同参数。
Format 使用标准复合格式化，支持 {0:N2}、{0,8} 等数字格式和对齐，并按当前语言地区输出；若译文占位符格式错误，会自动打印警告并回退原始模板，不中断界面刷新；模块未初始化或已关闭时 `Get` 安全返回 `[Key]`，无效地区代码自动回退 `InvariantCulture`。params object[] 接口在传入 int、float 等值类型时会装箱，也可能创建参数数组；不适合每帧反复格式化。同一组参数可以复用数组，频繁变化的纯数字 TMP 文本使用其数值 SetText 重载。
LocalizedText 自动刷新；动态文字监听 Localization.Changed 后重新取词，界面关闭时解除监听。

## 删除文案或新增语言

删除文案：填写完整 Key，点“删除 Key 并同步所有语言”，再处理 UI 和代码中的旧引用。

新增语言：填写未用过的语言标识、显示名称、地区代码，点“新增语言”，自动创建 Excel、JSON 并绑定引用。
地区代码的含义、常用值及本机枚举清单见 [CultureCode 清单](../../Docs/Localization/CultureCodes.md)。当前项目默认配置中英双语（`zh-CN`、`en`），中性语言代码同样有效；主菜单左下角通过 `UILanguageDropUp` 上拉菜单切换并即时保存。
填写译文后重新导出 JSON，空译文显示中文。
“删除语言和对应文件”同步删除 Excel、JSON 和目录引用，文件进入回收站；基础中文不能删除。
已删除的语言名称和编号保留，不提供恢复功能。

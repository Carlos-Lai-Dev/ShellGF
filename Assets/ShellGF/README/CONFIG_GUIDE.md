# 通用配置（统一 JSON）

所有运行时配置统一使用 JSON，运行时目录与编辑期导表彻底分离：

- **`Configs/ConfigCatalog.asset`**：纯运行时 JSON 配置目录，只维护“配置名 → JSON 资产”的映射，不耦合 Excel。
- **独立 Excel 导表窗口**：菜单 `ShellGF → 工具 → Excel 导表`（也可在 `ConfigCatalog` 的 Inspector 底部一键打开），负责从 `.xlsx` 导出表格型 JSON（`{ "headers": [...], "rows": [...] }`），并可选同步登记到 `ConfigCatalog`。

## 管理 JSON 配置目录

选中 `Configs/ConfigCatalog.asset`：

1. 查看当前所有已登记的 JSON 配置，可点击“定位 JSON”或“移除登记”（仅取消目录引用，不删除原 JSON 文件）。
2. 将任意合法 `.json` 拖入 **JSON 文件**，点 **登记到目录** 即可供运行时读取。

## 使用独立 Excel 导表工具

打开菜单 **ShellGF → 工具 → Excel 导表**：

1. 配置 **Excel 源目录**（默认 `Assets/ShellGF/Configuration/Editor/Excel`）、**JSON 输出目录**（默认 `Assets/ShellGF/Configuration/Json`）及要同步登记的 **ConfigCatalog**（留空则仅导出 JSON 文件）。
2. 点击 **导出全部 Excel → JSON** 或单表的 **单独导出**；导表会自动保留目录里已登记的其他独立 JSON（如关卡 JSON）。
3. 各表的 JSON 可单独移动；再次导出仍更新各自原路径文件，保留引用和 GUID。
4. 可在窗口下方输入表名和参数列一键 **新建 Excel 模板表**（自动铺设微软雅黑 11 号与实线边框）。

## Excel 内容规范

首行是 `Id`、`Context` 和参数名，下面每行是一条配置：

| Id | Context | health | attack |
| --- | --- | --- | --- |
| EnemyBasic | 普通敌人 | 100 | 10 |
| EnemyStrong | 强力敌人 | 200 | 20 |

每个文件一张数据工作表，名称不限，说明表以下划线开头。
文件名不能重复；Id 只需在当前表中唯一，数字编号也按字符串读取。
布尔填 TRUE/FALSE，公式先粘贴为值。新增列或行后重新导出即可，不会生成 C# 文件。

## 游戏中读取

### 1. 读取表格型配置（Excel 导出）

```csharp
var configs = GameApplication.Instance.Configs;
int health = configs.Get<int>("Enemies", "EnemyBasic", "health");
int price = configs.Get<int>("Items", "ItemPotion", "price");

if (configs.TryGet("Enemies", "EnemyBoss", "health", out int bossHp)) { }
var enemyIds = configs.GetRowIds("Enemies");
```

小数用 `Get<float>`，文本用 `Get<string>`，布尔用 `Get<bool>`。
空白文本读为 `""`；数字和布尔列需填有效值。首次读取缓存整表，转场保留，关闭清空。

### 2. 读取嵌套结构 JSON 文档（如二维关卡）

```csharp
var configs = GameApplication.Instance.Configs;
var pack = configs.GetDocument<FruitsChapterConfigPack>("FruitsChapters");
string rawJson = configs.GetRawJson("FruitsChapters");
```

`GetDocument<T>` 使用 Newtonsoft.Json 反序列化为强类型对象，并按 `(配置名, 类型)` 缓存；转场保留，框架关闭时清空。

## 性能与生命周期说明

- 表格解析按返回类型缓存解析委托，常用基础类型不经过 `object` 装箱，数字与日期采用 `InvariantCulture`。
- 高频使用的数值建议在对象初始化时读取并保存在实例中，避免在 `Update` 中反复查表。

# 资源目录配置

Catalog 的意思是“目录”，在项目中指保存一组配置条目的 ScriptableObject 资产；Entry 的意思是“条目”，表示其中的一条配置。
例如 AudioCatalog 保存一组 AudioEntry，每条记录音频 ID、资源引用、预加载选项和保留期限。

AudioCatalog、UICatalog、PoolCatalog、SceneCatalog 按轻量强类型字符串 Key（`AudioKey` / `UIKey` / `PoolKey` / `SceneKey`）查找资源，彻底解耦框架核心与具体游戏枚举；游戏层在 `Assets/ShellGF/Game/Ids/` 维护各自常量表（`GameAudioKeys` / `GameUIKeys` / `GamePoolKeys` / `GameSceneKeys`）。ConfigCatalog 按配置名查找 JSON，LocalizationCatalog 按语言枚举查找 JSON，DisplayCatalog 按分辨率枚举查找宽高。业务通过模块使用配置，资源在 Inspector 拖入，不手填路径或加载 key。

## 统一命名

容器用 `…Catalog`，配置条目用 `…Entry`；同一领域的不同条目在名称中说明内容，避免只写笼统的领域名。类型和文件保持同名，私有嵌套类型保留在所属类中。

私有类型也加所属领域前缀：ObjectPool 表示一个运行时对象池，PoolInstance 记录池内实例，UIRuntimeEntry 记录界面运行状态，与配置 UIEntry 区分。请求、文档和绑定等内部类型同样采用 PromptRequest、SaveDocument、UITweenBinding 等明确名称。

| 容器 | 条目类型 | 每条配置表示什么 |
| --- | --- | --- |
| AudioCatalog | AudioEntry | 一个音频及其加载、保留选项 |
| UICatalog | UIEntry | 一个界面及其层级、保留选项 |
| PoolCatalog | PoolEntry | 一种池化预制体及其池配置 |
| SceneCatalog | SceneEntry | 一个场景 ID 与场景引用 |
| ConfigCatalog | ConfigEntry | 一个配置名与 JSON 引用（Excel 导出或独立 JSON） |
| LocalizationCatalog | LocalizationLanguageEntry | 一种语言、显示名称、地区代码及资源引用 |
| LocalizationTable | LocalizationTextEntry | 一条文案的 Key 与 Text；Table 是 JSON 文案表 |
| DisplayCatalog | ResolutionEntry | 一个分辨率枚举与宽高；这是内部条目类型 |

查询方法返回条目时使用 `GetEntry`，例如 UICatalog.GetEntry、PoolCatalog.GetEntry、LocalizationCatalog.GetEntry；返回资源 key、路径或宽高时，继续使用 TryGetKey、GetPath、GetSize 等直接说明结果的名称。

## 选哪个文件

文件都在 `Configs` 下：

| 文件 | 配什么 |
| --- | --- |
| AudioCatalog | 音频 |
| UICatalog | UI 预制体、显示层级 |
| PoolCatalog | 对象池预制体、预热数、闲置上限 |
| SceneCatalog | 场景 |
| DisplayCatalog | 分辨率枚举与宽高，见 [SETTINGS_GUIDE.md](SETTINGS_GUIDE.md) |
| ConfigCatalog | Excel 导出的配置 JSON 及独立 JSON 文档，见 [CONFIG_GUIDE.md](CONFIG_GUIDE.md) |

音频、UI 和池预制体先登记到 Addressables；场景要在 Build Settings 中启用。
通用配置使用 ConfigCatalog 导出或登记 JSON，其他目录按下面步骤配置。

## 新增或替换

### Key 型业务目录（Audio / UI / Pool / Scene）

1. 选中对应 Catalog。
2. 在底部填写唯一英文 Key（如 `HitEffect`），点“新增映射行”（**不修改框架源码，不触发重新编译**）。
3. 拖入资源并设置参数，点“保存当前映射”。换资源只需重新拖入并保存。
4. 在游戏层常量表（`Game/Ids/Game…Keys.cs`）中同步添加同名常量供业务代码调用。

重复的非空 Key 或含首尾空白的 Key 会显示错误并禁用保存按钮；空 Key 带资源时显示提醒，不自动修改映射。删除映射直接在 Inspector 列表中移除该条目并保存即可，资源文件不会被删除。

### 枚举型设置目录（DisplayCatalog）

DisplayCatalog 继续保留枚举增删和映射保存，新增后填写 Size 宽高。它没有 None，编号 0 是有效的默认分辨率，也参与重复检查并保留不删；宽高必须大于 0，已有编号保持不变。

Lifetime 选择缓存何时释放：

- 随场景释放：转场清理，下次重新加载。
- 常驻：缓存保留到框架关闭；转场仍会关闭 UI、归还池对象。

Preload 只表示提前加载，不代表常驻。

## 删除

- **Audio / UI / Pool / Scene 目录**：直接在 Inspector 的 `Entries` 列表中删除条目并保存，同步清理游戏层常量表引用即可，不修改框架源码。
- **DisplayCatalog**：“待删除枚举”默认 None，未选择时禁用删除按钮；编号 0 的保留成员不列入删除选项。“仅删除当前 SO 的映射”保留枚举；“删除枚举及当前映射”会同时改枚举源码，删除前先处理引用。
不要在 Play Mode 修改目录。

本地化用 LocalizationCatalog，分辨率用 DisplayCatalog，分别按对应配置维护。

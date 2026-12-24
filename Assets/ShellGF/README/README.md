# ShellGF 轻量游戏框架

目标：通用、轻量的单机游戏基础框架，提供明确的启动与释放流程，以及资源、场景、UI、音频、对象池、本地化、数值配置、设置和存档等基础能力。

## 设计与重构原则（长期约定）

- 后续所有新增、修改和重构都以高内聚、低耦合、职责清晰和长期可维护性为依据。精简重复流程、状态和无价值转发，不单纯为了减少脚本数量合并不同职责。
- 当前保留 Component、Module、Host 的职责划分：Component 负责 Inspector 配置、Unity 场景引用和模块创建登记；Module 负责功能逻辑、状态和资源管理；Host 负责统一生命周期。加密、解析、资源句柄等独立职责继续使用独立类。
- **S，单一职责**：依据修改原因划分职责，配置装配、功能规则和生命周期调度不互相堆叠。
- **O，开闭原则**：新增模块通过组件登记和已有接口扩展，不在 Host 中不断追加具体模块的类型分支。
- **L，里氏替换**：实现必须遵守初始化、更新、关闭及资源所有权的既定契约，替换实现时保持调用方可依赖的行为。
- **I，接口隔离**：只让有实际需求的模块实现对应接口，例如逐帧更新接口；不要求无需求模块提供空方法。
- **D，依赖倒置**：生命周期管理依赖模块接口；对确实需要替换或隔离测试的服务边界采用抽象，功能模块避免反向依赖具体 Mono 组件和游戏全局入口。构造函数注入具体类不等于已经完成依赖倒置。
- 结合实际需求应用 SOLID，不机械地给每个类增加接口、包装或层次。架构建议需说明适用条件、收益和成本，评估时明确已符合和仍待完善的部分，不笼统声称完全符合设计原则。

## 后续模块的实现标准

- 当前优先完善框架已有功能、使用流程和编辑器体验，待功能稳定后再考虑模块独立迁移与打包。暂不为独立复用拆分模块、增加适配层或更换现有 Addressables 加载方案；有具体功能需要时再调整。
- 保持通用、轻量的框架定位，先整理和完善已有基础能力。新增模块需有明确的通用复用需求，不预设某种游戏类型，也不按模块清单不断扩张。
- Steam 接入由使用者自行实现；输入方案及键鼠、手柄等设备支持由具体游戏决定。角色控制、交互、对话、背包、任务、战斗和剧情等玩法系统不作为框架默认模块。
- 不加入远程资源更新模块。游戏存档按总 SO 组合数据子 SO，统一加密保存整份数据，不提供各子 SO 的独立保存入口。
- 按正常启动、使用、关闭的顺序实现，不处理玩家在启动、加载或转场中主动退出游戏的情况；不为中途退出添加等待、取消、回退或额外状态。正常资源释放、文件校验和编辑器文件回滚仍保留。

- 后续新增或修改代码持续遵守以下异常与取消标准：只为真实的用户操作中断或编辑器交互添加必要处理，不因假设将来可能出错而增加 try/catch、CancellationToken 或通用防御包装；有明确使用场景时再按需添加。

- 优先保证人能顺着正常调用流程读懂代码，命名直接，职责明确。
- 配置容器统一命名为 `…Catalog`（目录 SO），其中的配置条目统一命名为 `…Entry`；同一领域有多种条目时写明含义，例如 `LocalizationLanguageEntry` 与 `LocalizationTextEntry`。返回条目的查询方法使用 `GetEntry`，返回路径、资源 key 或其他值的方法按返回内容命名。类型与文件同名，完整对应关系见 [CATALOG_GUIDE.md](CATALOG_GUIDE.md)。
- 类名包含所属模块或领域前缀，私有嵌套类型也适用；避免单独使用 Entry、Instance、Request 等笼统名称，例如 UIRuntimeEntry、PoolInstance、PromptRequest。
- 尽量精简，合并重复流程和状态；提取方法要有明确用途，避免零碎封装和层层跳转。
- 业务按钮保留原生 UnityEngine.UI.Button，在 OnOpened / OnClosed 中使用 onClick.AddListener / RemoveListener，直接绑定普通自定义方法。动画、音效是按钮固定表现，确认路由按按钮实例只初始化一次，缓存关闭、重新打开不重建或退订固定效果；业务监听独立增删，仍需等固定反馈结束再执行。业务不需要 base 调用、额外生命周期方法、确认参数、using、async、await 或 Forget，也不承担内部事件先后顺序。
- 按当前实际需求实现，避免提前增加通用接口、兼容分支或扩展层。遵守软件工程原则，同时保持轻量。
- 模块配置放在各自的 Mono 组件上，启动入口按子节点顺序登记，由 FrameworkHost 统一初始化、更新和关闭。需要逐帧运行时实现 IFrameworkUpdateModule，使用 OnUpdate 接收游戏时间与真实时间；其余模块只实现 IFrameworkModule，不添加空更新方法。
- try/catch 仅保留真实边界：普通界面关闭或取消按钮反馈、读取设置文件、清理临时文件、存档解析与解密校验，以及编辑器输入和文件回滚。设置保存、配置类型转换、启动、模块回调、场景事件和批量关闭中的错误直接报告，不重复捕获、包装异常或自动回退。资源归还、操作计数和恢复交互所需的 finally 保留；配置通过预制体和 SO 维护。
- CancellationToken 默认不加。当前仅 ResourceScope 内部创建取消源，用于资源所有者关闭后停止未完成的加载，ResourceModule 接收这个信号并归还资源。不向 UI.OpenAsync、资源集合加载、启动、初始化、场景和音频 API 增加外部取消参数，不创建模块全局取消源或关联取消源；后续有具体需求再添加。
- 后续所有运行时需要动态创建的物体，都先做成可在编辑器中修改的预制体，代码通过实例化预制体创建。层级、组件、布局、样式和默认参数在预制体中配置，不用 new GameObject、AddComponent 等代码临时拼装物体；代码只负责实例化、设置运行时数据及行为控制。对象池扩容创建的实例同样来自预制体。
- 后续模块的业务资源加载入口统一接收该模块的枚举 ID；本地化文案统一使用字符串 Key，不生成文本枚举。枚举到资源的映射保存在对应 Catalog SO，通过其 Inspector 维护，不在业务代码中传 key、GUID 或路径，也不在源码中写死映射。通用参数配置按表名、行 Id、参数名三个字符串读取，不生成枚举。
- 业务只负责资源的使用行为，模块按生命周期自动释放：普通打开、播放和生成接口不要求业务逐次 Dispose。UI.Close、Audio.StopMusic / StopSounds、Pool.Return 表示结束使用；Scene 缓存由统一转场入口清理，Persistent 缓存由所属模块关闭时清理。Handle 与 Scope 的所有权管理由模块负责，具体时机见 [RESOURCE_GUIDE.md](RESOURCE_GUIDE.md)。
- 需要手动加载任意资源时，Resources.LoadAsync / InstantiateAsync 直接接收 Inspector 配置的 AssetReference 并返回对象，默认归属请求发起时的活动场景，在该场景卸载后自动释放；常驻通过 ResourceLifetime.Persistent 指定。模块独立所有权使用 LoadHandleAsync / InstantiateHandleAsync，普通业务不需要接触返回句柄或逐次释放。
- Addressables 资源统一在 SO 中拖入资源引用，模块内部取得 RuntimeKey 后交给资源模块加载；场景保持枚举 → SO 场景引用 → 路径 → Unity 原生加载。本地化与通用配置均统一使用 JSON，由各自 Catalog 保存 TextAsset 引用。底层 ResourceModule 的 key 接口仅用于解析后的加载，不另加一套手填 Key 配置。
- 新增资源目录沿用 SO Inspector 的映射编辑、枚举增删、刷新和状态恢复方式，保持各模块独立。
- 每次增加或调整模块后，用中文解释入口、调用顺序、主要状态及使用示例。
- 每个模块必须有简洁的 Markdown 使用文档，统一放在本目录并沿用 `…_GUIDE.md` 命名。新增模块同步添加，修改用法同步更新，并在 README 和 MODULE_GUIDE 维护入口；内容以配置、常用代码和必要的生命周期说明为主，详细机制通过链接补充。
- 默认只检查代码，不主动编译、运行测试或进入 Play Mode；需要操作 Unity 资产时先说明必要的步骤。

## 当前范围

独立 URP 视觉插件的场景、参数和打包入口见 [PSX DIY 场景与导出](PSXDIY_GUIDE.md)。

框架提供生命周期、设置、Addressables 资源、音频、UI、通用预制体对象池、Excel 本地化与数值配置、原生场景切换与 SO 组合存档。游戏层使用 MenuScene 和 GameScene，不再保留旧演示入口、弹窗、场景或 Cube 加载功能。

| 目录 | 职责 / 命名空间 |
| --- | --- |
| Runtime/Core、Bootstrap、Settings | ShellGF.Runtime.Core / Bootstrap / Settings：模块约定、启动、用户设置 |
| Runtime/Resources | ShellGF.Runtime.Resources：资源加载与所有权 |
| Runtime/Configuration | ShellGF.Runtime.Configuration：统一 JSON 配置（Excel 导出表格 JSON 与独立结构化 JSON） |
| Runtime/Pooling | ShellGF.Runtime.Pooling：按枚举复用预制体、归还与场景清理 |
| Runtime/Localization | ShellGF.Runtime.Localization：字符串 Key 查询、格式化和语言通知 |
| Runtime/Audio | ShellGF.Runtime.Audio：音乐、音效、预加载与音源池 |
| Runtime/UI | ShellGF.Runtime.UI：界面登记、开关、缓存、动画与提示队列 |
| Runtime/Scenes | ShellGF.Runtime.Scenes：枚举场景加载、状态与场景资源集合 |
| Runtime/Saving | ShellGF.Runtime.Saving：整套 SO 存档、加密认证、安全写入与备份恢复 |
| Game/Bootstrap | ShellGF.Game.Bootstrap：GameApplication 游戏组装入口 |
| Game/Modules | ShellGF.Game.Modules：场景中的模块 Mono 组件、配置与依赖引用 |
| Game/Saving | ShellGF.Game.Saving：GameSaveData 总存档与 PlayerData 玩家属性 |
| Game/UI | ShellGF.Game.UI：业务面板、短提示与确认框界面 |
| Editor | ShellGF.Editor：仅编辑器工具 |
| Tests | EditMode 与测试夹具，不参与游戏构建 |

命名空间与目录对应，公开顶层类型单独一份同名文件。UnityEditor 代码仅放在 Editor 程序集或 UNITY_EDITOR 条件内。运行时动态创建物体统一实例化可编辑预制体，各模块不自行绑定全局按钮音效。

## 启动与当前游戏流程

默认运行 `Assets/ShellGF/Game/Scenes/MenuScene.unity`，Build Settings 只启用 MenuScene、GameScene，MenuScene 排第一。Editor 的 Play Mode Start Scene 同样是 MenuScene。

MenuScene、GameScene 引用 `Prefabs/Bootstrap/GameBootstrap.prefab`，实际组件为 `GameApplication`。模块初始化顺序：设置 → 存档 → 资源 → 数值配置 → 本地化 → 音频 → UI → 提示 → 对象池 → 场景；关闭反向执行。统一入口跨场景保留，新场景中的重复入口禁用并销毁；唯一 AudioListener 也放在持久入口上。不再经过独立加载场景。

两个场景的 GameBootstrap 实例均带有 Modules 子节点，下面是十个模块物体，各自挂载 SettingsComponent、SaveComponent、ResourceComponent、ConfigComponent、LocalizationComponent、AudioComponent、UIComponent、PromptComponent、PoolComponent、SceneComponent。SO、根预制体及模块依赖在对应组件中配置，GameApplication 不再集中保存这些配置字段。详见 [MODULE_GUIDE.md](MODULE_GUIDE.md)。

生命周期入口为：GameBootstrap.Awake 按子节点顺序扫描启用的 FrameworkModuleComponent → 各组件创建逻辑模块并登记到 Host → GameBootstrap.Start 顺序初始化 → GameBootstrap.Update 将 Time.deltaTime、Time.unscaledDeltaTime 交给 FrameworkHost.Update → 按注册顺序调用需要更新的模块的 OnUpdate。重复调用 StartFrameworkAsync 共享完整启动结果，OnStartedAsync 中的游戏准备只执行一次。只有 Host 处于 Running 状态才更新，初始化前和关闭后不分发；更新回调发起正常关闭时，本帧剩余模块也停止更新。音频的播放结束检测已接入，业务不需要自己轮询。

后续模块通过继承 FrameworkModuleComponent 的 Mono 组件登记，在 CreateModule 中返回逻辑模块，再将组件挂到 Modules 的子节点，依赖的组件排在前面。逻辑模块需要逐帧执行时实现 IFrameworkUpdateModule，例如暂停时仍继续的计时：

```csharp
private float elapsed;
public void OnUpdate(float deltaTime, float unscaledDeltaTime)
{
    elapsed += unscaledDeltaTime; // 游戏暂停时仍累计；游戏逻辑计时使用 deltaTime。
}
```

目前统一分发 Update，不预先添加没有实际使用的 FixedUpdate 或 LateUpdate。

GameApplication.Awake 调用 UI.CreateRoot 提前实例化 UIRoot，其 Fade 节点默认全黑；UI 初始化复用该根节点，模块就绪后应用显示设置、准备菜单 UI 与 MenuMusic，首次进入菜单在 UI 和音乐准备完成后淡入；缺少音乐映射时跳过播放。菜单提供开始游戏、设置、退出，左下角提供中英双语上拉选择框（`UILanguageDropUp`）；Game 界面右上角的暂停按钮打开 PauseWindow，提供继续游戏和返回主界面。打开暂停窗口设置 Time.timeScale = 0 并暂停背景音乐，关闭、释放或销毁时恢复打开前的倍率和本窗口暂停的音乐，音乐从原位置继续；返回主界面沿用确认弹窗，取消后保持暂停，确认后停止游戏音乐并播放菜单音乐。UI 动画和按钮音效继续工作。设置保留三项音量、禁用 BGM、禁用音效、全屏模式和两档分辨率，底部仅有“返回”，返回时保存。启动和其他模块操作结束后，再按相反顺序关闭模块。

当前界面在以下预制体中编辑：

- Prefabs/UI/MainMenuPanel.prefab
- Prefabs/UI/GameplayPanel.prefab
- Prefabs/UI/PauseWindow.prefab
- Prefabs/UI/SettingsWindow.prefab
- Prefabs/UI/LanguageWindow.prefab
- Prefabs/UI/TipPopup.prefab
- Prefabs/UI/ConfirmationPopup.prefab

界面和输入系统、点击音效均已迁出旧目录，并保留 GUID。正式脚本位于 Game 中，游戏层程序集为 ShellGF.Game。

## 枚举与资源映射

Configs 下保存 AudioCatalog、UICatalog、SceneCatalog、PoolCatalog、ConfigCatalog 五个资源目录 SO，由对应的 AudioComponent、UIComponent、SceneComponent、PoolComponent、ConfigComponent 引用。音频/UI/对象池统一拖入 Addressables 资源引用，运行时转成 key 加载，不提供手填 Key；场景继续拖入 Build Settings 场景。选中对应 SO，在 **Inspector** 编辑、预览和保存映射，新增枚举、仅删映射或删除枚举及映射；详见 [CATALOG_GUIDE.md](CATALOG_GUIDE.md)。映射不再硬编码在 AudioCatalog 源码或根预制体中。

GameApplication 不再配置音乐选择字段，MenuScene 直接使用 AudioId.MenuMusic，GameScene 使用 AudioId.GameMusic；在 AudioCatalog 中匹配到有效资源引用才加载并播放，未登记或未填写引用则跳过。具体资源只在 AudioCatalog 管理，场景模块与音频模块不互相依赖。

## 设置

详见 [SETTINGS_GUIDE.md](SETTINGS_GUIDE.md)。

DisplayCatalog 的 Inspector 支持新增分辨率枚举并追加映射行，导入后填写宽高并保存；已有编号保持不变，编号 0 的默认分辨率保留。

SettingsModule 保存三项 0～1 音量、MusicEnabled、SoundEnabled、FullScreen 和 DisplayResolution，Current 是不可变快照。音频模块订阅 Changed 应用音量与禁用开关；GameApplication 只在窗口模式或分辨率改变时调用 Screen.SetResolution，音量变化不重设窗口。宽高通过 Configs/DisplayCatalog.asset 的“分辨率枚举 → Size”读取，设置下拉框也从这份 SO 生成，并按配置顺序映射到枚举，调整顺序无需修改按钮代码。默认配置为 1920×1080 和 1280×720；全屏仍使用无边框 FullScreenWindow，另一模式为 Windowed。

```csharp
Settings.SetMasterVolume(0.8f);
Settings.SetMusicVolume(0.6f);
Settings.SetSoundVolume(0.7f);
Settings.SetMusicEnabled(false);
Settings.SetSoundEnabled(false);
Settings.SetFullScreen(false);
Settings.SetResolution(DisplayResolution.R1280x720);
Settings.Save();
```

默认文件位于 Application.persistentDataPath/ShellGF/settings.json。设置立即生效，面板点击“返回”时调用 Save 落盘；Shutdown 不自动保存。设置文件只保存设置项，不写入或校验版本号。缺少字段时沿用对应默认值（音频启用、全屏、1920×1080），已有设置保留。保存通过同目录临时文件提交，读取无文件、内容损坏或设置值无效时采用默认值；读取失败不会覆盖原文件。

## 存档

详见 [SAVE_GUIDE.md](SAVE_GUIDE.md)。`Configs/Saves/GameSaveData.asset` 与其引用的 `PlayerData.asset` 本身就是当前游戏数据；初始模板独立保存在 `Configs/Saves/Defaults`，由当前总 SO 的 Defaults 引用。初始化和新游戏把初始值写入当前 SO，读档更新同一组 SO，始终保持对象引用不变。Inspector 只读显示所选数据 SO 自身的状态，不做代理展示或内嵌玩家面板。游戏只有一份存档，`Game.Save()` 保存整份数据，`Game.Load()` 读取，`Game.NewGame()` 恢复初始值，`Game.RestoreSaveBackup()` 显式恢复备份；不自动读档或保存，不添加各子 SO 保存方法。

每个数据子 SO 分别序列化后组合成一份 JSON，再通过 AES-256-CBC + HMAC-SHA256 加密认证，经由 `ISaveStorage` 持久化：PC / Android / iOS / 编辑器默认由 `FileSaveStorage` 写入 `persistentDataPath/ShellGF/Saves/save.sav`（轮换 `.bak`），WebGL / H5 由 `SaveComponent` 自动切换为 `PlayerPrefsSaveStorage`（同步浏览器 IndexedDB）。密钥保留在当前总 SO 的隐藏字段中；备份该资产并保持构建间密钥一致。编辑器明确保存或成功读档时也会写入当前 SO 资产，便于停止运行后查看；损坏或版本不兼容的正式存档拒绝覆盖，恢复备份前保留原存档副本。离线客户端加密只提高修改门槛，不保证防作弊。当前未做 Player 验证。

后续数据类继承 SaveData，在当前总 SO 和独立模板分别配置各自的数据引用，即可加入整档保存。字段可声明为 SaveData，读档按实际子 SO 类型解析；同一字段的当前数据与模板实际类型必须一致。数据子 SO 的 Inspector 字段统一只读，由游戏代码修改，不添加 ValidateData 或属性数值范围限制。数据子 SO 仅保存值与可序列化普通结构，资源保存稳定 ID，不保存 Unity 对象引用。同版本新增模块或字段沿用独立模板默认值；破坏性结构变更递增版本，第一版不自动迁移。

## 通用数值配置

详见 [CONFIG_GUIDE.md](CONFIG_GUIDE.md)。所有运行时配置统一采用 JSON（UTF-8）：

- **Excel 配置表**：通过独立窗口 `ShellGF → 工具 → Excel 导表` 管理，一份 Excel 导出一份同名表格型 JSON（`{ "headers": [...], "rows": [...] }`），可选同步登记到 `ConfigCatalog`。首行是 Id、Context 和参数名，下面每行是一条配置；Id 在当前表中唯一，允许不同表使用相同 Id。读取使用 `GameApplication.Instance.Configs.Get<int>("Enemies", "EnemyBasic", "health")`、`TryGet` 及 `GetRowIds`。
- **纯 JSON 目录 (`ConfigCatalog`)**：只维护“配置名 → JSON 资产”映射，不耦合 Excel；任意外部或工具生成的嵌套 JSON（如 `FruitsChapters`）都可直接登记并通过 `GameApplication.Instance.Configs.GetDocument<T>("FruitsChapters")` 反序列化为强类型对象并缓存。

表格读取按返回类型缓存解析委托，常用类型不经过 object 数值装箱；首次访问解析并缓存，转场保留，关闭清空。Excel 只用于编辑器，源表全部检查通过后再写入，导出失败恢复原 JSON 和目录映射。

现有 Enemies.xlsx 与 Items.xlsx 两份源表各有两行示例，分别对应 `Configuration/Json/Enemies.json`、`Items.json`，保留原参数和资产 GUID。各表的 JSON 独立移动后，导出仍沿用各自的路径和引用；新表默认输出到 `Configuration/Json`。所有 Excel 去除背景填充，A1:AZ1000 预铺黑色实线边框，空白区域可直接输入。

## 资源

配置和常用代码见 [RESOURCE_GUIDE.md](RESOURCE_GUIDE.md)。

普通业务通过 UI、音频、对象池等模块的枚举 API 使用功能，也可以通过 Resources.LoadAsync / InstantiateAsync 手动加载任意 Addressables 资源；两种方式都由框架自动缓存和清理，不需要每次使用后手动 Dispose。模块资源在 Catalog 的 Lifetime 中配置，手动加载通过 lifetime 参数选择 Scene（默认）或 Persistent；完整规则见 [RESOURCE_GUIDE.md](RESOURCE_GUIDE.md)。

```csharp
var game = GameApplication.Instance;
await game.UI.OpenAsync(UIId.SettingsWindow);
await game.Audio.PlayMusicAsync(AudioId.GameMusic);
// 资源的缓存与生命周期清理由各模块管理。
```

通用 LoadAsync<T> 直接返回 T，InstantiateAsync 直接返回 GameObject；推荐传入 Inspector 中的 AssetReference。默认场景资源按请求发起时的活动场景分组，监听 sceneUnloaded 后自动释放，Persistent 缓存到资源模块关闭时释放。同一场景或常驻缓存中的相同地址与类型共享加载，实例化每次创建独立对象。常驻实例不传 parent，由框架作为根对象跨场景保留。

LoadHandleAsync<T>、InstantiateHandleAsync 是模块接入 Addressables 的底层句柄入口，由模块缓存或 ResourceScope 持有，不参与通用自动缓存。不要直接对框架持有的对象调用 Addressables.Release；自动实例的销毁也由所属集合负责。

ResourceScope 管理同一使用期限中的多份资源，关闭时取消请求并归还。通用自动缓存按场景和 Persistent 分别持有集合；场景附加资源也可由 Scenes.CurrentResources 持有，界面资源由各自面板的 Resources 持有。只有本所有者获取的资源才由其释放，不会清空全局 Addressables 服务。

AudioCatalog、UICatalog 与 PoolCatalog 的每条映射通过 Lifetime 选择“随场景释放”或“常驻”。转场由 UI.PrepareForSceneChangeAsync 统一取消提示、淡出，并在下一帧黑幕显示后一次遍历关闭常驻界面、释放场景界面与清空导航；随后等待 Pool.ReleaseSceneResourcesAsync 回收常驻池对象并释放场景池、等待 Audio.ReleaseSceneResourcesAsync 停止并清理随场景音频，再加载目标场景、准备目标 UI 与音乐并淡入。ButtonClick、SettingsWindow、LanguageWindow 默认常驻，其余界面及音频项随场景释放；新映射也默认随场景释放。已有资源映射和预加载选项保持原样。

普通关闭窗口和停止音频仍保留缓存；随场景缓存到转场时清理，常驻缓存到所属模块关闭时清理。场景附加资源在旧场景卸载完成后释放。各模块只归还自己持有的句柄，共享资源仍由 Addressables 的引用管理决定何时卸载；归还句柄不代表所有相关内存都会立即下降。

取消仅停止当前所有者等待，底层 I/O 可能继续并在结束后释放。UI 与场景释放各自的 ResourceScope 时发出取消信号；ResourceModule 没有全局取消源。常规加载等操作结束后再关闭模块，关闭时直接释放所有尚未归还的句柄。资源 API 限 Unity 主线程。

工程中只保留当前游戏需要的 Addressables 登记：菜单、游戏、设置、按钮点击音效、菜单和游戏背景音乐，分组为 ShellGF Game。Player 发布前仍需构建 Addressables 内容。

## 音频

详见 [AUDIO_GUIDE.md](AUDIO_GUIDE.md)。AudioRoot 只配置音源模板和 Pool；AudioId 定义音频枚举，Configs/AudioCatalog.asset SO 配置枚举、资源引用、启动预加载标记和 Lifetime。

ButtonClick、MenuMusic、GameMusic 分别对应点击音效、菜单场景音乐和游戏音乐；按对应映射的 Preload 决定是否启动预加载，未预加载时可使用异步 API 按需加载：

```csharp
Audio.PlaySound(AudioId.ButtonClick);
Audio.PlayMusic(AudioId.GameMusic);
Audio.StopMusic();
```

音乐、音效和预加载 API 都接收 AudioId，不带取消参数；改资源只改 AudioCatalog SO。音效使用 PlayOneShot，音乐使用 clip + loop + Play。同步播放需要已预加载，异步播放可按需加载，缓存按 Lifetime 在转场或模块关闭时归还。启动提前准备两个预制体音源，闲置池最多保留 8 个。PlaySoundAsync 等待开始，PlaySoundToEndAsync 等待本次声音自然结束；禁用音效时立即完成。

原生 Button 通过 UIPanel 按按钮实例持有的固定确认路由接入统一确认流程，同时等待可选 DOTween Animation 和点击音效，两者结束才执行业务，期间锁定当前面板防止重复提交。Opening Animation、Closing Animation、Button Animation 统一在 UIRoot 配置，面板和按钮本身不挂动画组件；Opening Alpha 也在根组件中维护；动画通过完成或中断回调结束，不设置超时或按时长自动释放界面。UIRoot/AnimationPreview 提供预览对象，运行时自动隐藏。三个动画字段都按引用启用，空引用跳过，无额外 bool 开关；播放模板时自动作用到当前面板或按钮，每次创建独立 Tween 后恢复配置，不会打断其他目标。时长、缓动曲线和目标值在 DOTween 组件中编辑，AutoGenerate / AutoPlay 均关闭；当前五个按钮使用 Scale + 两次 Yoyo 气泡效果。GameApplication.SwitchSceneAsync 停止 BGM、淡出至全黑，等待目标场景、UI 和对应音乐准备好后淡入。MenuScene 使用 AudioId.MenuMusic，GameScene 使用 AudioId.GameMusic 查找 AudioCatalog 映射，未配置则跳过。禁用 BGM 使用静音保留播放位置，重新启用立即恢复；禁用音效会静音已有音效并跳过新的播放。应用失焦/切后台时自动静音，WebGL 额外通过 `AudioModule` 混音余量、`AudioWebGLVisibilityBridge` 与 `ShellGFWebAudioVisibility.jslib` 挂起/恢复 WebAudio 并挂载原生 `DynamicsCompressorNode` 母线防爆音限幅器；WebGL 构建前后由 `WebGLTouchGuardPostBuild` 自动清理旧 `Build/` 哈希残留，并向 `index.html` 注入全端满屏自适应 CSS（隐藏 `#unity-footer`）、移动端防缩放、高分屏 `DPR ≤ 2`、`loaderUrl?v=` 与 `version.json` 非阻塞检新。

## 对象池

详见 [POOL_GUIDE.md](POOL_GUIDE.md)。通过 GameApplication.Pool 使用独立的 ObjectPoolModule；PoolId → PoolCatalog SO 预制体引用 → key → ResourceModule 加载。PoolRoot.prefab 只有一个未激活的 Idle 子节点，运行时从预制体创建所有实例。

支持 SpawnAsync 按需加载取出、PreloadAsync 提前准备、Spawn 同步取出、Return 归还及 ReleaseAsync 彻底清池。SO 配置预热数、闲置上限和 Lifetime；池数量与同时取出的数量没有固定上限，闲置上限只控制回收缓存。原有脚本可选实现 IPoolable.OnSpawned / OnReturned，不要求挂统一组件。每次取出恢复预制体局部姿态，归还后停用；转场回收常驻池对象并保留缓存，销毁随场景池的全部对象后才归还资源。PoolCatalog 当前为空，按实际项目在 Inspector 添加枚举和映射；框架不附带演示物体。

## UI 与动画

所有业务界面的预制体根节点统一配置 Canvas、CanvasGroup 和 GraphicRaycaster，纯展示短提示禁用射线检测。每个面板独立形成渲染批次，Canvas 关闭 Override Sorting；层级和同层顺序仍由 UIRoot 与 UIModule 管理。分组节点不加 Canvas，缩放统一由 UIRoot 的 CanvasScaler 控制，具体设置见 [UI_GUIDE.md](UI_GUIDE.md)。

MainMenuPanel、GameplayPanel、SettingsWindow 继承游戏层 GameUIBase，按钮均使用原生 Button，不增加按钮组件或脚本。UIPanel 在 Bind 时一次性初始化预制体按钮的固定反馈入口，后续打开只补初始化新生成的按钮；原固定入口随按钮保留。OnOpened / OnClosed 仅管理业务监听，框架在业务通知期间让 AddListener / RemoveListener 操作原业务事件，结束后继续使用同一固定入口，不重复绑定或退订固定效果。关闭只使旧点击失效，不拆除反馈。默认反馈播放统一动画，GameUIBase 组合音效；反馈完成后执行业务，回调仍只调用 Game.SwitchScene、Game.UI.Open 或 Game.Quit。

详见 [UI_GUIDE.md](UI_GUIDE.md) 和 [UI_ANIMATION_GUIDE.md](UI_ANIMATION_GUIDE.md)。业务脚本、预制体和 UIId 保持同名，后缀对应 UILayer：MainMenuPanel、GameplayPanel 使用 Panel；SettingsWindow、LanguageWindow、PauseWindow 使用 Window；TipPopup、ConfirmationPopup 使用 Popup。原枚举编号 4～9 保留，PauseWindow 追加为 10。UILayer 从下到上为 Panel、Window、Popup；UIRoot 保存对应层级节点、统一动画引用及黑幕，同层最后打开的界面在前。UIPanel 是框架公共基类，业务界面继续通过 GameUIBase 继承它。

```csharp
await UI.OpenAsync(UIId.SettingsWindow);
UI.Close(UIId.SettingsWindow);   // 隐藏并缓存。
UI.Release(UIId.SettingsWindow); // 销毁并归还资源。
```

UIPanel 通过 CanvasGroup 隐藏，隐藏不会触发 OnDisable。OnOpened / OnClosed 中成对添加和移除业务按钮监听。Window 自动维护导航栈：打开下一层收起上一层，关闭栈顶后恢复上一层，CloseAll / ReleaseAll 清空历史。面板不提供 Inspector 打开、关闭事件。开关动画通过 DOTween Animation 引用配置，框架自动等待完成，当前三个业务界面未配置开关动画。

输入预制体位于 Prefabs/UI/Input。优先使用当前场景已有 EventSystem，否则按入口配置创建；Player Settings 的 Active Input Handling 需匹配 Legacy 或 InputSystem 预制体。当前入口使用 InputSystem 版本。

## 通用提示

通用提示见 [PROMPT_GUIDE.md](PROMPT_GUIDE.md)。`Game.Prompts.ShowTip(Key)` 显示自动消失的短提示，`Game.Prompts.Confirm(Key, 普通方法)` 在确定后执行回调，也可通过 ConfirmAsync 获取 bool。短提示和确认框在现有 Popup 层分别排队，确认框位于短提示之上并阻挡下层 UI；转场与批量关闭清空两队，未完成确认返回 false。Clear 关闭提示并保留已加载缓存，实际释放由 UI 按 Lifetime 和关闭流程统一管理。退出和返回菜单已接入确认，设置与语言窗口不显示保存提示；预制体、显示时间和四语文案可直接编辑。

## 本地化

详见 [LOCALIZATION_GUIDE.md](LOCALIZATION_GUIDE.md)。每种语言一份 Excel，位于 Assets/ShellGF/Localization/Editor/Excel，只包含 Key、Context、Text 三列，不再使用数字文本 Id 或生成文本枚举。选中 Configs/LocalizationCatalog.asset，点击“导出各语言 JSON”；SO 保存 Language → JSON 引用，点击引用查看文本；源 Excel 使用编辑器专用资产引用，内部转换为路径，不在 Player 中保留。运行时解析为 Dictionary<string, string>，按大小写完全一致的 Key 查询，当前语言缺译显示中文。Excel 保持紧凑行列、完整横竖边框及冻结 Key 列。

GameApplication.Localization.Get("StartGame") 获取文本，Format("LanguageChanged", 参数) 处理整句格式。现有 UI 的 LocalizedText 组件直接填写字符串 Key，切换语言即时刷新；动态提示由面板重新查询。新增文案在 SO Inspector 填一次 Key、说明、中文及可选译文，点击“新增 Key 并同步所有语言”，自动追加各语言 Excel 并导出 JSON；“删除 Key 并同步所有语言”批量删除对应行及译文。也可继续手工编辑 Excel 后导出。修改 Key 时同步界面和代码引用。

Inspector 的“新增语言”只接受未用过的语言标识，追加 Language 枚举与 SO 映射，同步创建独立 Excel、JSON 及引用；显示名称、地区代码与玩家列表来自 SO。“待删除语言”默认 None，未选择时禁用删除按钮；“删除语言和对应文件”移除当前映射与玩家选项，并将 Excel、JSON 放入回收站，保留语言历史名称与编号，不提供恢复功能或复用旧标识。语言保存到用户设置，默认中文；当前默认配置中英双语（`Chinese` / `English`），主菜单左下角通过 `UILanguageDropUp` 向上展开选项列表，选中后即时刷新并自动保存。

## 场景

详见 [SCENE_GUIDE.md](SCENE_GUIDE.md)。启动预制体引用 SceneCatalog SO，将 SceneId 映射到拖入的场景引用：

```csharp
var game = GameApplication.Instance;
await game.SwitchSceneAsync(SceneId.GameScene);
await game.SwitchSceneAsync(SceneId.MenuScene);
```

SceneModule 按 SceneCatalog 解析目标，用 Single 直接加载并卸载旧场景。游戏按钮调用 GameApplication.SwitchSceneAsync(目标枚举)，入口协调黑幕、输入、UI 和音乐；核心场景模块不依赖 UI 或音频。黑幕位于 `Prefabs/UI/UIRoot.prefab` 的 Fade 节点，两个 DOTween Animation 配置 Fade TO 1（0.25 秒）与 TO 0（0.3 秒）；先全黑再加载，目标 UI 和游戏音乐准备好才淡入。独立加载场景、黑幕预制体及其自定义动画脚本已删除。

同目标请求共享第一次的任务，不同目标并发被拒绝。场景切换不提供取消参数，切换结束后再关闭框架。保留清除忙碌状态、恢复输入和释放资源的收尾；加载错误直接报告，不自动重试或恢复原场景。

启动和转场只使用 UIRoot/Fade 黑幕，不显示加载文字或进度条。GameApplication.Awake 提前创建默认全黑的 UIRoot，模块初始化后由 OnStartedAsync 准备菜单 UI 和音乐，再调用 UI.FadeInAsync 显示菜单；后续通过 SwitchSceneAsync 先淡出，再加载场景、准备 UI 和音乐，最后淡入。加载失败时解除黑幕和输入锁，原异常直接报告。不增加独立加载场景或 UI 层级。

## 字体

- Excel 源表统一使用微软雅黑 11 号，表头加粗；默认字体、各单元格样式及预铺空白输入区同步统一，手动新增行列和新建表格沿用同样字体。复制外部内容时使用“仅粘贴值”，避免带入来源格式。
- [批量替换字体](FONT_GUIDE.md)：菜单 ShellGF → 工具 → 一键替换字体。指定 TMP 字体及可选材质，或旧版 Text / TextMesh 字体，批量处理所选目录的预制体和场景，包含未启用文本。保留字号、颜色、对齐与字体样式；可同步 TMP 默认字体。已打开场景和预制体保留未保存状态，并支持撤销本次字体修改；其他修改过的资产直接保存。
- [卡通字体](../Fonts/Cartoon/README.md)：CartoonCJK 为独立合并的四语字体，保留描边，备用列表为空。
- [像素字体](../Fonts/Pixel/README.md)：PixelCJK 为独立合并的四语字体，备用列表为空，无地区分支。
- 当前对比预览为 Fonts/Cartoon/FourLanguagePreview.prefab 和 .png；旧单语与早期多语言预览已移除。
- 字体源文件和许可证属于运行时动态补字依赖，保留；删除了未使用的旧 TMP 默认 SDF 字体及材质。

## 检查与限制

运行时正常路径中的装箱优化：设置枚举用泛型合法值缓存，音量文本使用 TMP 数值 SetText，UI 动画反射写入和调用复用已装箱常量。标准本地化／提示的 object 参数、可选 DOTween 反射字段读取及异常诊断仍可能涉及装箱；具体限制见各模块指南，不承诺全框架零 GC。

第三方角色示例的配置与步频同步见 [ECM2 角色动画](ECM2_ANIMATION_GUIDE.md)。

默认只检查代码及必要的资产引用，不主动运行项目编译验证、测试或 Play Mode。现有测试覆盖生命周期、设置、资源所有权、UI 缓存、用户取消、原错误传递及 DOTween 动画收尾；动画使用测试夹具，不依赖已删除的业务演示 UI。真实资源测试使用保留的菜单预制体。共享异步请求使用 UniTask 的 AsyncLazy 保存一次操作和结果，不再逐层捕获异常再手动转发。模块启动错误不会自动回退，批量操作的代码错误也不会被合并后继续执行；显式关闭仍按已启动模块反向释放。

已提供 SO 组合存档与本地化模块。Steam 接入和游戏输入由具体游戏实现，远程更新不纳入范围；未进行实际运行或 Player 打包验证。

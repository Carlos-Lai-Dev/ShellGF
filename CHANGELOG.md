# ShellGF 版本记录

## 0.34.2 — 全面切换为免费版 DOTween 并清理残留第三方引用（2027-01-01）

- **移除 DOTween Pro 反射依赖，全面支持免费版 DOTween**：重构 `UITweenPlayback`、`UIRoot` 与 `UIPanel`，直接基于免费版 `DG.Tweening.DOTween.To` 实现面板开关淡入淡出+弹性缩放、按钮 Yoyo 气泡反馈与场景黑幕淡入淡出，彻底移除对付费插件 `DOTweenAnimation` 组件的反射依赖；未安装 DOTween 时仍保持零报错静默跳过。
- **清理文档残留**：移除 `Documentation~/MODULE_GUIDE.md` 中残留的 `PSXDIY` 与 `ECM2` 第三方文档死链，更新 `Documentation~/UI_ANIMATION_GUIDE.md` 为免费版 DOTween 配置说明。

## 0.34.1 — 单 Git URL 一键安装（UniTask 自动补装引导）（2027-01-01）

- **真正单 URL 安装体验**：为所有依赖 UniTask 的程序集添加 `versionDefines`（`com.cysharp.unitask` → `SHELLGF_UNITASK`）与 `defineConstraints: ["SHELLGF_UNITASK"]`，并新增零依赖编辑器引导程序集 `ShellGF.Editor.Dependencies`（`UniTaskDependencyBootstrap`）。
- 用户在 Unity Package Manager 中仅粘贴 1 个 `https://github.com/Carlos-Lai-Dev/ShellGF.git` URL 即可零红错导入；官方包（Addressables / TMP / Newtonsoft / uGUI）由 `package.json` 自动拉取，缺失 `UniTask` 时自动通过 `Client.Add` 补装并在完成后激活编译，同时提供菜单 `ShellGF → 工具 → 安装前置依赖 (UniTask)` 供离线重试。

## 0.34.0 — 内置 UPM 起步示例（StarterGame）与单仓库发布（2027-01-01）

- **UPM 官方 `Samples~` 起步模板**：新增 `Samples~/StarterGame` 完整轻量示例（< 1 MB，包含 `GameApplication`、10 个模块组件、`Game*Keys`、`MenuScene` / `GameScene`、7 个 UI 预制体、Catalog SO、存档模板与 Excel/JSON 数据示例）；彻底剥离 44 MB 自定义字体、可选 DOTween 组件、新输入系统及第三方 3D/角色插件依赖，确保任意全新 Unity 项目零报错导入。
- **一键示例初始化菜单**：在 `ShellGF.Editor` 新增 `StarterSampleSetup`（菜单 **ShellGF → 工具 → 初始化 StarterGame 示例**），自动登记示例 Addressables 资源、同步 `SceneCatalog` 与 Build Settings 场景，并为示例 UI 文本自动补齐目标工程的默认 TMP 字体。
- **统一单仓库发布**：`Carlos-Lai-Dev/ShellGF` 正式作为唯一的纯净 UPM 核心包仓库，提供核心包 + 文档 + 内置 `Samples~` 一站式拉取体验。

## 0.33.0 — WebGL/H5 适配、统一 JSON 配置、独立导表窗口与稳定性加固（2026-12-31）

- **独立 UPM 包抽离 (`com.shellgf.core`)**：
  - 将框架 `Runtime`、`Editor`、`Plugins/WebGL`（保留全部 `.meta` GUID）及 14 份核心模块文档抽离至独立 UPM 包 `com.shellgf.core`，支持通过本地 `file:` 路径与 GitHub Git URL 复用；补充完整架构说明与 UPM 安装文档 `README.md`。
- **业务资源标识解耦（UPM 就绪）**：
  - 移除 Runtime 层的业务枚举 `UIId`、`AudioId`、`PoolId`、`SceneId`，替换为轻量强类型字符串值类型 `UIKey`、`AudioKey`、`PoolKey`、`SceneKey`；保留 `DisplayResolution` 与 `Language` 通用设置枚举。
  - 在游戏层 `Assets/ShellGF/Game/Ids/` 新增 `GameUIKeys`、`GameAudioKeys`、`GamePoolKeys`、`GameSceneKeys` 常量表；`PromptModule` 改由 `PromptComponent` 注入 `tipKey`/`confirmationKey`，`AudioModule` 移除硬编码 `PlayButtonSoundAsync`，框架核心与具体游戏零耦合。
  - 新增 `CatalogKeyDrawer` 与 `KeyCatalogInspector`，4 个业务 Catalog Inspector 直接维护字符串 Key 并即时校验，新增映射不再改源码或触发重编；无损迁移 4 份 Catalog 资产与 `GameBootstrap.prefab`。
- **跨平台存储与 WebGL/H5 工程化**：
  - 存档模块抽象 `ISaveStorage`，拆分为 `FileSaveStorage`（PC/移动/编辑器）与 `PlayerPrefsSaveStorage`（WebGL/H5，由 `SaveComponent` 自动切换并同步浏览器 IndexedDB）；新增 `SaveModule.QuarantineCorruptMain()` 隔离损坏主档。
  - `SettingsModule` 抽象 `ISettingsStorage`（`FileSettingsStorage` / `PlayerPrefsSettingsStorage`），由 `SettingsComponent` 按平台装配，与 `SaveModule` 的 `ISaveStorage` 保持架构一致；抽象 `IResourceLoader` 接口，由 `ResourceModule` 实现并注入 `ResourceScope`、`UIModule`、`AudioModule`、`ObjectPoolModule`、`SceneModule`，解除功能模块对 Addressables 具体类的耦合。
  - `GameApplication` 启动自动尝试读档并在损坏时自动回退备份或隔离坏档，支持 `autoSaveOnPauseOrQuit`、失焦/切后台自动静音，并提供 `OnSceneChanging` / `OnSceneResourcesReleasing` / `BeforeScenePreparedAsync` 转场扩展钩子。
  - 新增 `WebGLTouchGuardPostBuild` 构建前后处理器，自动清理旧 `Build/` 哈希残留，并向 `index.html` 注入全屏自适应、HarmonyOS UA 识别、DPR 上限、页内启动与错误浮层、`webglcontextlost` 恢复监听及 `version.json` 防缓存检新；补齐 WebGL 音频可见性桥接与母线防爆音限幅。
- **统一 JSON 配置与独立导表窗口**：
  - 数值配置由 TSV 升级为统一 JSON（`ConfigJsonCodec`），支持 Excel 表格型 JSON（`Get<T>` / `TryGet` / `GetRowIds`）与任意嵌套结构化 JSON（`GetDocument<T>` / `GetRawJson`）。
  - `ConfigCatalog` 与 `LocalizationCatalog` 剥离编辑期 Excel 耦合，改由独立窗口 `ConfigExcelWindow`（`ShellGF → 工具 → Excel 导表`）与 `LocalizationExcelWindow`（`ShellGF → 工具 → 本地化 Excel 导表`）按目录与资产 GUID 灵活维护。
- **主菜单语言交互精简**：
  - 移除 `SettingsWindow` 中的语言入口，在 `MainMenuPanel` 左下角新增 `UILanguageDropUp` 上拉选择框，默认精简为中英双语（`Chinese` / `English`），选中即时刷新并保存。
- **全面代码审查与测试补齐**：
  - 修复 `UIPanel` 未激活按钮反馈漏注册、`UIModule` 入场排队关闭重开与转场竞态、`UITweenPlayback` 反射空检查、`ResourceModule`/`AudioModule`/`SceneModule`/`FrameworkHost` 异步关闭状态守卫及多处编辑器路径/回滚边界问题；统一 Editor 与 Tests 嵌套类领域前缀命名。
  - 新增 `AudioModuleTests`、`ObjectPoolModuleTests`、`LocalizationModuleTests`、`SceneModuleTests` 及 `ConfigJsonCodecTests`，补齐全部 11 个 Runtime 模块的 EditMode 测试覆盖。

## 0.32.7 — 统一面板 Canvas 配置（2026-11-05）

- 七个业务界面的预制体根节点统一配置 Canvas、CanvasGroup 和 GraphicRaycaster，补齐菜单、游戏、设置与语言窗口的画布和射线检测组件；短提示保留点击穿透。
- 面板 Canvas 统一关闭 Override Sorting、清零独立排序值并开启 Gamma 顶点色与 TexCoord1，继续使用现有 UI 层级和同层顺序；分组节点不新增画布，缩放沿用 UIRoot。
- UIPanel 声明组件依赖，更新 UI 配置指南及模块入口。仅做代码及资产静态检查，未编译、运行测试或进入 Play Mode。

## 0.32.6 — 移除面板开关事件（2026-11-05）

- 移除 UIPanel 的 Opening / Closing UnityEvent、Inspector 配置及七个面板预制体的对应序列化字段。
- 保留 OnOpened / OnClosed 业务生命周期与 UIRoot 自动开关动画，相关测试源码改用业务生命周期检查。
- 仅做代码及必要资产检查，未主动编译、运行测试或进入 Play Mode。

## 0.32.5 — 修复测试程序集引用（2026-11-03）

- 根据 Unity 已有编译日志，补齐 EditMode 测试对 ShellGF.Audio、ShellGF.Pooling 和 ShellGF.Scenes 的直接引用，修复新增目录校验测试无法解析类型的八条编译错误。
- 暂停窗口的非序列化音频字段改名为 audioModule，消除遮蔽 Unity Component.audio 的命名警告。
- 检查程序集依赖及源码引用；未主动编译、运行测试或进入 Play Mode。

## 0.32.4 — 更新分发与提示缓存（2026-11-03）

- FrameworkHost 在每个模块更新前检查运行状态；更新回调发起正常关闭后，立即停止本帧后续分发。
- PromptModule 清空请求时关闭提示，已加载实例由 UI 缓存；转场按 Lifetime 释放，关闭框架仍统一释放全部资源，加载中的提示关闭时仍取消加载。
- 补充更新中同步/异步关闭、提示清空与批量关闭、随场景释放和常驻复用的回归测试源码；仅做代码检查，未主动编译、运行测试或进入 Play Mode。

## 0.32.3 — 目录路径、映射校验与存档类型（2026-11-03）

- 移除恢复语言入口和旧 Excel 复用逻辑，仅允许新增未用过的语言标识；删除继续保留历史枚举名称与编号，文件仍进入回收站。
- TXT 导出按每张表已有的 TextAsset 路径写入，独立移动文件后保留各自 GUID；创建、定位与删除共用同一套路径解析，原有导出回滚保留。
- 四类资源目录 Inspector 提示重复非空 ID 并禁用保存按钮；None 引用资源时提醒，不修改映射，也不增加运行时校验。
- 存档按当前子 SO 的实际类型创建读档临时容器，初始化时核对其与模板的实际类型一致，支持 SaveData 基类字段。
- 补充文件移动后引用保留、目录校验及基类存档字段的回归测试源码；仅做代码检查，未主动编译、运行测试或进入 Play Mode。

## 0.32.2 — 重复流程精简与移除动画超时（2026-11-03）

- GameBootstrap 的完整启动流程共享首次结果，模块初始化后的游戏准备只执行一次，关闭后仍禁止重启当前入口。
- 设置与存档共用 AtomicFile 完成临时写入、替换和清理；加密、文件校验、备份及显式保存行为保持不变。
- 中文占位符在每次导出中只解析一次，语言窗口通过事件刷新；资源加载直接报告原异常，对象池移除加载期间退出的冗余判断。
- 删除 UI 动画超时配置、计时协程、超时释放回调和专用时长计算，保留完成、中断、关闭和资源释放流程。
- 补充完整启动去重与失败结果共享的测试源码，更新资源异常断言；仅做代码检查，未主动编译、运行测试或进入 Play Mode。

## 0.32.1 — 初始化状态与目录扩展整理（2026-11-03）

- 资源初始化等待完成后检查 Addressables 操作状态，失败直接报告错误，不再误标记为已初始化；保留句柄释放与操作计数归还。
- 设置快照拒绝无效分辨率枚举，读取损坏设置沿用原有默认值回退；补充文件保留、拒绝修改和通知状态的测试源码。
- 资源目录 Inspector 的枚举类型、源码路径与新增行默认值改由各自 Inspector 维护，共用映射编辑、引用检查及文件回滚流程。
- 仅做代码检查，未主动编译、运行测试或进入 Play Mode。

## 0.32.0 — 模块 Mono 组件与场景节点（2026-11-03）

- 新增 FrameworkModuleComponent 基类及十个游戏模块 Mono 组件，配置与依赖由各自组件维护，启动入口按启用节点的层级顺序创建并登记逻辑模块。
- GameBootstrap 预制体新增 Modules 和十个子物体，迁移原有十二项资源引用并绑定组件依赖；MenuScene 与 GameScene 共用预制体自动同步，保留原 GUID。
- GameApplication 继续提供原业务访问入口，不再集中创建模块或保存模块配置；初始化、Update 和反向关闭仍由 FrameworkHost 统一管理。
- 回读两个场景的节点、脚本和引用，并检查十个组件能创建、登记十个逻辑模块；未执行初始化、运行测试或进入 Play Mode，保留原场景状态。

## 0.31.0 — Mono 入口统一分发模块更新（2026-11-03）

- GameBootstrap 接收 Unity Update 并将游戏时间、真实时间传给 FrameworkHost；仅在模块全部初始化完成后，按注册顺序分发更新，关闭后停止。
- 新增可选 IFrameworkUpdateModule，普通配置、设置和存档模块继续使用 IFrameworkModule，无需添加空 Update。
- AudioModule 的播放结束检测和音源回收改由 OnUpdate 驱动，移除独立的 UniTask 逐帧循环；保留暂停音乐与按钮音效完成通知。
- 延续现有 Mono 入口登记方式和依赖顺序，不增加组件壳、反射注册或新的异常包装。补充初始化期间不更新、更新顺序、暂停时间和关闭后停止更新的测试源码；仅做代码检查，未主动编译、运行测试或进入 Play Mode。

## 0.30.0 — 按正常流程精简异常与关闭逻辑（2026-11-03）

- 不再处理启动、加载或转场过程中退出游戏：移除启动完成协调、模块关闭等待加载收尾及相应任务缓存；正常关闭仍反向释放资源。
- 设置保存和配置类型转换直接报告原异常，入口复用 UniTask 默认异常上报；转场保留黑幕、输入和订阅清理，移除失败提示兜底。
- 本地化与资源目录 Inspector 分别统一处理按钮操作异常，保留文件回滚、存档损坏和解密校验，以及普通 UI 关闭所需的取消与资源归还。
- 提示请求不再为模块退出保存共享任务；同步使用约定，移除三项不再支持的中途关闭测试源码。仅做代码检查，未主动编译、运行测试或进入 Play Mode。

## 0.29.3 — 按钮黑底白框（2026-11-02）

- 所有界面的原生按钮及统一动画预览按钮增加细白色外轮廓和黑色背景，灰色悬浮、选中与按下反馈仅作用于内侧背景，外框保持白色。
- Game 界面保持透明，仅暂停按钮恢复黑色背景；沿用原有按钮事件和动画，不进入 Play Mode 或运行测试。

## 0.29.2 — 设置静默保存（2026-11-02）

- 设置和语言窗口返回时继续自动保存，移除成功、失败等保存提示及对应文本节点；保存异常只记录日志，仍关闭界面。

## 0.29.1 — 窗口外轮廓与透明游戏界面（2026-11-02）

- 设置、语言、暂停、确认弹窗及短提示增加细白色外轮廓，保持黑白配色和现有尺寸。
- 移除 GameplayPanel 的全屏背景，暂停按钮常态背景透明、悬浮显示灰底，避免遮挡游戏画面。
- 通过 Unity 预制体接口修改并检查静态显示、业务引用及场景状态，不进入 Play Mode 或运行测试。

## 0.29.0 — 黑白简洁 UI（2026-11-02）

- 菜单、游戏、设置、语言、暂停、确认和短提示预制体统一黑底白字，按钮使用灰色悬浮、选中和按下反馈；加载提示及动画预览同步采用黑白配色。
- 移除品牌标语、游戏占位文字、彩色装饰、边框和阴影，重新调整窗口大小、按钮比例、字号、间距和控件对齐。
- 设置和语言窗口移除日常操作说明与重复的语言切换提示，保留保存失败反馈；维持原生控件、业务引用、统一动画和本地化入口。
- 通过 Unity 预制体接口保存并检查静态渲染、文字适配及资源绑定，保持原有场景状态，不进入 Play Mode 或运行测试。

## 0.28.2 — 暂停窗口同步暂停背景音乐（2026-11-02）

- AudioModule 提供 PauseMusic、ResumeMusic 和 IsMusicPaused，暂停时保留音源与播放位置，停止或切歌后清除暂停状态。
- PauseWindow 打开时暂停正在播放的背景音乐，关闭或销毁时只恢复本窗口暂停的音乐；返回菜单仍由转场停止旧音乐并播放菜单音乐，按钮音效不受影响。
- 同步简短教程和说明；仅检查代码，未主动编译、运行测试或进入 Play Mode。

## 0.28.1 — 重复代码整理（2026-11-02）

- 配置、本地化及枚举编辑共用原子文件写入，保留各自导出、导入与失败回滚流程。
- 启动和转场共用界面、音乐准备及淡入流程，保持原有加载阶段、输入恢复和资源释放顺序。
- 配置表 Inspector 每次绘制统一读取 TXT 映射，显示与定位优先使用同一资产引用；明确 UIPanel.Resources 是面板的 ResourceScope。
- 保持公开接口和序列化字段不变；仅检查代码，未主动编译、运行测试或进入 Play Mode。

## 0.28.0 — 转场黑幕加载提示（2026-11-02）

- UIRoot/Fade 下新增 SceneLoading 预制体子节点，右下角显示加载文字和短进度条，不新增 UI 层级或场景。
- SceneLoadingView 接收场景真实进度，界面和音乐准备阶段只显示阶段文字；完成后随黑幕淡出。初次准备菜单时也显示准备阶段。
- 游戏入口接入阶段更新、进度订阅及最终清理；同目标重复切换共享任务，不同目标并发请求被拒绝。失败时恢复交互并显示失败提示，原异常继续报告。
- 四语 Excel、JSON 同步增加六条加载文案；保留原表格数据、字体和实线边框。检查预制体引用、四语静态渲染和场景状态，未运行测试或进入 Play Mode。
- 文案编辑工具新增行时沿用已有正文的换行样式，避免预铺空白格导致长提示被截断。

## 0.27.0 — Game 场景暂停窗口（2026-11-02）

- GameplayPanel 将返回菜单入口改为右上角暂停按钮，打开新建 PauseWindow；脚本、枚举及预制体同名，登记为随场景释放的 Window。
- 暂停窗口提供继续游戏、返回主界面；打开时暂停游戏时间，关闭或销毁时恢复原倍率。返回主界面沿用确认队列，取消后保持暂停，场景切换关闭窗口时恢复时间。
- 通过 Unity 原生 API 创建并绑定预制体和 Addressables 引用；四种语言 Excel、JSON 同步增加 Pause、Paused、Resume、MainMenu。
- 回读资产引用、检查界面渲染与场景状态，不运行测试或进入 Play Mode。

## 0.26.1 — Excel 手动输入字体统一（2026-11-02）

- 当前全部 Excel 的默认字体、已有内容和空白输入区统一为微软雅黑 11 号，保留表头加粗，移除字体样式的主题覆盖。
- 新建配置表采用相同字体；新建语言和面板添加文案继承统一后的源表样式。保持数据、实线边框、列宽和冻结设置。

## 0.26.0 — 编辑器批量替换字体（2026-11-02）

- 新增 ShellGF → 工具 → 一键替换字体，支持按目录扫描和批量替换 TMP、旧版 UI Text 及 TextMesh，包含未启用对象。
- TMP 可指定匹配字体图集的材质预设，并可同步更新 TMP 默认字体；保留文本字号、颜色、对齐和粗体等设置。
- 通过 Unity 原生 API 修改预制体、场景和嵌套实例引用。已打开内容保留待保存状态并支持撤销，未打开的修改资产保存后释放，恢复原活动场景。
- 增加简短使用教程；检查导入和只读扫描，不主动替换现有字体、不运行测试或进入 Play Mode。

## 0.25.3 — 空白输入区预铺实线边框（2026-11-02）

- 当前全部 Excel 的 A1:AZ1000 逐格预铺四边黑色实线，关闭显示网格线，保留已有数据、备注和列宽。
- 新建配置表同样预铺实线输入区；新增语言复制中文表的预铺格式。
- 多语言面板新增 Key 接在实际内容后，不受预铺空行影响；删除 Key 清空内容并保留边框。

## 0.25.2 — 整张工作表显示网格线（2026-11-02）

- 当前全部 Excel 打开整张工作表的网格线，空白行列也显示格子；保留已有边框、无底色样式和所有数据。
- 新建配置表默认显示网格线；新增语言继承中文表的同样设置，无需预填固定数量的空行。

## 0.25.1 — 表格样式与文件同步（2026-11-02）

- 项目内 7 份 Excel 去除背景填充，补齐表格线框，保持数据、备注、列宽及冻结设置；新建配置表采用无底色、有边框的表头和空数据行。
- ConfigCatalog Inspector 在每份 Excel 下显示实际 TXT TextAsset 引用；删除配置同步将 Excel、TXT 放入回收站并移除目录引用。
- 新建语言立即生成 Excel、JSON 并绑定引用；删除语言同步移除对应文件和目录映射，保留枚举编号。多语言 Key 增删继续同步 Excel 和 JSON。
- 更新简短教程及删除操作的独立测试夹具源码，不运行测试或进入 Play Mode。

## 0.25.0 — TSV 参数文本与字符串索引（2026-11-02）

- 参数配置改为一份 Excel 导出一份同名 TXT，使用 UTF-8 TSV，保留表头、Context 和数据行；支持 Tab、引号、换行字段的转义及解析。
- 删除 ConfigId 枚举，改为 `Configs.Get<int>("Enemies", "EnemyBasic", "health")`，Id 在各自表内唯一。首次读取建立缓存，新增行列无需生成 C# 文件。
- ConfigCatalog 每张表只保存表名及 TextAsset 引用，保留原有新增、登记、移除操作；去掉参数配置的枚举面板，并从资源目录 Inspector 移除实际加载标识展示。
- 将 Enemies、Items 两组输出迁移为 TXT，保留原参数和资产 GUID；更新教程及测试源码，正常导入和资产回读，不主动运行测试或进入 Play Mode。

## 0.24.0 — Inspector 管理配置表（2026-11-02）

- ConfigCatalog Inspector 新增整表操作：填写表名及参数列，创建带表头的 Excel、同名空 JSON 并登记；已有 Excel 可直接登记并导出。
- 已登记列表提供打开 Excel、定位 JSON 和移除配置。移除同时取消源文件登记与对应的全部行映射，文件及历史编号保留，可重新登记恢复；支持移除最后一份源表。
- 新增标准 xlsx 表头写入器，不依赖 Office。创建和登记失败会恢复目录状态，避免覆盖已有同名文件；沿用 JSON 导出的回滚、枚举与 Inspector 状态恢复流程。
- 原来的枚举与原始映射工具保留在高级折叠项，更新简短教程和相关测试源码。正常导入，无主动编译、测试或 Play Mode。

## 0.23.2 — 配置两份独立 Excel 与 JSON（2026-11-02）

- 新增 Items.xlsx，包含药水、铁剑两行 price 和 stackLimit 示例，已与 Enemies.xlsx 一起登记到 ConfigCatalog 的 Source Excels。
- 实际导出 Enemies.json 和 Items.json，共四条配置映射；保留敌人原编号、JSON GUID 和数值，追加 ItemPotion、ItemSword 枚举。
- 回读确认两个源文件各自对应同名 JSON，当前场景状态保持不变；更新教程。未运行测试或进入 Play Mode。

## 0.23.1 — 每份 Excel 对应一份 JSON（2026-11-02）

- 导出单位改为 Excel 文件，使用文件名生成同名 JSON；每个文件保留一张数据工作表，名称不限，以下划线开头的说明表忽略。同名源文件会在写入前报错，空数据表也会输出空 JSON。
- 将现有示例重命名为 Enemies.xlsx，保留 GUID、数值和目录引用；重新导出 Enemies.json，沿用已移动的 JSON 目录并保留引用和枚举编号。
- 更新 Inspector 提示、教程及相关测试源码。仅正常导入和回读资产，不主动编译、运行测试或进入 Play Mode。

## 0.23.0 — 参数直接由 Excel 导出 JSON（2026-11-02）

- 删除 ConfigData、ConfigRow 及配置类继承要求。任意 Excel 工作表直接成为配置表，列名就是参数名，数值、文本、布尔保留单元格类型；不再查找业务类或按字段反射导出。
- 使用 `Configs.Get<int>(ConfigId.EnemyBasic, "health")` 按枚举和参数名读取，整表解析并缓存，转场保留；项目显式登记现有 Unity Newtonsoft JSON 包作为运行时依赖。
- 现有两行敌人示例启用为 Enemies 工作表，实际导出 Enemies.json，并自动生成枚举和目录映射。教程和测试源码同步更新，旧配置数据类及测试夹具通过 Unity 删除。
- 正常导入、导出示例并回读 JSON 和资产引用；不主动编译、运行测试或进入 Play Mode。

## 0.22.1 — 数值配置改用 JSON 表（2026-11-02）

- ConfigData 改成普通可序列化类，每种配置类从 Excel 导出一份 JSON，数据按多行存储，保留已有 ConfigId 编号；不再创建每行 SO。
- ConfigCatalog SO 直接引用 TextAsset JSON，沿用本地化的资产引用方式；移除配置模块的 Addressables、ResourceScope 和资源模块依赖。首次 Get<T> 解析并缓存整张表，保持原读取 API，运行时不按类型名反射创建数据。
- 导出保留 JSON GUID，全部源表通过解析后再更新输出；文件写入失败恢复 JSON、枚举和目录映射。目录 Inspector、教程及测试源码同步调整，删除旧 SO 数据 Inspector。
- 正常导入并回读目录与启动引用，不主动编译、运行测试或进入 Play Mode。

## 0.22.0 — Excel 通用数值配置（2026-11-02）

- 新增独立 Configuration 模块：ConfigData 子类定义固定数值，ConfigId → ConfigCatalog → Addressables 配置 SO；GameApplication.Configs.Get<T> 同步读取启动时加载的配置，转场保留，关闭归还资源。
- Excel 工作表名对应配置类，表头为 Id、Context 和序列化字段名；导入全部源表，先解析再提交，自动追加枚举、更新原 SO 和资源登记。重复导入保留编号与 GUID，删除行移除映射但保留旧枚举和文件。
- 增加 ConfigCatalog Inspector 的 Excel 导入和打开入口，复用已有资源目录的映射编辑、枚举增删与状态恢复；生成 SO 只读显示。支持 int、long、float、double、bool、string、已有枚举名称，错误数据报告表格位置。
- 本地化与数值配置共用 xlsx 读取器；本地化源表和译文不变。配套 Excel 示例模板、简短 CONFIG_GUIDE 和导入边界测试源码，初始配置目录为空，不引入具体玩法。
- 通过 Unity 正常导入、创建配置目录并绑定启动预制体，回读资产与场景状态；不主动编译、运行测试或进入 Play Mode。

## 0.21.2 — UI 名称对应显示层级（2026-11-02）

- 业务脚本、预制体和 UIId 统一同名：MainMenuPanel、GameplayPanel、SettingsWindow、LanguageWindow、TipPopup、ConfirmationPopup，后缀对应 Panel、Window、Popup 层。
- 通过 Unity AssetDatabase 移动资产，保留脚本与预制体 GUID、枚举编号 4～9、Catalog 映射和 Addressables 引用；同步调用、测试源码和简短教程。框架公共基类 UIPanel 保持原名。
- 仅正常导入并回读资产引用，不主动编译、运行测试或进入 Play Mode。

## 0.21.1 — 修复提示测试的程序集引用（2026-11-02）

- 为 EditMode 测试补齐 ShellGF.Localization 和 Unity.TextMeshPro 引用，修复 PromptModuleTests 的 CS0234、CS0246 编译错误。
- 修正临时预览工具的清理顺序：解绑相机并恢复渲染目标后，再释放 RenderTexture。
- 正常导入后测试程序集已生成，当前 Console 无错误、无警告；未运行测试或进入 Play Mode。

## 0.21.0 — Popup 短提示与确认队列（2026-11-02）

- 新增游戏层 PromptModule、TipPanel 和 ConfirmationPanel，直接复用 UIId、UICatalog 与现有 Popup 层；短提示和确认框分别 FIFO 排队，确认结果可 await，普通按钮也可直接传普通方法回调。
- 创建可编辑 Tip、Confirmation 预制体并登记 Addressables。短提示按实时秒数自动结束、不拦截输入；确认框遮挡下层界面、保持按钮内导航和关闭后焦点恢复，显示顺序高于短提示、低于转场黑幕。
- 原生 Button 继续通过 GameUIBase 等待统一按钮动画与点击音效；确认框关闭完成后才交付结果，后续队列延后调度，让业务先处理结果。入场中排队的关闭也会等待完成，强制释放不会触发旧确定回调。
- 场景切换开始、UI 批量关闭/释放和模块关闭清空两条队列，未完成确认返回 false；加载中的视图由现有 ResourceScope 取消，不增加外部 Token 或通用异常捕获。
- 退出游戏、返回菜单接入确认，设置与语言保存成功显示短提示；新增七条中英日韩文案，同步 Excel 与 JSON，提示显示中也可随语言刷新。
- 新增 FIFO、批量取消、清理后新请求、短提示独立计时、加载晚到及入口销毁清理的测试源码；按项目约定未运行测试或 Play Mode。通过 Unity 创建、回读并渲染预制体预览，场景保持原状态，补充简短 PROMPT_GUIDE。

## 0.20.0 — 当前数据直接使用 SO，独立保存初始模板（2026-11-02）

- GameSaveData.asset 与 PlayerData.asset 直接作为当前游戏数据，启动入口改为引用当前总 SO；Defaults 单独引用初始模板总 SO，模板的数据子 SO 与当前数据完全分离。
- 初始化和新游戏将模板值写入当前 SO，读档原地更新同一组对象，关闭不销毁资产；移除当前数据复制、实例替换和 Inspector 映射代理。
- 编辑器明确保存或成功读档后，通过 AssetDatabase 保存当前 SO 资产，停止运行和重启编辑器后可查看已提交的数据。Player 继续通过唯一加密文件持久化进度。
- 新增 Defaults/GameSaveDefaults.asset 和 PlayerDefaults.asset；保留现有当前资产 GUID、加密密钥与存档文件格式，重新绑定入口预制体。总 Inspector 区分当前数据与初始模板，数据 Inspector 只读显示所选 SO 本身并实时刷新。
- 读取仅用临时数据容器完成全部解析后更新当前值，避免损坏数据部分应用；沿用格式、版本、加密、备份与原文件保护，不增加业务数值验证。
- 更新现有测试的引用稳定、初始值恢复和模板隔离断言及中文说明；仅正常导入和回读资产，不主动运行测试、Play Mode、编译验证或 Player 打包。

## 0.19.3 — 直接查看当前玩家状态（2026-11-02）

- SaveDataInspector 在运行中将选中的默认数据资产对应到当前存档的同名数据子 SO，直接选中 PlayerData.asset 即可只读查看当前玩家属性，自动刷新；读档和新游戏后继续显示新实例，无需寻找副本。
- 未运行明确标注默认数据，等待初始化或未登记的数据只显示状态提示，避免把默认值当作玩家当前进度。匹配沿用总 SO 字段，支持多个数据资产与后续新增模块。
- 总存档 Inspector 提示点击数据引用查看当前状态，不恢复内嵌玩家面板；同步中文说明。仅导入和回读编辑器类型，未主动进行 Play Mode、测试或 Player 验证。

## 0.19.2 — 数据 SO 只读与移除业务数值验证（2026-11-02）

- 新增统一 SaveDataInspector：PlayerData 及后续数据子 SO 的默认资产和运行时副本在 Inspector 中只读，数据由游戏代码维护；总存档的 SO 引用继续允许在编辑模式配置，不恢复内嵌玩家面板。
- 移除 SaveData、SaveRoot 和 PlayerData 的 ValidateData，以及 Min 输入限制；保存和读取不再限制等级、生命、攻击力或金币范围，移除初始化和新建数据时的重复验证。
- 保留存档格式、版本、SO 结构和加密认证检查，以及原有安全写入与备份恢复。调整已有属性测试为原样往返，更新中文说明；不主动执行测试、Play Mode 或编译验证。

## 0.19.1 — 单份存档与简化 Inspector（2026-11-02）

- 移除槽位状态、编号参数及编号文件路径，固定保存到 ShellGF/Saves/save.sav；Save、Load、NewGame 和 RestoreSaveBackup 均使用无参数入口。
- 总存档 Inspector 移除 Player 等数据子 SO 的内嵌属性展示及编辑器缓存，只保留引用配置和整份存档操作；删除编号输入和当前编号显示。
- 保留整套运行时 SO 隔离、加密认证、安全写入与一份历史备份。旧编号文件不自动读取、迁移或删除。
- 同步使用说明与现有测试调用，仅检查源码；未主动进行编译、测试、Play Mode 或打包。

## 0.19.0 — SO 组合存档、加密认证与备份（2026-11-02）

- 新增独立 ShellGF.Saving：SaveRoot 总 SO 引用 SaveData 子 SO，初始化逐个复制，统一序列化、保存与读取；游戏层新增 GameSaveData 和 PlayerData，玩家属性直接存于运行时 SO。
- GameApplication 在设置后注册存档模块，提供整份 Save、Load、NewGame 和 RestoreSaveBackup 入口。显式保存当前槽位，空槽返回 false，读取失败保留当前数据；启动、切场景与退出均不自动保存进度。
- 数据子 SO 分别序列化后组合，避免持久化 Unity InstanceID；同版本新增数据沿用默认值，版本不一致明确报告，业务属性在提交前统一验证。
- 使用 AES-256-CBC、随机 IV 和独立密钥的 HMAC-SHA256，文件先认证后解密。64 字节密钥在编辑器用加密随机数生成并保留在默认总 SO 隐藏字段，客户端保护用于提高修改门槛，不保证防作弊。
- 同目录临时文件刷新后替换正式文件，上一份有效文件轮换为 .bak；损坏或版本不兼容文件拒绝覆盖。显式恢复备份保留原正式文件副本，不把坏文件轮换进备份。
- 总存档 Inspector 内嵌数据子 SO，提供运行时查看、整档保存/读取、新建与备份恢复操作。新增默认资产并绑定启动预制体，补充中文 SAVE_GUIDE；远程更新明确不纳入框架范围。
- 新增整档、隔离、篡改、截断、版本、文件锁和备份恢复的 EditMode 用例，按项目约定未主动执行测试、项目编译验证、Play Mode 或 Player 打包。资产操作使用 Unity 正常脚本导入，不额外发起 recompile。

## 0.18.6 — Excel 资产引用与删除语言 None（2026-11-02）

- 语言配置与新增语言统一“语言标识、显示名称、地区代码”字段名称和输入框缩进；资源字段使用中文标签，配置通过折叠项展示，增删继续使用专用入口。补充地区代码的格式化用途说明。
- 待删除语言添加 None，Inspector 打开时默认未选中，删除按钮禁用；明确选择后才能删除，成功后回到 None，语言枚举原编号保持不变。
- 源 Excel 路径字符串改为 UNITY_EDITOR 条件下的 DefaultAsset 引用，可拖拽和点击定位，内部用 AssetDatabase.GetAssetPath 转换为文件路径；新增语言流程自动导入并绑定源表，现有四份引用通过 Unity API 迁移。
- 源表继续保存在 Editor 目录，不登记为运行时资源，Player 不包含编辑器源引用字段，只使用 JSON。更新中文使用说明，核对源引用与资源登记；未主动运行项目编译验证、测试、Play Mode 或 Player 打包。

## 0.18.5 — Inspector 批量增删本地化 Key（2026-11-02）

- 本地化 SO Inspector 新增 Key、说明及按语言配置生成的译文输入框，中文必填，其他语言可留空；一次追加所有已配置语言的 Excel 并自动导出 JSON，不覆盖已有 Key。
- 新增或删除语言配置时，新增 Key 区域的语言输入框自动同步。源表由新增语言流程自动关联，去掉重复的“选择 Excel”按钮；移动文件后可直接编辑源路径，保留“打开 Excel”。
- 删除 Key 直接填写完整字符串，不使用筛选、下拉选择或列表缓存；从各语言源表移除对应行并重新导出，界面和代码引用由使用者调整。支持删除最后一项和重新新增，保留空白格式行。
- Excel 编辑沿用原单元格样式、边框、表头顺序及冻结设置，新增行按内容设置行高，增删后更新行号与表格筛选范围。全部源表先在内存准备，文件保存或 JSON 导出失败时恢复已写入源表。
- 同步中文使用说明，检查源码与现有资源引用；未写入示例文案，未主动运行项目编译验证、测试或 Play Mode。

## 0.18.4 — 本地化文本统一字符串 Key（2026-11-02）

- 移除数字文本 Id、TextId 枚举及其生成逻辑，Get / Format 和运行时字典统一使用大小写敏感的字符串 Key，支持点号等分层命名。
- 四种语言 Excel 改为 Key、Context、Text 三列，保留全部译文、样式与横竖边框，冻结 Key 列，移除旧数字编号输入限制；JSON 只包含 key / text。
- 迁移四个 UI 预制体的 26 处 LocalizedText 绑定，设置和语言窗口的动态状态也改为字符串 Key。Inspector 直接填写 Key，新增文本只导出数据，不再修改或编译文本枚举。
- 语言种类仍由 SO 配置与 Language 枚举维护，增删和恢复入口继续使用。更新中文使用说明及对话取词示例，核对数据与引用，未主动运行项目编译验证、测试或 Play Mode。

## 0.18.3 — 简化本地化 Inspector 与语言删除恢复（2026-11-02）

- 移除 SO Inspector 中的译文列表、搜索及预览缓存，保留 JSON 引用，点击对应文本资源查看内容。
- 新增明确的“删除语言配置”入口，移除 SO 映射和玩家选项，保留基础中文、历史枚举编号及 Excel / JSON 文件。新增入口同时支持恢复：复用原编号和已有默认路径源表，不清空译文。
- 说明 Key 与稳定数字 Id 的关系，以及对话句子、角色名称和选项如何使用本地化；不新增游戏类型相关的对话模块。
- 检查源码与现有配置引用，未主动运行项目编译验证、测试或 Play Mode。

## 0.18.2 — 紧凑表格与可扩展语言（2026-11-02）

- 四份 Excel 收紧行高、列宽和字号，数据单元格增加全部横竖边框，保留 32 条文案、自动换行、筛选、冻结及编号输入限制。
- LocalizationCatalog Inspector 支持填写枚举名称、语言名称和地区代码，一次新增 Language 枚举、SO 配置及空译文 Excel 模板；模板保留中文编号、说明和样式，已有文件不覆盖，操作后恢复编辑器状态。
- 语言名称及格式化地区代码移到 SO，LocalizationModule 不再按四种语言写死。LanguagePanel 改为从 SO 自动生成下拉选项，原生返回按钮、保存和窗口栈保持现有流程；下拉样式保存在 Language.prefab。
- 更新文案编辑、UI 绑定、格式化、切换保存、新增与删除语言的中文使用说明。核对表格、导出数据和预制体引用，未主动运行项目编译验证、测试或 Play Mode。

## 0.18.1 — 按语言拆分 Excel 与 JSON（2026-11-02）

- 中英日韩分别使用独立 Excel，源表迁入 Assets/ShellGF/Localization/Editor/Excel；保留已有 32 条文本、稳定编号及全部译文，公共 Id / Key 由中文表维护。
- Excel 导出为四份可读 JSON；LocalizationCatalog 只保存语言与 JSON 引用。运行时 JsonUtility 解析成 Dictionary<TextId, string>，保留当前语言和中文备用字典，现有 Get / Format 与 UI 调用不变。
- SO Inspector 新增按语言切换、搜索和只读译文预览；JSON 也可通过 Unity TextAsset 直接预览。导出检查跨语言对应关系、重复编号和参数，继续恢复选择、展开状态，不新增运行时异常捕获或 CancellationToken。
- 核对拆分表格、迁移前后内容、生成数据与引用，未主动运行项目编译验证、测试或 Play Mode。

## 0.18.0 — Excel 四语本地化与 Window 导航栈（2026-11-02）

- 新增 LocalizationModule、Excel 导入目录与稳定 TextId，项目根目录的 Localization.xlsx 保存 32 条中英日韩文案和翻译场景；运行时只查询导入 SO，不读取 Excel 或引入外部表格运行库。缺译显示基础中文，新增行生成枚举，历史编号不复用。
- 本地化 SO Inspector 提供选择、打开、导入 Excel；导入前检查 ID、Key、基础中文和占位符，支持共享字符串、换行与日文注音分离，操作后恢复选中和展开状态。资源映射的 Addressables 只读预览同时识别文件夹登记。
- Language 加入用户设置，旧文件缺字段沿用默认语言。菜单、游戏页、设置页绑定 LocalizedText，动态状态使用文本枚举；新增可编辑 Language.prefab 并登记 UIId.Language，复用四语字体、普通 Button 和统一反馈。
- Window 自动维护导航栈，子窗口显示时收起父窗口，栈顶关闭后恢复上一层；关闭父窗口取消未交付子窗口，批量关闭清空历史，旧等待不会恢复到新导航中。不新增 CancellationToken；新增运行时 catch 仅处理玩家返回保存语言时的文件写入失败。
- 完成 Excel 内容与版式、导入数据、资产引用和源码检查，保留现有场景及选中状态；未主动运行项目编译验证、测试或 Play Mode。

## 0.17.0 — 通用预制体对象池（2026-11-01）

- 新增独立 ObjectPoolModule，通过 PoolId → PoolCatalog 预制体引用 → key 加载，每个池持有一份资源句柄；支持异步按需取出、预加载、同步取出、归还、指定池清理与跨场景清理。闲置上限不限制活动对象数，不引入 Entity、全局 Update 或必挂组件。
- PoolCatalog Inspector 沿用资源目录的枚举增删、引用编辑、刷新与选中恢复；配置预热数、闲置上限和 Lifetime。新增映射重置资源、数量与保留期限，默认预热 0、闲置上限 16、随场景释放。可选 IPoolable 提供取出、归还通知。
- 新建可编辑 PoolRoot.prefab 与空 PoolCatalog.asset，并绑定到 GameBootstrap 预制体；PoolRoot 仅保留未激活的 Idle 子节点，运行时全部实例从预制体创建，不增加演示物体。
- 转场先回收常驻池在用对象，再销毁随场景池；等待旧加载和克隆销毁后才释放预制体句柄。场景轮次隔离晚到的取出请求，清池、退出或父物体销毁后不补出旧对象；无新增 CancellationToken 或通用 catch。
- 同步中文使用与目录说明，检查源码、资产与入口引用，保留现有场景和选中状态；未主动运行项目编译验证、测试或 Play Mode。

## 0.16.9 — 补齐跨场景资源清理（2026-11-01）

- 新增 ResourceLifetime，在 AudioCatalog / UICatalog 每条映射的 Inspector 中选择随场景释放或常驻。按钮音效与设置窗口默认常驻，其余已有条目随场景释放；原有 ID、资源引用、层级和预加载设置保留。新增映射默认随场景释放，不复制上一行的常驻设置。
- UIModule 增加 ReleaseSceneResources，复用已有释放流程清理随场景界面与隐藏缓存；普通 Close 仍只隐藏。AudioModule 增加共享的 ReleaseSceneResourcesAsync，停止播放并等待已提交加载，再归还随场景缓存，保留常驻音频和音源池；清理期间阻止新播放，关闭时等待清理收尾。
- GameApplication 在黑幕实际显示后关闭 UI、清理随场景 UI 和音频，再加载目标并准备新 UI 与音乐。SceneModule 的旧资源集合延后到原生切换收尾时释放；模块之间仍由游戏入口协调，不增加 CancellationToken 或通用异常捕获。
- 两份目录 SO 使用 Unity 资产 API 保存并回读；检查源码、映射、组件引用和编辑器状态，未主动运行项目编译验证、测试或 Play Mode。

## 0.16.8 — 精简 UI 重复状态与流程（2026-11-01）

- 删除 UIPanel 的 confirming 字段和只用于清空它的失效辅助方法，直接以显示轮次隔离旧点击；按钮反馈期间继续使用 CanvasGroup 阻止重复点击，原生业务监听与等待动画、音效的顺序不变。
- 首次加载和缓存重开共用 ShowPanel，初始化与场景变化共用 RefreshEventSystem；异步输入刷新使用已有的默认异常报告，删除重复日志委托。
- 删除重复的姿态检查、初次显示前无用途的姿态捕获、关闭前重复判断、动画临时变量及 RequireComponent 已约束的组件校验。PanelState、ButtonFeedback、缓存、资源取消、动画中断和超时处理保留。
- 同步 UI 使用说明；仅进行源码与引用检查，未主动执行项目编译验证、测试或 Play Mode，未修改预制体或场景。

## 0.16.7 — 区分 UI 基类与具体界面名称（2026-11-01）

- GameUIPanel 重命名为 GameUIBase，明确它只作为游戏界面的共用基类；GamePanel 改为 GameplayPanel，MenuPanel 改为 MainMenuPanel。核心 UIPanel 与 SettingsPanel 保留原名。
- 同步类名、脚本文件名、三个业务面板的继承引用及当前使用文档；保留原脚本 GUID、预制体组件和按钮监听写法。
- 完成源码引用与 Unity 资产回读检查，未主动执行项目编译验证、测试或 Play Mode。

## 0.16.6 — 固定按钮表现与业务监听分离（2026-11-01）

- 按钮动画、音效和确认入口在面板 Bind 时一次性初始化，按按钮实例缓存；关闭和重开不再清空记录、创建新 UnityEvent 或重复绑定固定反馈，只为新生成按钮补初始化，清理已销毁按钮的记录。
- OnOpened / OnClosed 仍只注册、解除业务监听。框架在通知期间将增删作用于业务事件，结束后继续使用同一固定确认入口；普通 Button、监听代码和一行 void 业务回调不变。
- 保留用户确认的顺序：动画、音效均结束后才调用业务。显示轮次隔离旧点击，关闭、释放和重开不会让旧完成结果执行业务或解除新交互锁；不新增 CancellationToken 或通用异常捕获。
- 本次只修改源码与说明，未改场景、预制体或组件，未主动执行项目编译验证、测试或 Play Mode。

## 0.16.5 — 按钮反馈顺序由框架内部保证（2026-11-01）

- 将按钮事件接管、还原、确认等待及旧反馈隔离归入 UIPanel 的固定内部流程：OnOpened 完成后接管，OnClosed 和强制释放业务通知之前还原。业务无需调用 base.OnOpened / base.OnClosed，也不增加额外生命周期方法。
- Menu、Game、Settings 恢复只注册、解除原生监听和调用普通 void 业务方法；不替换 Button，不增加组件，不要求使用者记住调用顺序。
- UIPanel 默认反馈只播放统一按钮动画，GameUIPanel 仅覆盖反馈方法并行加入音效；核心仍不依赖音频。现有取消处理移动到核心确认流程，没有新增 catch 或 CancellationToken。
- 本次仅检查并修改源码与说明，未修改场景、预制体或组件，未主动执行项目编译验证、测试或 Play Mode。

## 0.16.4 — 复用原有面板生命周期（2026-11-01）

- 移除 UIPanel 的 OnAfterOpened、OnBeforeClosed 扩展点，按钮确认直接复用 GameUIPanel 的 OnOpened / OnClosed。
- 三个业务面板在 AddListener 后最后调用 base.OnOpened()；在 RemoveListener 前最先调用 base.OnClosed()。原生 Button、普通 void 业务方法、统一动画音效及旧反馈隔离继续保持。
- 本次仅修改源码与说明，未改场景、预制体或组件，未主动执行项目编译验证、测试或 Play Mode。

## 0.16.3 — 保留原生 Button 与原有监听写法（2026-11-01）

- 五个业务按钮恢复 UnityEngine.UI.Button，并删除 GameButton 脚本；保留组件 local file ID、面板引用、目标图形、颜色、导航和事件配置，不修改 Unity 类或 PackageCache。
- GameUIPanel 在业务 OnOpened 之后临时接管所属按钮的原始事件，等待统一动画和音效后再调用原监听；在 OnClosed 前及强制 Release 时还原事件。因此业务 AddListener / RemoveListener 与普通 void 回调保持原写法，不增加按钮脚本、参数或确认调用。
- UIPanel 增加绑定完成后与业务解绑前的两个生命周期扩展点，核心不依赖音频。旧反馈在关闭、重开后不会触发旧监听或解除新交互锁；监听仍按 OnOpened / OnClosed 成对管理，显示期间动态新增路由监听不纳入已收集的确认流程。
- 已通过 Unity 资产接口恢复并回读三个预制体，原按钮数据一致、无丢失脚本；当前场景未变脏，保留原预制体舞台与按钮选中状态。未主动运行项目编译验证、测试或 Play Mode。

## 0.16.2 — 原生按钮监听与普通业务入口（2026-11-01）

- 删除 BindButton、UnbindButtons、业务确认委托和临时 Confirmation 用法，面板恢复使用原生 onClick.AddListener / RemoveListener，直接绑定普通 void 方法。
- 新增继承 Unity Button 的 GameButton，以同一个组件替换现有五个 Button。鼠标点击和 Submit 先等待统一动画、音效，完成后触发原生 onClick；业务回调只保留实际操作，不写 async、await、Forget 或确认参数。
- GameApplication 提供 SwitchScene、Quit，UIModule 提供 Open 等 void 入口，内部接管异步任务及错误；需要等待的代码继续使用 Async API。退出流程归入口管理，反馈期间锁定面板，场景切换期间仍锁定全局 UI。显示 SO 配置保持不变。
- 通过 Unity 序列化接口切换按钮脚本并保存，原组件 local file ID、目标图形、颜色、导航、交互设置和事件配置回读一致，原面板引用保留，没有丢失脚本。场景未变脏且选中状态保留；未主动执行项目编译验证、测试或 Play Mode。

## 0.16.1 — 显示配置集中化与按钮绑定简化（2026-11-01）

- 新增 DisplayCatalog SO，以 DisplayResolution 映射宽高。ApplyDisplaySettings 直接读取 Size，设置下拉框从同一配置生成名称、选项和索引，不再依赖枚举值等于下拉框位置。原有枚举编号和设置文件不变。
- GameUIPanel 新增 BindButton，支持同步业务方法和返回 UniTask 的方法；OnOpened 绑定、OnClosed 用 UnbindButtons 统一解除。ConfirmAsync 改为基类私有实现，菜单、游戏和设置按钮不再重复传入按钮与 game 委托，也无需各自 Forget 和记录异常。
- 保留按钮动画与音效并行等待、业务完成前锁定交互、提前关闭后跳过业务，以及主动停止时的取消处理。没有新增通用 catch、CancellationToken 或按钮组件；窗口返回栈和提示队列继续留待本地化阶段处理。
- 已创建默认 DisplayCatalog 并绑定 GameBootstrap 预制体，回读两档分辨率、七项配置引用以及三个 UI 预制体，引用保留且无丢失脚本。当前场景未变脏、原选中对象保留；仅检查源码及必要资产，未主动运行项目编译验证、测试或 Play Mode。

## 0.16.0 — Panel、Window、Popup 三层 UI（2026-10-31）

- UILayer.Normal 改名 Panel，表示当前场景持续显示的 HUD、小地图等面板；新增 Window 用于设置、背包等功能窗口；Popup 用于 Tip 和轻量提示。Panel 保留编号 0、Popup 保留编号 1，Window 为 2，原有序列化编号不变。
- UIRoot 的 Normal 容器迁为 Panel，新增 Window，并按 Panel → Window → Popup 排列；UIModule 按枚举选择对应容器，同层置顶与开关缓存接口保持原流程。
- Menu、Game 保持 Panel，Settings 迁到 Window。新目录映射默认使用 Panel，原 normalLayer 引用通过 Unity 字段迁移保留；统一动画模板、黑幕和预览对象继续复用。
- 调整现有层级测试源码覆盖三个分类和节点顺序；不新增通用异常处理或 CancellationToken，未主动执行项目编译验证、测试或 Play Mode。
- 已通过 Unity 资产接口保存并回读 UIRoot 和 UICatalog：三个层级节点顺序正确，Menu/Game 为 Panel、Settings 为 Window，动画预览引用保留；当前场景未变脏，UICatalog 选中状态保留。

## 0.15.5 — MenuScene 按枚举播放场景音乐（2026-10-31）

- 首次启动进入 MenuScene 和从游戏返回 MenuScene 时，统一使用 AudioId.MenuMusic；GameScene 继续使用 AudioId.GameMusic。UI 与音乐合并在 PrepareSceneAsync 中准备，淡入前完成。
- 复用 AudioCatalog 的现有映射与缺失跳过逻辑，未登记或引用为空时不播放，不阻塞场景流程；菜单音乐首次按需加载，之后复用缓存。打开设置面板不重播 BGM，场景切换仍先停止旧音乐。
- 不新增 Inspector 音乐字段、异常捕获或 CancellationToken，不修改场景及预制体。仅检查源码，未主动执行项目编译验证、测试或 Play Mode。

## 0.15.4 — 动画组件随预览对象放置（2026-10-31）

- 将打开、关闭 DOTween Animation 移到 PanelPreview，按钮组件移到 ButtonPreview，并以各自物体为原生预览目标；UIRoot 只保存统一引用和参数。
- 运行时继续从这些组件读取模板并生成实际目标的独立 Tween，预览节点仍自动隐藏。仅调整预制体与说明，不修改运行时脚本。
- 已通过 Unity 资产接口保存并回读，三份引用、动画参数和关闭自动播放的配置保留；场景未变脏，原选中对象保留。未运行测试或 Play Mode。

## 0.15.3 — UIRoot 统一管理 UI 动画（2026-10-31）

- 打开、关闭和按钮动画模板及 Opening Alpha、Animation Timeout 集中到 UIRoot；UIModule 绑定根配置，UIPanel 不再保存每面板动画字段。移除三个面板上的重复按钮 DOTween 组件和已无用途的 UIPanelInspector。
- UIRoot 配置 0.22 秒淡入、0.18 秒淡出，以及沿用的 1.12 倍、两次 Yoyo 按钮气泡。三个模板都按引用启用，空引用跳过；场景 Fade 保持独立。
- UITweenPlayback 临时替换实际目标并恢复模板字段，创建前分离模板已有 Tween，每次播放由当前面板或按钮独立持有，避免共用模板互相打断。不新增通用异常捕获或取消令牌。
- UIRoot 预制体新增 AnimationPreview，提供面板、按钮及原生 DOTween 预览目标；运行时自动隐藏。调整现有动画测试源码，并补充两个面板共用模板的独立播放用例，未运行测试或 Play Mode。
- 已回读 UIRoot 及三个面板：模板均位于根节点且指向本预制体的预览对象，自动播放关闭；旧面板字段及重复组件移除，按钮引用和黑幕保留，无丢失脚本。当前预制体舞台和场景未变脏，已恢复原选中根物体。未主动执行项目编译验证。

## 0.15.2 — 游戏音乐直接使用枚举（2026-10-31）

- 删除 GameApplication 的 Game Music 字段，游戏场景直接调用 Audio.PlayMusicAsync(AudioId.GameMusic)，资源只在 AudioCatalog 映射。
- 音频目录通过 TryGetKey 匹配枚举；None、缺少映射或音频引用为空时直接跳过预加载和播放，不产生加载请求，也不阻塞确认或淡入。有效 key 的实际加载错误仍交给调用方，不增加 catch 或 CancellationToken。
- AudioRoot 继续管理音源及对象池，不新增重复的音乐选择配置。菜单保持无 BGM，转场仍先停止旧音乐。
- 已通过 Unity 资产接口清理启动预制体的旧字段并回读，六项模块资源引用保留，当前场景未变脏且选中对象保持不变。仅检查源码及必要资产，未主动运行项目编译验证、测试或 Play Mode。

## 0.15.1 — 全局统一按钮点击音效（2026-10-31）

- 删除 GameUIPanel 的 Button Sound 字段及旧 Click Sound 迁移标记，三个面板不再分别选择点击音效。
- AudioModule.PlayButtonSoundAsync 统一复用 AudioId.ButtonClick 和 AudioCatalog 的现有映射；更换音频只改这一条映射，AudioRoot 不再额外增加配置。
- 保留按钮动画与本次音效并行等待、完成后执行业务、禁用音效和主动停止的现有行为，不增加异常处理、CancellationToken 或按钮组件。
- 通过 Unity 资产接口重存并回读三个面板预制体，确认旧音效字段已移除、按钮数量及动画引用保留；当前场景未变脏，选中对象保持不变。未主动运行项目编译验证、测试或 Play Mode。

## 0.15.0 — 异常与取消仅保留实际交互用途（2026-10-31）

- 删除框架启动自动回退、模块关闭逐项 catch 与异常聚合、场景事件隔离、UI 通用回调捕获/恢复，以及音频加载手动转发异常和关闭时吞异常等分支。共享异步请求改用已有 UniTask 的 AsyncLazy，错误自然交给原调用方，不留下永远无法完成的手动结果源；移除不再维护的 Faulted 状态。
- 运行时只保留四处 catch：GameUIPanel 处理按钮反馈被主动停止或界面销毁导致的取消；设置读取处理文件被修改/锁定/无权限；设置临时文件清理处理文件占用；SettingsPanel 返回保存只捕获 IO 和权限错误。编辑器目录面板的用户输入、枚举增删、保存与原子文件写入处理保留。
- CancellationToken 仍仅存在于 ResourceScope 与 ResourceModule：玩家关闭或释放界面时取消尚未交付的加载，并归还晚到结果。启动、音频、场景及 UI 公共 API 不新增取消令牌；退出时等待已提交的正常操作结束。
- 保留资源所有权、请求计数、模板目标恢复、关闭界面后的状态复位及转场输入恢复所需的 try/finally。这些不捕获异常；首次加载尚未交付时仍归还资源，已缓存界面的代码回调错误不再自动销毁界面。
- 调整现有测试源码以匹配原错误传递与显式关闭的行为；只检查源码，未主动编译、运行测试或进入 Play Mode，未修改场景、预制体或第三方插件。

## 0.14.2 — 游戏面板统一音效与确认流程（2026-10-31）

- 新增游戏层抽象基类 GameUIPanel，三个业务面板统一继承；共用 Button Sound 音效枚举、当前面板交互锁、动画/音效并行等待与确认后动作。业务回调只调用 ConfirmAsync(按钮, 动作)，不再逐次传音效配置。
- 将三个重复 clickSound 字段合并为基类的 Button Sound，通过 FormerlySerializedAs 保留已有预制体的音频选择；AudioId.None 直接跳过音效。音频文件仍由 AudioCatalog SO 引用并转换为 key，AudioRoot 仍只管理音源及对象池。
- 原 ButtonConfirmation 逻辑迁入基类后删除辅助文件，物体只挂原有 MenuPanel / GamePanel / SettingsPanel，不增加组件；核心 UIPanel 不引入音频依赖。按钮共用动画、确认后转场、设置保存与退出顺序保持原行为。
- 已检查源码与必要资产引用，核对继承关系、原音效枚举和共用动画引用；未运行测试或 Play Mode。

## 0.14.1 — 面板共用按钮动画并按引用启用（2026-10-31）

- UIPanel 的 UI 动画区域新增 Button Animation，与 Opening Animation、Closing Animation 统一配置；删除 useAnimations 总开关，引用为空就跳过对应动画，业务事件和音效继续执行。
- Menu、Game、Settings 每个面板根物体各保留一个 DOTween 按钮动画模板，删除五个按钮上的重复动画组件，以及 Start / Settings / Quit / Return Animation 单独引用。共用模板保留 Scale TO 1.12、每段 0.125 秒、Loops 2、Yoyo 等原有参数。
- ButtonConfirmation 传入当前按钮，UIPanel 复用 UITweenPlayback 临时替换模板目标并创建 Tween，随后恢复 Inspector 配置；本次 Tween 作用到当前按钮，不克隆物体或组件。保留动画和音效并行等待、当前面板交互锁及确认后转场。
- 调整现有测试源码，去掉总开关用例和重复参数，将空引用、业务事件与缓存断言合并；仅检查源码与原生资产引用，未运行测试或 Play Mode。保留当前预制体模式和选中对象。

## 0.14.0 — 合并黑幕并移除过渡场景与音乐目录（2026-10-31）

- UIRoot.prefab 新增最上层 Fade 节点，使用 CanvasGroup 与两个原生 DOTween Animation 配置淡出 0.25 秒、淡入 0.3 秒；UIRoot 直接引用并复用 UITweenPlayback 等待完成，不再使用独立 SceneFade 预制体或 SceneFadeView 脚本。
- GameApplication.Awake 提前调用 UI.CreateRoot，默认黑幕覆盖资源和音频初始化；UI 初始化复用根节点。转场等待按钮反馈后淡出、关闭旧 UI，直接加载目标，等待目标 UI 与音乐准备好才淡入并恢复输入。
- SceneModule 改为 Single 直接加载目标，保留共享请求、资源集合和状态收尾；删除过渡场景配置、枚举、目录映射、Build Settings 条目、LoadingScene 场景与 SceneLoading 预制体，以及 Inspector 对过渡枚举的额外保护。
- 删除 SceneMusicCatalog SO 和脚本，将原游戏音乐枚举迁到 GameApplication 的 Game Music，默认 GameMusic，None 表示不播放；菜单保持无 BGM，具体音频资源仍由 AudioCatalog 映射，入口按需异步加载。
- 已通过 Unity 原生 API 保存、回读相关预制体、两个场景映射与构建配置；保留当前场景及选择，不保存用户场景。未运行测试、Play Mode 或 Player 构建。

## 0.13.2 — 按钮只保留 DOTween 动画组件（2026-10-31）

- 删除 UIButtonAnimation 及其 Inspector；现有按钮只使用 DOTween Animation，不额外挂自定义动画脚本。将五个动画引用迁入已有 MenuPanel 的 Start / Settings / Quit Animation，以及 GamePanel、SettingsPanel 的 Return Animation，保留原有 DOTween 参数。
- ButtonConfirmation 直接接收可选动画组件，引用留空、删除或禁用时跳过动画，仍等待本次点击音效完成后执行业务。保留当前面板交互锁、动画与音效并行等待、确认后转场。
- 将现有共用适配更名为 UITweenPlayback，供面板开关和按钮业务直接复用；不是挂在物体上的组件。保留用户回调、自然完成/中断区分和本次 Tween 清理，无新增取消令牌或取消源。
- 已原生迁移并回读五个引用与按钮组件，保留预制体模式及选择，不保存用户场景；未运行测试或 Play Mode。

## 0.13.1 — 按钮动画改为可选 DOTween 组件（2026-10-31）

- 新增 UIButtonAnimation，和 UIPanel 共用现有 DOTween 适配；Click Animation 拖入组件后自动播放并等待完成，无需手动绑定 OnComplete。关闭 Use Animation、禁用组件、留空引用或不挂按钮动画组件时跳过动画，点击音效和业务继续执行。
- Menu、Game、Settings 的五个动作按钮改为 DOTween Animation 配置的 Scale TO 1.12 倍、每段 0.125 秒、Loops 2、Yoyo、OutQuad。目标值、时长、缓动与原生预览全部由 DOTween 组件管理，删除 UIButtonBubble 及其硬编码缩放逻辑。
- 保留动画与音效并行等待、当前面板锁定和确认后转场流程。复用自动启动接管、有限循环检查、用户回调保留与本次 Tween 清理；无新增取消令牌或取消源。
- 已原生回读五个按钮和当前打开的菜单预制体，动画引用完整、无丢失脚本，保留当前预制体模式及选中对象；未运行测试或 Play Mode。

## 0.13.0 — 按钮确认与黑幕转场（2026-10-31）

- 五个现有动作按钮统一使用气泡缩放与点击音效并行反馈，两者完成才执行开始、设置、返回或退出；确认期间锁定当前面板，删除退出的固定 150ms 延时。UIButtonBubble 参数在按钮预制体 Inspector 调整，替换图片仍有效。
- 新增 Audio.PlaySoundToEndAsync，按本次独立音源的自然结束完成；禁用音效直接跳过，主动停止或模块关闭取消该次等待。保留 PlaySoundAsync 原有“开始播放”语义，不增加取消令牌或取消源。
- GameApplication.SwitchSceneAsync 协调淡出至全黑、原生场景切换、等待目标 UI、播放目标音乐、淡入和输入恢复。新增启动基础设施 SceneFade.prefab，默认全黑，从 Awake 遮住启动加载；淡出 0.25 秒、淡入 0.3 秒，参数可编辑。
- 保留独立 LoadingScene 的卸载与加载职责，SceneLoading.prefab 只保留黑色摄像机，删除进度条、文字、SceneLoadingView、LoadingSceneController 及场景程序集的 uGUI/TMP 依赖；不再为显示读条和 100% 额外等待帧。
- 菜单音乐映射改为 None，停用 MenuMusic 启动预加载；保留备用音频资源。游戏场景继续映射并预加载 GameMusic。
- 已通过 Unity 原生 API 配置与回读预制体、按钮和 SO；仅做源码检查与资产核对，未运行测试、Play Mode 或 Player 构建。

## 0.12.1 — 修正 720p 分辨率（2026-10-31）

- 将较低分辨率修正为 1280×720，同步枚举名称、Screen.SetResolution 参数、设置预制体选项及文档。保留枚举编号 1，已保存的较低分辨率选择直接对应修正后的选项。
- 场景按钮继续并行播放短点击音效与加载，音源通过持久入口保留，场景切换只停止 BGM；不额外添加等待时长或音频与场景模块依赖。
- 已回读预制体选项并检查 1280×720 静态布局，未运行测试或 Play Mode。

## 0.12.0 — 设置与场景音乐（2026-10-31）

- Settings.prefab 仅保留“返回”动作按钮，保留三项音量，新增禁用 BGM、禁用音效、无边框全屏/窗口切换和 1920×1080、1080×720 分辨率下拉框。设置即时生效，返回时保存；下拉模板、控件和导航均在预制体中配置。
- UserSettings 和设置文件增加音频开关、FullScreen 与 DisplayResolution；旧设置文件保留原音量并为缺失字段采用默认值。单项修改通过不可变快照复制，避免音量修改覆盖其他设置。显示仅在窗口模式/分辨率变化时应用。
- 新增游戏层 SceneMusicCatalog SO 配置 SceneId → AudioId。切换开始停止当前 BGM，LoadingScene 无音乐，目标就绪后播放对应曲目；新增 AudioId.GameMusic 和独立合成循环资源，配置 Addressables 与启动预加载。场景/音频核心模块仍相互独立。
- 音频开关与音量分离，禁用 BGM 通过静音保留播放位置，禁用音效会静音已有音效并跳过新的播放；音源复用时重置静音状态。扩展现有设置保存用例，未主动运行测试或 Play Mode。
- 已原生回读设置面板仅一个返回按钮、全部控件绑定、两项分辨率、场景音乐 SO 和三份音频预加载登记；两档静态渲染未见裁切或重叠，无丢失脚本，保持当前 MenuScene 编辑状态。实际窗口/全屏和音乐切换尚未进入 Player 验证。

## 0.11.1 — 取消信号仅保留资源所有权用途（2026-10-31）

- 去掉 UI.OpenAsync、泛型打开、等待退场后重开与打开流程中的取消参数和重复检查。加载中关闭界面继续通过释放该界面的 ResourceScope 自动取消。
- 去掉 ResourceScope 的外部取消参数、公开 Token、缓存 Token 和关联取消源。仅保留一个内部取消源，释放集合时取消它；底层 ResourceModule 接收并处理该信号。
- 移除 ResourceModule 全局取消源及其关联取消源，初始化直接等待 Addressables，关闭等待已提交请求结束后回收资源。未取消的普通加载不再绑定模块令牌。
- 删除已移除接口对应的外部取消测试用例，保留加载中关闭 UI、释放数据资源集合与晚到资源回收用例，并调整资源模块关闭用例。仅检查源码和调用点，未主动编译、运行测试或进入 Play Mode。

## 0.11.0 — 按实际需要精简取消与音频（2026-10-31）

- 移除 FrameworkHost、模块初始化、GameBootstrap、场景切换和音频 API 的取消参数，删除启动关联取消源、音频逐请求取消源与场景自动恢复/嵌套异常分支。启动中关闭改为等待当前模块完成，再反向清理；UI 与资源集合保留关闭时取消加载和晚到资源归还。
- 精简重复的构造判空、线程断言及音频清理异常聚合。音频按枚举共享加载并缓存到关闭，短音效改用 PlayOneShot，音乐保留 clip/loop/Play；停止或切歌通过请求编号阻止旧加载结果重新播放。启动从预制体提前准备两个音源。
- 新增原创合成循环 MenuMusic.wav、AudioId.MenuMusic 和 SO/Addressables 映射，入口通过序列化枚举启动循环背景音乐，经过 LoadingScene 继续播放。DSP 改为 Best latency / 256，点击音效保持 PCM、Decompress On Load、预加载采样且不后台加载。
- 同步更新现有测试的生命周期接口，去掉已删除的启动取消用例；不主动运行测试或 Play Mode。
- 已回读无参模块初始化、无取消参数的音频接口、单枚举场景切换接口、背景音乐引用与两份音频预加载配置；实际 DSP 为 256，保留系统默认采样率和用户已保存音量。当前场景无修改，未测量运行时听感延迟。

## 0.10.0 — 独立过渡场景（2026-10-31）

- 新增 LoadingScene 和 SceneId.LoadingScene，在 SceneCatalog 中通过 Loading Scene 字段指定；加入 Build Settings，MenuScene 仍为默认启动场景。
- SceneModule 保持 SwitchAsync(目标枚举) 入口，内部 Single 进入过渡场景、Additive 加载目标、激活目标后卸载过渡场景。两段进度统一映射为 0～100%，旧资源释放后的错误会尝试恢复原场景，清理异常不阻止恢复。
- LoadingScene 引用现有 SceneLoading 读条预制体，增加背景摄像机与 LoadingSceneController 进度订阅，表现与加载流程分离。GameApplication 移除常驻读条的引用和实例化，仅协调业务 UI 与输入；音乐不因过渡场景而主动停止。
- 编辑器删除枚举时保护被配置为过渡场景的枚举；读条预制体继续支持在编辑器中修改所有布局与组件。
- 已回读三份场景构建配置、MenuScene 默认启动、过渡场景的预制体实例及进度/字体引用，无丢失脚本、重复入口或 AudioListener；保持当前场景编辑状态，未运行测试或 Play Mode。

## 0.9.3 — 目录面板刷新与状态恢复（2026-10-31）

- 保存、增加及删除后重新导入目录并刷新 Inspector；操作前记录原选中对象，通过 GlobalObjectId 在脚本重载后恢复，避免取消选中。
- 使用 SessionState 暂存面板输入、反馈和展开状态；展开状态按枚举编号关联映射行，删除造成下标变化时仍恢复原行。源码操作等待重载结束再恢复，普通保存/删除映射在导入后的延迟回调中恢复。
- 已导入脚本并回读重载回调绑定、当前选中对象和三份目录配置，当前仍选中 SceneCatalog，配置与场景编辑状态未变；未实际增删枚举，未运行测试或 Play Mode。

## 0.9.2 — 目录删除与统一资源引用（2026-10-31）

- 三种目录 Inspector 增加仅删当前映射、删除枚举及映射；删除源码前检查直接源码引用及其他目录，保留 None 和其他编号，资源文件不删除。增删共用源码/映射提交与失败恢复逻辑。
- 音频、UI 仅保留 Addressables 资源引用，删除手填 Key 及优先级分支；统一由引用 RuntimeKey 转换为 key 后加载。UI 测试夹具同步改为设置引用 GUID。
- 已通过 Unity 原生序列化清除现有音频/UI 目录的旧 Key 字段，回读三个目录的 Inspector 绑定和配置；保留已有枚举及资源，未运行测试或 Play Mode。

## 0.9.1 — 资源映射移入 SO Inspector（2026-10-31）

- AudioCatalog、UICatalog、SceneCatalog 使用自定义 Inspector，直接编辑、预览及保存映射，追加对应枚举和空映射行。
- 移除独立资源映射窗口；共用编辑逻辑，保留编号稳定、源码原子替换和失败恢复。运行时接口与现有映射不变。
- 已导入编辑器脚本并回读三个 SO 的自定义 Inspector 绑定，映射内容保持一致，当前场景及预制体编辑状态未变；未运行测试或 Play Mode。

## 0.9.0 — SO 资源目录与编辑器枚举维护（2026-10-30）

- AudioCatalog 改为 ScriptableObject，新增 AudioEntry 资源引用/显式 key/预加载配置，移除源码中的固定音频映射；新增 UICatalog、SceneCatalog SO，将 UI 登记和场景数组分别迁出根预制体及启动组件。
- GameApplication 引用三份 Configs 目录资产，通过构造函数注入模块。音频/UI 优先使用显式 key，否则转换 Addressables 资源引用；场景保持 Build Settings 原生加载。AudioRoot、UIRoot 只提供节点与模板。
- 新增 ShellGF/资源映射面板，可编辑和保存 SO、查看实际加载标识，并追加枚举源码与空映射行。保持已有编号，拒绝重复名/关键字/非法标识符；生成源码使用临时文件替换，映射失败时恢复，Unity 导入后显示新成员。
- 已迁移点击音效、三个业务 UI 和两个场景；UI 测试改用临时 UICatalog 副本，保留原有行为检查。更新目录、音频、UI、场景使用说明。
- 已回读 SO/启动引用、资源 key 和场景构建配置，检查显式 key 优先级、枚举追加预览与非法名称拒绝，预制体无丢失脚本；未向真实枚举添加演示成员，未运行项目测试、Play Mode 或 Player 构建。

## 0.8.2 — 音频枚举与集中 key 映射（2026-10-30）

- 新增 AudioId 与 AudioCatalog，播放、预加载和缓存查询统一接收枚举；登记表每项集中配置枚举、Addressables key 和启动预加载标记，当前 ButtonClick 对应真实点击音效并启用预加载。
- AudioRoot 仅保留音源模板和 Pool，移除音频引用列表、AudioRegistration 与 AssetReferenceAudioClip；三个业务界面改为序列化 AudioId，下拉选择点击音效，旧字符串字段已清理。
- 预加载缓存改按 AudioId 索引，删除 GUID/地址归一化查询及音频程序集对 Addressables、ResourceManager 的直接引用；资源模块仍按映射后的 key 加载。保留现有取消、并发去重、音量联动、音源池和清理保护。
- 已检查代码、公开 API、预制体配置和真实 Addressables 映射，未主动运行项目编译验证、测试或 Play Mode；当前场景与菜单预制体编辑状态保持不变。

## 0.8.1 — 字形物理合并，最终只保留两种字体（2026-10-30）

- 将中英日韩字形离线合成 CartoonCJK.ttf 与 PixelCJK.ttf，两份独立 TrueType 文件分别对应唯一的 CartoonCJK.asset、PixelCJK.asset，Fallback Font Assets 均为空。
- 删除分语言、地区和备用字体资产及其独立源文件；保留两个主 TMP 资产和卡通材质的 GUID，现有 UI 与 TMP 默认字体引用继续有效，目录统一为 Fonts/Cartoon 和 Fonts/Pixel。
- 合并时统一 em、字形轮廓与度量，烘焙日文/韩文字重补偿，采用新的派生字体家族名并保留 OFL、原作者和修改声明。合并报告记录码点、glyph 数量、来源选择、四语字符集覆盖和哈希。
- 更新四语实际 TMP 预览，确认字形只来自这两个字体资产；Unity 回读 Assets 中恰好两份源字体和两个 TMP 字体，现有场景及菜单预制体未保存修改。未运行 Play Mode、项目测试或 Player 构建。

## 0.8.0 — 移除旧演示资产与入口（2026-10-30）

- 删除旧演示启动、弹窗、场景切换面板、示例文字、演示场景、Cube 和示例音乐；清理 UI 枚举、预制体登记、Addressables 条目和启动组件中的演示菜单。
- 当前菜单、游戏、设置脚本迁入 Game，入口改为 GameApplication，程序集改为 ShellGF.Game；业务 UI 与输入预制体迁入 Prefabs/UI。迁移保留 GUID，点击音效迁为 Audio/ButtonClick.wav，地址改为 shellgf/audio/button-click，分组改为 ShellGF Game。
- 两套四语字体及其源文件、备用链和许可保留。删除无其他资产引用的旧 TMP 默认 SDF 字体/材质和早期预览，只保留当前四语对比预览。
- 测试移除旧 UI 业务用例，动画验证改用测试夹具；真实资源验证改用保留的菜单资产，不再依赖 Cube。更新当前使用文档，版本历史记录保留。
- 已检查正式程序集、预制体脚本、登记表、地址与被删除 GUID 的引用，未发现生产资产残留引用或丢失脚本；未主动运行项目编译验证、测试、Play Mode 或 Player 构建，场景和菜单预制体编辑状态保留。

## 0.7.2 — 两种字体风格统一支持中英日韩（2026-10-30）

- 保留 CartoonChineseSDF 作为既有界面和默认 TMP 字体入口，新增 Yomogi、Gamja Flower、Noto Sans CJK 与现有 Liberation Sans 的 SDF 补字资产；界面不用手动切换语言字体或重复绑定。
- 保留黑色描边，为较细的日文、韩文手写字体补偿字重；未修改既有 UI 动画组件。像素字体沿用统一 SC 入口与自动补字，当前承诺范围集中到中英日韩。
- 新增四语像素/卡通对比预制体、实际编辑器渲染图和源字体覆盖报告。两种风格对 ASCII、GB2312、Shift-JIS 与 KS X 1001 加现代韩文音节的检查均无缺字；只预热样句，其余字符动态生成。
- 新增官方字体原件及许可，更新说明；已检查资产引用和渲染，未进入 Play Mode、运行测试或构建 Player。当前场景与菜单预制体编辑状态保持不变。

## 0.7.1 — 多语言像素字体资源（2026-10-30）

- 新增独立 PixelMultilingual 字体包，以 Fusion Pixel 12px 2026.10.25 提供 SC / TC / JP / KR 字形，以 Unifont 18.0.01 标准及 Upper 字库补字；保留字体原件、作者与上游许可。
- 生成六个 TMP Dynamic 点阵字体资产，配置两级备用和多图集；预热 ASCII、展示文字并提供 PixelText 模板、PixelFontPreview 预制体及实际 TMP 渲染预览。
- 新增 PixelText Shader，以纹素中心采样保持像素边缘，也适用于 TMP 新增图集页；支持标准 UI Stencil 与硬裁剪，不使用 SDF 描边。
- 记录源字体 SHA-256、码点映射及多语言样句覆盖；说明地区汉字字形、字体覆盖与复杂文字排版的区别。未替换现有 UI 或 TMP 默认字体，未进入 Play Mode、执行测试或构建 Player。

## 0.7.0 — 枚举场景入口与菜单流程（2026-10-30）

- 新增 SceneId / SceneRegistration，启动预制体通过拖拽场景配置枚举映射；SwitchAsync 改为枚举入口。SceneModule 移除 UIModule、Loading 预制体和父节点依赖，以 StateChanged 通知开始、进度和结束；入口协调表现和输入，保留场景资源所有权。
- 新增 MenuScene、GameScene 和 Menu、Game、Settings 三个 UI 预制体，登记到 Addressables / UIRoot。菜单包含标题、开始、设置和退出；游戏界面提供返回菜单；设置支持音量实时修改、默认值与保存。Build Settings 只启用两个新场景，MenuScene 排第一并作为 Editor 默认运行入口。
- 按钮在各界面监听代码中显式播放预加载点击音效，再执行对应业务；场景加载不新增触发组件，不播放页面打开音效。退出等待短暂反馈、保存设置并等待框架关闭。
- 新增可编辑的统一启动预制体，跨场景保留唯一 AudioListener；新场景摄像机不重复添加，重复启动物体立即禁用并销毁。GameBootstrap 提供模块启动后钩子，示例使用它准备菜单与表现订阅。
- 已进行代码检查、资产引用回读和编辑器静态 UI 渲染检查；为配置新组件导入脚本，未主动运行项目编译验证、测试或 Play Mode。用户原未保存场景和打开的 AudioRoot 预制体保持原状态。

## 0.6.6 — 精简音频播放与生命周期状态（2026-10-30）

- 缓存播放与异步加载播放共用 CreatePlayback，统一替换旧音乐和登记播放记录；同步、异步公开入口各自共用参数检查，保持现有播放 API 与配置字段。
- IsInitialized 从共享初始化任务和 shutdown 计算，删除重复保存的 stopped 与手动就绪状态。关闭任务的存在性直接控制禁止重启和关闭期间不再缓存音源。
- Playback 只保留状态数据，取消源在 LoadAndPlayAsync 实际加载时创建，并在同一个 finally 中释放；删除空构造和构造函数中的加载逻辑。
- 保留并发预加载去重、GUID/地址缓存归一、请求收尾等待、取消交付检查和释放异常保护。文档补充正常调用链与状态来源。
- 本次仅进行代码检查，未主动编译、运行测试、进入 Play Mode 或修改 Unity 资产。

## 0.6.5 — 移除音频 ID，直接通过资源 key 播放（2026-10-30）

- 删除 AudioRegistration 的 ID 字段和 AudioModule 的 ID 映射字典，Inspector 保留 Clip、Preload，key 从资源引用自动取得。
- 音乐/音效及预加载 API 直接接受 Addressables 地址或 GUID，由 ResourceModule 加载；AudioRoot 列表只配置启动预加载，不再限制可播放的资源范围。
- 缓存通过资源目录中的主 key 识别 GUID 和可读地址对同一资源的引用，避免已预加载音频因调用方式不同而重复加载。加载请求仍使用调用方原始 key。
- 用 IsPreloaded(key) 替代旧的 ID Contains 查询，ConfiguredAudioCount 替代 RegisteredAudioCount；更新预制体并保留音频引用、预加载和 Pool 配置。
- 已做代码检查与资产配置回读，为保存新配置导入脚本；未主动执行编译验证、测试或 Play Mode，当前用户场景未保存。

## 0.6.4 — 移除集中配置预检（2026-10-30）

- 删除 AudioRoot、AudioRegistration、UIRoot、UIRegistration、SceneLoadingView 的 Validate 及初始化调用，移除 EventSystem 预制体集中预检；节点、引用、唯一性和层级由配置方保证。
- 清理只供校验使用的字段与导入。保留运行时音量范围、模块状态、取消、加载交付和资源释放等保护，没有改成另一套预检入口。
- 移除对应的重复 UI 登记与输入模块缺失预检测试，调整空 EventSystem 预制体的原生异常与创建后清理测试；同步文档，明确 Unity 不会自动检查框架自定义配置规则。
- 音频 ID 与资源引用映射暂保持原状。本次仅检查代码，未主动编译、运行测试或操作 Unity 资产。

## 0.6.3 — 移除自动 UI 音效（2026-10-30）

- 删除 UIButtonAudio 脚本及五个示例按钮上的组件，移除界面脚本中的音频模块参数和绑定逻辑，示例按钮只执行原有 UI 或场景业务。
- 移除页面打开音效的示例音频文件、AudioRoot 条目与 Addressables 登记；保留音乐和点击音效资源，使用方可在自己的按钮回调中显式调用音频 API。
- AudioModule 保留 ID 列表、音乐/音效独立 API、预加载和音源池；移除音频程序集对 uGUI 的引用，不向 UIModule 增加音频依赖或自动绑定流程。
- 更新使用说明和原 UI 测试调用。已做代码检查与预制体配置回读；为清理组件导入脚本，未主动执行编译验证、测试或 Play Mode，用户当前场景未保存。

## 0.6.2 — 分离音乐与音效入口，简化音频容器（2026-10-30）

- 移除 AudioKind 和音频条目的 Kind、Loop，列表只保存 ID、音频引用与预加载选项。同一个 ID 可以通过任一 API 播放。
- 播放入口改为 PlayMusicAsync(id, loop) 和 PlaySoundAsync(id)，同步预加载入口分别为 PlayMusic / PlaySound。音乐默认循环并替换旧音乐，音效单次并发，音量分类由调用的 API 决定。
- 移除 AudioRoot 的 Music、Sounds 空分组与节点引用；活动音源直接位于 AudioRoot 下，回收至共享 Pool，仍最多保留 8 个闲置音源，活动数量不设上限。
- UIButtonAudio 使用音效入口。更新 AudioRoot 预制体并保留现有条目、资源引用、预加载和音源模板配置，文档同步更新。
- 本次只做代码检查与 Unity 资产回读；为更新预制体导入脚本，未主动执行编译验证、测试或 Play Mode，当前用户场景未保存。

## 0.6.1 — AudioRoot 音频列表与 ID 播放（2026-10-30）

- 新增 AudioRoot、AudioRegistration 和 AudioKind：在容器预制体集中配置字符串 ID、音频资源引用、音乐/音效类型、循环和预加载。ID 可以直接使用对应的 Addressables key，实际加载仍通过引用 key 交给 ResourceModule。
- 统一为 PlayAsync(id)、Play(id)、PreloadAsync(id)，移除直接传入音频引用的旧播放入口。初始化准备勾选的预加载项，音乐与音效都可共享常驻资源；空列表有效，重复 ID 与无效条目会报告配置错误。
- 音源按播放类型放入 AudioRoot 的 Music / Sounds，回收后进入 Pool；关闭模块取消加载并等待初始化收尾，释放句柄后销毁整个音频容器。
- 移除启动组件三个固定音频字段、固定播放菜单和示例页面自动播放逻辑。新增可配置 ID 的 UIButtonAudio，原五个示例按钮通过该组件播放，业务回调只处理 UI 或场景，音频错误不会中断其他按钮监听。
- 通过 Unity API 创建 AudioRoot.prefab 并迁入三个示例音频条目，点击条目默认预加载，示例按钮预制体配置 ID；当前启动入口已关联容器，用户场景保持未保存。
- 更新中文使用说明、README、UI/场景文档和原 UI 测试调用。只做代码检查与资产配置回读；为关联新增组件导入脚本，未主动执行编译验证、测试或 Play Mode，尚未实际验证播放。

## 0.6.0 — 场景切换模块与可选音效（2026-10-30）

- 新增 ShellGF.Scenes 程序集、SceneModule、SceneReference 与 SceneLoadingView，提供 Build Settings 普通场景的 Single 异步切换、Loading 进度、重复请求共享及提交前取消。提交原生加载后等待实际完成，关闭模块也等待切换收尾。
- CurrentResources 为每个场景提供独立资源集合；提交切换时取消并归还旧场景的附加资源，保留全局 UI、音频和其他使用方的句柄。
- UIRoot 增加 CanvasGroup，UIModule.InputEnabled 统一锁定标准控件交互；切换遮罩单独拦截射线，成功、取消或失败均尝试恢复原输入状态。
- 统一启动顺序为设置、资源、音频、UI、场景。新增主菜单/游戏演示场景、Loading 预制体和 UIId.SampleScenes 切换面板，场景已加入 Build Settings，用户当前场景未保存、未被替换。
- 示例对未配置的音乐、点击声、页面声跳过预加载与播放；保留 AudioModule 底层无效引用校验，不影响原有正常音频配置。
- 新增 SCENE_GUIDE.md，说明入口、状态、取消边界、场景资源所有权及体验流程；更新其他模块文档。已做代码检查与 Unity 资产回读，为配置新增组件导入了脚本，未主动执行编译验证、测试或 Play Mode，尚未实际运行切换流程。

## 0.5.1 — 音频资源引用与独立 UI 音效（2026-10-30）

- 音频公开播放入口改用 AssetReferenceT<AudioClip>；新增 AssetReferenceAudioClip 供 Inspector 拖入音频，启动组件不再填写音乐与音效地址字符串，资源加载释放仍由 ResourceModule 统一处理。
- 新增 PreloadSoundAsync 与同步 PlaySound：界面显示前准备高频短音效及音频数据，重复预加载只保留一份常驻引用；播放结束回收音源，模块退出停止全部播放后释放常驻引用，并取消等待中的预加载。
- 原 SampleClick 保留给按钮点击，新增独立的 0.26 秒 SamplePanelOpen，使用低音上扬、滤波气流和柔和收尾；借鉴游戏 UI 对不同交互进行声音区分的设计，自行合成，不使用游戏原始录音。
- 示例入口、打开弹窗和关闭按钮有独立点击反馈，页面实际显示时播放页面声；可见页面重复打开不重播，弹窗加载中的重复点击不叠加请求。
- 通过 Unity API 登记新音频并配置短音效导入参数，启动组件关联音乐、点击声与页面声，场景保持未保存。文档与原 UI 测试调用同步更新；只做代码检查和资产配置回读，未主动编译检查、运行测试或进入 Play Mode。

## 0.5.0 — 音频模块（2026-10-30）

- 新增独立 ShellGF.Audio 程序集和 AudioModule，支持单首音乐、循环或单次播放、并发音效、分别停止及结束自动回收；播放方法在开始播放后返回。
- 音频通过 ResourceModule 加载，停止、切歌和关闭会取消加载并回收晚到结果；关闭等待加载收尾，先停止音源、清空 clip，再释放音频引用。
- 音源从可编辑 AudioSource 预制体实例化，闲置最多保留 8 个；初始化读取设置并订阅变化，音乐和音效分别应用主音量乘分类音量。
- 统一启动顺序调整为设置、资源、音频、UI；新增播放与停止菜单，演示入口及弹窗按钮注入音频模块播放点击音效。
- 通过 Unity API 创建二维音源预制体、自行合成两段 WAV 示例并登记 Addressables；当前 SampleScene 启动组件已关联音源，场景保留为未保存修改。
- 新增 AUDIO_GUIDE.md 并更新 README，原 UI 测试调用与程序集引用同步调整。本次进行代码检查与资产配置回读，未主动执行编译检查、测试、Play Mode 或实际听音验证；资产配置过程中 Unity 自动导入新增脚本。

## 0.4.24 — 整体整理启动、设置、资源与 UI（2026-10-30）

- FrameworkHost 启动回退和正常关闭共用 cleanupErrors，取消信号在每个模块初始化前及全部完成后检查；保留部分初始化回退、逆序释放和等待启动收尾。
- GameBootstrap 移除只打印取消日志再重抛的包装，启动错误直接交给调用方，自动入口继续统一记录非取消异常。
- SettingsModule 通过 ReadSettings / WriteSettings 分清初始化、读取和保存职责；SettingsFile 构造函数统一复制音量字段，保留缺失字段默认值、版本保护与临时文件替换。
- ResourceModule.LoadAsync / InstantiateAsync 共用 LoadCoreAsync，移除两份重复的等待、句柄交付和失败回收流程；初始化与释放接口保持原有用法。
- UIPanel 改用单一 PanelState，三个状态查询属性由它计算；释放先进入 Released 并取消重开等待，再停止动画，避免用户停止回调失败时遗留等待者。CanvasGroup 只在入场完成后解锁，业务事件、可选动画和缓存规则保留。
- 文档补充整体阅读顺序与状态表。本次仅进行代码检查，未主动编译、运行测试或操作场景、预制体。

## 0.4.23 — 整理 UI 正常流程和失败处理（2026-10-30）

- OpenAsync 按加载中、退场中、缓存显示和首次加载组织流程；缓存显示移至 ShowExistingPanel，只有首次加载查询登记表。
- 首次打开、缓存重开和隐藏失败共用 CleanupAfterFailure，集中处理资源回退及清理异常合并，保留原始错误和必要的释放保护。
- Close、Release 和 TryGet 直接查运行记录，没有记录时返回 false，不再重复扫描登记表或为不存在的记录抛异常；打开未登记 UI 仍明确报错。
- 删除模块就绪判断中重复的 stopped 条件，保留初始化时禁止重启的检查。补充 UIPanel 回调后状态检查的原因，文档和相关断言同步更新。本次只检查代码，未编译或运行测试。

## 0.4.22 — 当前面板仅使用 CanvasGroup 控制交互（2026-10-30）

- 删除 UIPanelInputBlocker 及其创建、排序、释放逻辑；UIRoot 移除输入遮挡预制体字段和校验，UIPanel.Bind 不再接收遮挡配置。
- 入场与退场期间通过当前面板的 CanvasGroup.interactable 禁用标准控件，入场完成恢复；退场完成隐藏并关闭 blocksRaycasts。动画期间保留自身图形的射线检测，不额外拦截其他区域。
- 不再统一结束 ScrollRect 拖动；ScrollRect 和自定义指针交互留待具体需求处理。业务事件、可选动画和资源缓存流程保留。
- 文档和现有按钮测试描述同步更新。本次只检查代码，未主动编译、运行测试或操作预制体资产；旧 UIInputBlocker.prefab 资产暂留，运行时代码不再使用。

## 0.4.21 — 统一 UI 流程与收紧内部接口（2026-10-30）

- 移除 UIModule 的公开字符串入口，打开、关闭、释放和查询统一使用 UIId；缓存改以枚举为键，只有一个非泛型打开流程，泛型仅转换返回组件。
- Entry 直接持有 UIRegistration，移除重复的地址、请求类型和层级字段及类型冲突检查。Closing / Hiding 分别更名为 Releasing / NotifyingClose，区分资源释放、关闭通知和退场动画。
- UIPanel 合并动画中断与无法创建 Tween 的恢复逻辑；CompleteOpen / CompleteClose 改为私有方法，开关业务事件保留。
- 测试代码迁移到枚举登记与实际 Tween 完成通知，文档同步更新。本次仅进行代码检查，未主动编译、运行测试或操作场景、预制体。

## 0.4.20 — 固定 UI 集中登记与枚举调用（2026-10-30）

- UIRoot 新增 Panels 序列化列表，通过 UIRegistration 保存 UIId、AssetReferenceGameObject 和显示层级；资源使用 GUID key，Addressables 地址改名不影响调用。
- UIModule 增加枚举 OpenAsync（普通及泛型）、Close、Release、TryGet；两种枚举打开方式共用加载和缓存，仍由 ResourceModule 加载释放。
- 增加登记有效性、枚举及预制体重复检查；示例改用枚举，并在 UIRoot.prefab 登记两个示例界面。
- 文档补充配置与新增界面步骤。新增枚举缓存复用与重复登记的测试代码；仅为保存预制体配置导入脚本，未运行测试或 Play Mode。

## 0.4.19 — 减少重复状态和演示代码（2026-10-30）

- FrameworkHost 使用注册列表加活动数量，移除第二份活动模块列表；初始化前计入活动数量，清理前递减，保留部分初始化失败回退和逆序清理行为。
- UIModule 直接持有 UIRoot 实例，通过它读取画布、层级、加载节点和输入遮挡引用；移除重复字段及初始化、清理赋值。释放时仍销毁完整根物体。
- UIPanel 将计算出的动画超时时间直接作为协程参数，移除只用于中转的成员字段。
- SampleGameBootstrap 移除 A/B 演示模块，默认只注册设置、资源和 UI。文档同步更新，本次仅检查代码，未主动编译或运行测试。

## 0.4.18 — UI 基础对象改为预制体引用（2026-10-30）

- 新增 UIRoot 组件和 Prefabs/UI/UIRoot.prefab，集中配置画布、适配参数、Normal/Popup/Loading 节点与输入遮挡预制体引用。UIModule 改为实例化预制体，移除运行时 new GameObject 和画布参数硬编码。
- 新增 UIInputBlocker.prefab，输入遮挡改为实例化引用资产，尺寸和样式由预制体提供。UIPanel 使用已有 CanvasGroup，不再运行时补组件。
- 所有加载共用预制体内的未激活 Loading 节点，移除逐请求临时节点及其清理字段。同步更新启动组件、构造调用和测试辅助引用。
- 通过 Unity 原生 API 创建预制体并关联当前 SampleScene 的启动组件；为资产制作导入了新脚本，未运行测试或效果验证。预制体已保存，用户场景没有自动保存，引用关联保留为未保存修改。

## 0.4.17 — 精简旧动画兼容与取消处理（2026-10-30）

- 移除旧版手动动画等待字段与分支，On Opening / On Closing 改用普通 UnityEvent，保留字段名和可拖拽订阅方式；删除 UIAnimationEvent 的额外监听追踪实现。
- ResourceModule 的初始化、加载和实例化按需创建关联取消源；没有独立外部取消信号时复用模块令牌，保留模块退出、UI 资源集合释放及异步交付前的取消保护。
- SettingsModule 初始化删除读取文件后的中间取消检查，保留入口和初始化完成前两次检查，文件操作仍为同步。
- 同步移除旧监听计数专用用例，并将其他动画用例的辅助配置改为真实 DOTween 组件引用。本次仅检查代码，未主动编译或运行测试。

## 0.4.16 — UI 输入、姿态与跨场景输入恢复（2026-10-30）

- 新增 UIPanelInputBlocker：动画期间使用同层透明射线遮挡拦截新指针输入，并结束 ScrollRect 的已有拖动；遮挡独立于界面动画，重复打开保持排序，结束后停用，释放时销毁。无动画不创建遮挡。
- 保存根 RectTransform 的正常显示位置、缩放和旋转，缓存重开前恢复；入场被停止或无法创建 Tween 时恢复显示姿态，不把关闭终点遗留给下一次打开。
- 场景加载/卸载后合并检查 EventSystem：优先复用场景实例，缺失时用配置的预制体补建，只回收模块自己的备用实例；退出时退订事件，延迟处理检查关闭状态。打开 UI 时仅在当前实例失效后补查。
- UI 开关业务事件、自动动画、DOTween 原有 Inspector 和原生预览保持原有方式。本次仅进行代码检查，未主动编译、运行测试或做编辑器验证。

## 0.4.15 — 使用 DOTween 原生预览（2026-10-30）

- 移除 UIPanel 上额外添加的预览按钮、提示区、预览控制器和专用预览测试，改用 DOTween Animation 自带的 Preview Controls。
- DOTweenAnimationInspector.cs / DOTweenPreviewManager.cs 保持修改前的原有代码，UI 自动开关动画、组件引用及 On Opening / On Closing 业务事件保留。
- 更新原生预览说明：示例需取消 AutoPlay only，分别预览两个组件，按需要准备和恢复 CanvasGroup.alpha。本次仅做代码检查，未主动编译或运行测试。

## 0.4.14 — 完全撤回 DOTween 编辑器改动（2026-10-30）

- 按用户要求撤回对 DOTweenPreviewManager.cs 的全部改动，恢复原来的按钮样式和行间距；DOTweenAnimationInspector.cs 此前已还原。
- UI 自动动画及打开、关闭业务事件保留。本次仅核对代码，未主动编译或运行验证。

## 0.4.13 — 预览按钮排间留白（2026-10-30）

- 撤回上一版对 AutoPlay only 高度、文字内边距及对齐的修改；用户指出实际问题是下排按钮覆盖绿色背景。
- 改为在工具条标题行和播放按钮行之间预留至少 4 点间距，并计入两侧按钮背景的 overflow 范围。保持 Inspector 原有布局及按钮尺寸。
- 仅进行代码检查，实际显示效果尚未验证。

## 0.4.12 — 预览按钮文字裁切修正（2026-10-30）

- 仅调整 DOTweenPreviewManager 中 AutoPlay only 按钮的样式：复制共享样式，补足文字所需行高与上下内边距，保持文字居中。
- DOTweenAnimationInspector.cs 继续保留原版布局，UI 自动动画和开关业务事件不变。
- 按用户要求仅进行代码检查，未主动编译、运行测试或做编辑器视觉验证。

## 0.4.11 — 还原 DOTweenAnimation Inspector（2026-10-30）

- 按用户要求撤回 0.4.10 对 DOTweenAnimationInspector.cs 的全部改动，恢复原有标题、横排选项和绘制逻辑。
- 保留 UI 面板的 On Opening / On Closing 可选业务事件、自动动画播放与完成通知，以及面板动画预览功能。

## 0.4.10 — Inspector 布局与可选开关事件（2026-10-30）

- 恢复 On Opening / On Closing 的 Inspector 显示，保留原序列化字段和代码订阅接口，使用者可以自行拖拽订阅其他功能。
- 业务事件独立于动画开关；没有动画也正常通知，单纯业务订阅不再被当作动画，不会应用入场透明度或留下等待状态。旧版手动等待配置继续兼容。
- 修复 DOTweenAnimation Inspector 的长标题及横排选项拥挤，选项改为分行；退出绘制时还原 GUI 状态，早返回时也正确结束禁用作用域。修改仅涉及插件的编辑器源码。
- Unity 编译通过，107/107 回归用例通过，包含事件与动画解耦后的透明度、交互和重复开关检查。实际 Inspector 显示已检查，预制体预览打开 0 → 1、关闭 1 → 0，停止后还原，资产与未保存标记保持不变。未保存用户场景或预制体。

## 0.4.9 — 自动接收 DOTween 动画完成（2026-10-30）

- UIPanel 增加 Opening Animation / Closing Animation 组件引用，框架自动创建、播放并接收完成/中断通知，无需手动配置播放事件或 OnComplete。
- UIPanelTweenPlayback 在激活前接管已引用组件的自动启动与更新时间，保留用户自己的回调，回收本次播放并处理意外停止；旧手动事件数据保留兼容并隐藏。
- 迁移两个示例，移除旧播放和框架完成监听，保留原 Fade 参数、根 CanvasGroup 目标与预览功能。
- 自动等待根据实际动画总时长保留余量，移除引用或禁用动画仍可即时开关，游戏暂停时动画正常完成。
- Unity 编译通过，105/105 回归用例通过。Play Mode 检查手动播放/完成事件均为 0，连续开关 10 次、暂停、AutoKill 关闭、时长保护、无动画及释放中断均通过；弹窗释放后仅保留启动面板的 1 个资源句柄，验证运行已结束。预制体预览还原验证通过，未保存用户场景。
- 未进行 Player 打包或性能基准测试。

## 0.4.8 — 可选动画与预制体播放预览（2026-10-30）

- 新增 Use Animations 与 Opening Alpha；关闭动画选项或没有有效绑定时，直接完成开关阶段，保留业务逻辑和资源缓存。
- UIAnimationEvent 统计有效持久与代码监听；空事件、删除组件后的失效引用不再导致等待卡住。
- 新增面板 Inspector 的预览打开、预览关闭、停止还原；读取实际 DOTween 参数，使用 AnimationMode 还原属性，在保存、模式切换和脚本重载前结束预览。
- 两个示例的入场明确设为 alpha 0 → TO 1，修正根物体 Fade 误选 Image 的配置，将 target、targetType、forcedTargetType 明确设为 CanvasGroup；保留原动画时长与缓动。
- 实际预制体模式验证打开 0 → 0.75 → 1、关闭 1 → 0.75 → 0，停止恢复原编辑值，资产哈希和未保存标记不变。Play Mode 验证动画、关闭动画选项、删除动画组件后的开关交互，最终释放句柄为 0。
- Unity 编译通过，101/101 回归用例通过（核心 10、设置 19、资源 18、UI 50、编辑器预览 4）。保持用户当前预制体模式，已停止预览并恢复编辑值，未保存用户场景。
- 未进行 Player 打包或性能基准测试；预览仅支持本 UI 层级内的 Transform、CanvasGroup、Graphic 目标。

## 0.4.7 — 动画期间禁止交互（2026-10-29）

- 新增 IsOpening、Wait For Open Animation 与 CompleteOpen：入场开始锁定 CanvasGroup.interactable，入场动画完成后恢复，退场期间继续禁止交互。
- 代码在入场期间请求关闭时排队一次，完成入场后再退场，避免动画重叠。
- 两个示例的事件各简化为一个 RecreateTweenAndPlay，移除额外 DOKill 绑定，入场和退场完成事件分别连接 CompleteOpen、CompleteClose；仍只控制最外层。
- 入场与退场共用 Animation Timeout（保留旧字段序列化兼容），遗漏完成通知时释放界面，防止永久锁定或超时动画干扰缓存。
- Unity 编译通过，93/93 回归用例通过。Play Mode 验证真实按钮指针点击的屏蔽与恢复、关闭排队、游戏暂停及遗漏通知的清理，最终资源句柄归零，未保存场景。

## 0.4.6 — 动画仅作用于 UI 最外层（2026-10-29）

- 按用户要求移除两个示例 Card 上额外添加的入场、退场缩放动画，恢复 Card 缩放为 1。
- 每个示例只保留根物体两个 CanvasGroup Fade 动画；内部控件不单独配置动画。
- 每个开关事件由 4 个监听简化为 2 个：停止根目标旧 Tween，再创建播放对应 Fade；保留退场 CompleteClose 绑定。
- 更新 README、UI_GUIDE 与 UI_ANIMATION_GUIDE，说明最外层整体动画，以及 DOKill 只处理 Tween、不会删除 UI 或动画组件。
- Unity 原生资产检查通过；Play Mode 两次开关验证根物体仅有 2 个 Fade、内部动画为 0、Card 缩放始终为 1，退场结束后隐藏，最终释放句柄为 0。未保存场景。

## 0.4.5 — Inspector 动画事件与退场完成等待（2026-10-29）

- UIPanel 增加 On Opening、On Closing 两个可序列化 UnityEvent，支持在 Inspector 拖拽绑定 DOTween Animation 等组件。
- 增加 Wait For Close Animation、CompleteClose 和真实时间超时：关闭时禁止交互、保留射线阻挡，动画报告完成后才隐藏 CanvasGroup。
- 退场期间再次打开会等待完成后复用实例，支持多个等待者、单独取消和强制释放取消；Release 与模块退出跳过动画清理。
- 两个示例预制体各配置 Fade 与 Scale 入场、退场组件及持久事件；先停止旧动画再重新创建播放，支持 AutoKill、快速切换和游戏暂停。
- 新增 UI_ANIMATION_GUIDE.md，详细说明拖拽订阅、动画参数、事件顺序、CompleteClose 绑定及与资源清理的关系；UI 模块仍不直接依赖 DOTween。
- Unity 编译通过；Editor 内直接执行 89/89 用例通过，场景状态保持不变。Play Mode 验证真实动画、连续开关 10 次、暂停、超时与强制释放，资源不累积，最终归零；已结束本次运行，未保存场景。未进行 Player 打包验证。

## 0.4.4 — CanvasGroup 显示隐藏与界面缓存（2026-10-29）

- UIPanel 根节点使用 CanvasGroup，普通关闭将 alpha 设为 0，并禁用 interactable、blocksRaycasts，清除界面内的选中控件；GameObject 保持激活，重新显示不反复启停。
- UIModule 保留隐藏界面的实例与资源集合，OpenAsync 复用原实例。Close / CloseAll 隐藏，新增 Release / ReleaseAll 显式销毁并释放；模块退出自动释放全部缓存。
- 保留加载期间关闭的取消与晚到资源回收，处理隐藏、重新显示回调异常和批量隐藏期间退出模块的重入清理。
- PanelCount 统计可见及正在加载界面，CachedPanelCount 统计隐藏缓存；TryGet 仅返回可见界面。OnOpened / OnClosed 仍为每次显示、隐藏的同步通知。
- 示例弹窗缓存 TextAsset，避免快速重复打开增加加载请求或资源句柄；更新中文提示、启动组件释放菜单、README 和 UI_GUIDE。
- Unity 编译通过；Editor 内直接执行四组用例，81/81 通过，场景路径、未保存标记和根节点数保持不变。检查覆盖实例复用、无额外启停、回调异常、取消、资源所有权及真实示例按钮重复操作。
- Play Mode 实际检查中文排版、隐藏交互和选中状态清理；连续开关 10 次复用同一弹窗，隐藏与重开期间句柄为 3，ReleaseAll 后为 0；已结束本次验证运行，未保存场景。
- 当前为即时透明度切换，没有添加过渡动画、自动缓存淘汰或性能基准测试。

## 0.4.3 — 中文卡通 TMP 字体（2026-10-29）

- 两个示例 UI 预制体的 6 个旧 Text 统一转换为 TextMeshProUGUI，重新绑定状态和正文引用；示例脚本使用 TMP_Text。
- 引入站酷快乐体及 OFL 许可，生成可动态补字的中文 SDF 字体，配置共享黑色描边材质，并设置为 TMP 默认字体。
- 导入 TMP Essential Resources；示例程序集增加 Unity.TextMeshPro 引用。
- 示例标题、按钮、状态和附加文本改为中文，补充 Fonts/CartoonChinese/README.md 说明字体、材质、动态图集和使用方法。
- Play Mode 验证按钮打开、中文资源加载与关闭；6 个文本无缺字、无溢出；已检查实际 Game View 效果。关闭弹窗后资源句柄为 1，关闭全部后为 0。未进行 Player 打包验证。

## 0.4.2 — 修正旧输入模块 Inspector 误报（2026-10-29）

- 新增 Editor 专用 StandaloneInputModuleInspector，覆盖 Input System 1.14.0 中读取旧设置字段导致的错误提示。
- 使用 activeInputHandler 判断：Old、Both 下不显示错误；只有 New 下保留旧输入不可用的真实提示；未知配置显示检查提示。
- 保留组件序列化字段和多对象编辑；不修改 PackageCache、项目输入后端或运行时组件。
- Unity 编译通过；通过 Editor.CreateEditor 与实际 ActiveEditorTracker 验证 Both 下已选用项目修正类，提示为空，Console 无错误。

## 0.4.1 — EventSystem 预制体配置（2026-10-29）

- 移除 UIModule 中硬编码创建 StandaloneInputModule 的逻辑，改为接收 EventSystem 预制体。
- SampleGameBootstrap 新增 Inspector 字段 Event System Prefab；当前场景已关联新输入版本，场景保留未保存状态。
- 新增 EventSystemLegacy.prefab、EventSystemInputSystem.prefab，以及可编辑的 UIInputActions.inputactions。
- 新输入预制体使用 InputSystemUIInputModule，并持久化配置指针、点击、滚轮、导航、提交、取消等动作引用。
- 优先复用场景已启用的 EventSystem；缺少时克隆预制体，关闭 UI 只销毁自己创建的实例。
- 缺失预制体或输入模块未配置时，初始化提前报告配置错误；创建期间失败也会清理 UI 根节点。
- UI 运行时代码不增加对 Input System 程序集的直接引用，输入组件由预制体配置。
- 更新 README 与 UI_GUIDE，说明预制体切换、场景已有事件系统优先级与全局 Active Input Handling 的匹配关系。
- Unity 编译通过；新增 5 个事件系统用例，UI 共 26 个用例、完整回归 73/73 通过，统一入口启动与关闭验证通过。
- 未修改项目全局输入后端、未重启 Editor、未进入 Play Mode。新输入预制体实际运行需要启用 New 或 Both。

## 0.4.0 — 基础 UI 与界面资源自动清理（2026-10-29）

### 已实现

- 独立 ShellGF.UI 程序集，使用 uGUI，依赖 ResourceModule 而不直接调用 Addressables。
- UIModule 接入唯一 SampleGameBootstrap：按设置、资源、UI、A、B 初始化，反向关闭。
- 运行时创建 Overlay Canvas、CanvasScaler、GraphicRaycaster、Normal 与 Popup 层；使用已有 EventSystem，旧输入管理器下缺少时创建。
- 按地址单实例打开，重复请求共享加载并将已打开界面移到同层最前；拒绝同地址类型与层级冲突。
- UIPanel 提供 OnOpened、OnClosed、RequestClose 与界面资源集合。
- ResourceScope 自动登记实例与附加资源，界面关闭时取消加载并统一归还句柄；没有额外外部 Token 时复用集合令牌。
- 加载中关闭、首次请求取消、打开失败、生命周期回调异常和关闭后快速重开均有清理处理；模块关闭等待打开请求收尾。
- 创建入口、弹窗预制体与附加文本，注册 shellgf/ui/sample-launcher、shellgf/ui/sample-popup、shellgf/ui/sample-message。
- 同一启动组件菜单打开演示入口，运行时按钮打开和关闭弹窗；弹窗的文本资源通过自身集合加载与自动释放。
- 新增 UI_GUIDE.md，按文件职责、调用顺序与关键方法解释实现。

### 验证范围

- Unity 2022.3.62f1c1 编译通过；21 个 UI 与资源集合用例、原有 47 个用例在 Editor 内直接执行，68/68 通过。
- 覆盖并发打开、层级、加载中关闭、取消、快速重开、回调异常、附加资源清理、外部所有权与模块关闭。
- 在 Editor 预览场景中实例化真实 UI 预制体，调用按钮事件验证打开、文本加载、关闭和资源计数从 1 到 3 再回到 1、0。
- 统一入口的五个模块初始化与关闭验证通过，设置文件未自动保存。
- 验证前后当前场景路径、未保存标记与根物体数一致，未保存或切换用户场景。
- 未启动 Unity Test Runner，未进入 Play Mode，未验证实际鼠标输入或 Player 构建。

### 范围约定

- 当前为单地址单实例、关闭即销毁；暂不包含窗口池、导航历史、动画和手柄导航。
- Popup 层只管理显示顺序，输入拦截由预制体组件配置；示例使用全屏 Image。
- OnOpened 与 OnClosed 是同步通知；附加异步资源通过 ResourceScope 加载并处理取消。
- 自动资源清理已覆盖界面范围，尚未实现场景级资源集合。
- 本次未改变设置模块的显式 Save 策略。

## 0.3.0 — 资源加载与释放（2026-10-29）

### 已实现

- ResourceModule 接入同一个 SampleGameBootstrap，按设置、资源、A、B 的顺序初始化，反向清理。
- Addressables 异步资产加载与预制体实例化；ResourceHandle<T> 明确持有一次引用，通过 Dispose 归还所有权。
- 重复释放安全、释放后禁止访问；模块关闭取消等待中的请求并清理所有未归还句柄。
- 失败与取消路径清理；后台线程取消后回到主线程释放。取消只停止本次等待，底层操作可能继续完成并随后回收。
- 同地址多次加载分别持有引用，模块关闭不影响其他使用方仍持有的引用。
- 资源模块使用独立 ShellGF.Resources 程序集，核心与设置程序集保留原有依赖边界。
- 创建 Addressables 配置与 ShellGF Samples 分组，注册 ResourceCube.prefab，地址为 shellgf/sample-cube。
- 同一个启动组件右键菜单提供“加载预制体并创建实例”和“销毁实例并释放资源”。
- 补充 API、所有权、取消语义和发布资源构建说明。

### 验证范围

- Unity 2022.3.62f1c1 编译通过；新增 18 个资源用例与原有 29 个用例在 Editor 中直接执行，47/47 通过。
- 覆盖真实预制体加载与实例销毁、引用共享、不同使用方所有权、失败、取消、后台取消、晚到结果回收和关闭清理。
- 验证统一入口的四个模块初始化与反向清理；设置文件未被自动写入，当前场景仍只有一个启动入口。
- 验证前后当前场景的路径、未保存标记与根物体数一致。实例验证使用预览场景，未保存或切换用户场景。
- 未启动 Unity Test Runner，未进入 Play Mode，未构建 Addressables Player 内容或 Windows Player。

### 依赖与范围

- Addressables 1.22.3、UniTask 2.5.11。
- 当前通过 Addressables Task 等待操作，目标为 Windows；WebGL 未验证。
- 尚未实现场景加载、资源池、远程内容更新、输入、UI、音频、完整存档或 Steam 接入。

## 0.2.1 — 统一游戏启动入口（2026-10-29）

- 将设置注册和设置右键操作合并到 SampleGameBootstrap，移除 SampleSettingsBootstrap 脚本。
- 同一 Host 按 SettingsModule、A、B 的顺序初始化，按 B、A、SettingsModule 的顺序清理。
- 示例菜单统一为 ShellGF > Samples > Game Bootstrap，保留原 SampleGameBootstrap 脚本标识，已有场景引用继续有效。
- 当前打开场景中的旧 Settings 示例物体已移除，只保留 ShellGF 物体上的 SampleGameBootstrap；场景保持未保存状态。
- Unity 2022.3.62f1c1 编译通过；在 Editor 预览场景直接验证统一注册、启动与清理顺序，以及配置文件未被自动写入。
- 未进入 Play Mode，未保存用户场景；Save 仍需显式调用。

## 0.2.0 — 用户设置模块（2026-10-29）

### 已实现

- SettingsModule 接入 IFrameworkModule，启动时读取本地 JSON，关闭时清理订阅。
- UserSettings 只读快照：主音量、音乐音量、音效音量，支持单项修改与批量更新。
- 默认值、自定义默认值、变化通知、未保存标记、显式保存与恢复默认值。
- 缺失文件使用默认值；损坏文件与读取异常记录中文警告后回退默认值。
- schemaVersion 检查、缺失音量字段补默认值；拒绝读取高于当前支持版本的文件。
- 同目录临时文件写入与刷新，再移动或替换正式文件；保存异常向调用方报告，支持重试。
- 独立的 Settings Bootstrap 示例，通过组件右键菜单体验读取、修改、保存和重置。
- 接入说明，以及使用工程 Temp 独立目录的 19 个设置测试用例。

### 验证范围

- Unity 2022.3.62f1c1 工程程序集编译通过。
- 19 个设置用例与原有 10 个生命周期用例在 Editor 中经 Unity CLI 直接执行，29/29 通过。
- 覆盖真实文件新建、替换、跨模块实例重读、文件独占导致保存失败及解除占用后的重试。
- 验证前后 SampleScene 的路径、未保存标记与根物体数一致；未保存、切换或修改场景。
- 未启动 Unity Test Runner，未进行 Play Mode 或 Windows Player 构建验证。

### 范围约定

- 用户确认修改后显式 Save；关闭与失败回退不会自动保存未确认的修改。
- 同步读写小型设置文件，API 仅限 Unity 主线程；同一文件由一个模块实例管理。
- 本版只存储音量值，实际声音应用留给后续音频模块。
- 语言、显示、按键设置、游戏数值配置和完整游戏存档尚未实现。

## 0.1.0 — 轻量核心（2026-10-28）

### 已实现

- 统一 Unity 启动组件，可手动控制启动、跨场景保留与重复入口处理。
- UniTask 模块生命周期：显式注册、顺序初始化、反向清理。
- 启动取消、部分初始化失败回退、清理异常聚合。
- 重复生命周期调用共享结果，单个 Host 对应一次会话。
- 与目录对应的命名空间，以及运行时、示例、Editor 测试程序集边界。
- 示例启动组件、接入说明和复用说明。

### 验证范围

- Unity 2022.3.62f1c1 工程程序集编译通过。
- 10 项生命周期测试方法通过 Unity CLI 在 Editor 内直接执行；未启动 Unity Test Runner。
- 未进行 Play Mode、Windows Player 构建或 Steam 集成验证。

### 依赖

- UniTask 2.5.11。
- Addressables、DOTween Pro 当前已在宿主工程中安装，核心程序集不引用它们。

### 尚未实现

配置与设置存储、资源、输入、UI、场景、音频、完整存档、本地化和 Steam 接入。
0.1.0 仅为轻量核心版本，整套游戏框架仍需后续模块。

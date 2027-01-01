# ShellGF (`com.shellgf.core`)

> 轻量、模块化、自带开箱即用示例场景（UPM `Samples~`）的 Unity 单机与 WebGL / H5 游戏基础框架。

ShellGF Core 聚焦中小型单机游戏与微信/TapTap/浏览器 H5 游戏的共性基础设施，提供清晰的 **启动与生命周期管理**、**跨平台设置与加密存档**、**Addressables 资源所有权**、**统一 JSON 数值配置**、**Excel 本地化工作流**、**音频与 WebGL 防爆音适配**、**UI 分层/导航栈/提示队列**、**预制体对象池**、**原生场景切换** 与 **WebGL 构建自动加固**。

设计上坚持 **高内聚、低耦合、按需抽象**：不引入重型 DI 容器或 ECS 框架，不预设具体玩法系统（角色控制、战斗、背包、输入方案等由具体游戏层自由实现），业务资源通过轻量强类型 Key（`UIKey` / `AudioKey` / `PoolKey` / `SceneKey`）与 `ScriptableObject` 目录解耦，框架核心与具体游戏零耦合。

---

## 核心特性

- **清晰的三层职责划分**：`FrameworkModuleComponent`（Inspector 配置与登记）→ `IFrameworkModule`（纯功能逻辑与资源管理）→ `FrameworkHost`（统一初始化、逐帧更新与反向释放）。
- **零业务耦合的 UPM 内核**：10 个细粒度 `.asmdef` 程序集形成无环依赖图（DAG），业务层通过强类型字符串 Key 与 Catalog SO 映射资源，无需修改包内源码或反复生成枚举。
- **跨平台存储与加载抽象（DIP）**：
  - `ISettingsStorage` / `ISaveStorage`：PC/移动端默认原子文件写入（`AtomicFile` + `.bak` 备份轮换），WebGL/H5 一键切换 `PlayerPrefs`（同步浏览器 IndexedDB）。
  - `IResourceLoader`：功能模块面向接口加载，既支持 Addressables 生产环境，也便于脱离 Addressables 做纯内存 EditMode 单元测试。
- **开箱即用的 WebGL / H5 工程化支持**：内置 `ShellGFWebAudioVisibility.jslib` 切后台音频挂起与 `DynamicsCompressorNode` 母线防爆音限幅，以及构建前后自动清理旧哈希残留、注入全屏自适应、HarmonyOS UA 识别、DPR 上限、页内错误浮层与 `version.json` 防缓存检新的 `WebGLTouchGuardPostBuild`。
- **高效编辑器工作流**：全套 Catalog 自定义 Inspector、独立 Excel 导表窗口（支持数值配置与多语言，无需安装 Office）、一键批量替换字体工具与运行时只读存档监视面板。
- **免费版 DOTween 完全可选**：框架内通过 `#if DOTWEEN` 直接调用免费版 DOTween API（`DOTween.To`）实现 UI 开关、按钮气泡与黑幕淡入淡出，**无需 DOTween Pro**；未安装 DOTween 时自动跳过，零编译依赖。

---

## 整体架构

```mermaid
flowchart TD
    Game["游戏业务层 (ShellGF.Game)\nGameApplication · Game*Keys · 业务面板 · SaveData 子类"]

    subgraph Core["ShellGF Core (com.shellgf.core)"]
        Host["ShellGF.Runtime\nFrameworkHost · GameBootstrap · FrameworkModuleComponent\nSettingsModule (ISettingsStorage) · AtomicFile"]

        Res["ShellGF.Resources\nIResourceLoader · ResourceModule · ResourceScope · ResourceCache"]
        Save["ShellGF.Saving\nSaveModule · SaveRoot/SaveData · SaveCipher (ISaveStorage)"]
        Cfg["ShellGF.Configuration\nConfigModule · ConfigCatalog · ConfigJsonCodec"]
        Loc["ShellGF.Localization\nLocalizationModule · LocalizationCatalog"]

        Audio["ShellGF.Audio\nAudioModule · AudioCatalog · WebGL Visibility Bridge"]
        UI["ShellGF.UI\nUIModule · UIPanel · UIRoot · PromptModule · UITweenPlayback"]
        Pool["ShellGF.Pooling\nObjectPoolModule · PoolCatalog · IPoolable"]
        Scene["ShellGF.Scenes\nSceneModule · SceneCatalog · SceneReference"]

        Editor["ShellGF.Editor (仅编辑器)\nCatalog Inspectors · Excel 导表窗口 · 批量换字 · WebGL PostBuild"]
    end

    Game --> Host
    Game --> Save
    Game --> Cfg
    Game --> Loc
    Game --> Audio
    Game --> UI
    Game --> Pool
    Game --> Scene

    Res --> Host
    Save --> Host
    Cfg --> Host
    Loc --> Host

    Audio --> Res
    UI --> Res
    Pool --> Res
    Scene --> Res

    Editor -.-> Core
```

---

## 功能模块一览

| 模块 | 程序集 | 核心能力 | 详细文档 |
| --- | --- | --- | --- |
| **Core & Bootstrap** | `ShellGF.Runtime` | `FrameworkHost` 统一调度初始化、逐帧 `OnUpdate` 与反向关闭；`GameBootstrap` 按子节点顺序扫描并登记 `FrameworkModuleComponent`；`AtomicFile` 原子写盘 | [MODULE_GUIDE.md](Documentation~/MODULE_GUIDE.md) |
| **Settings** | `ShellGF.Runtime` | 主/音乐/音效三项音量、开关、全屏/窗口、分辨率（`DisplayCatalog`）与语言设置；不可变 `UserSettings` 快照 + `Changed` 事件；`ISettingsStorage` 双端存储 | [SETTINGS_GUIDE.md](Documentation~/SETTINGS_GUIDE.md) |
| **Saving** | `ShellGF.Saving` | 总 SO（`SaveRoot`）组合多个子 SO（`SaveData`）整档保存；AES-256-CBC + HMAC-SHA256 加密认证；独立默认模板、`.bak` 备份恢复与 `QuarantineCorruptMain` 坏档隔离；`ISaveStorage` 双端存储 | [SAVE_GUIDE.md](Documentation~/SAVE_GUIDE.md) |
| **Resources** | `ShellGF.Resources` | 基于 Addressables 的 `IResourceLoader` / `ResourceModule`；支持 `ResourceLifetime.Scene` / `Persistent` 自动缓存释放与 `ResourceScope` 所有权管理 | [RESOURCE_GUIDE.md](Documentation~/RESOURCE_GUIDE.md) |
| **Configuration** | `ShellGF.Configuration` | 统一 UTF-8 JSON 配置目录：支持 Excel 导出的表格型 JSON（`Get<T>` / `TryGet` / `GetRowIds`）与任意嵌套结构化 JSON（`GetDocument<T>` / `GetRawJson`） | [CONFIG_GUIDE.md](Documentation~/CONFIG_GUIDE.md) |
| **Localization** | `ShellGF.Localization` | 基于字符串 Key 的多语言查询（`Get` / `Format`）与实时语言切换通知；缺译自动回退基准语言；配套独立 Excel 导表与多语言 Key/语种管理窗口 | [LOCALIZATION_GUIDE.md](Documentation~/LOCALIZATION_GUIDE.md) |
| **Audio** | `ShellGF.Audio` | BGM（循环、暂停/恢复、静音保留进度）与 SFX 音源池（`PlaySound` / `PlaySoundAsync` / `PlaySoundToEndAsync`）；支持每条音频独立混音音量、预加载、随场景释放与 WebGL 防爆音限幅 | [AUDIO_GUIDE.md](Documentation~/AUDIO_GUIDE.md) |
| **UI & Animation** | `ShellGF.UI` | 三层管理（`Panel` / `Window` / `Popup`）、Window 自动导航栈、CanvasGroup 缓存复用、原生 `Button` 固定反馈路由与可选 DOTween 统一开关/按钮动画、转场黑幕 | [UI_GUIDE.md](Documentation~/UI_GUIDE.md) / [UI_ANIMATION_GUIDE.md](Documentation~/UI_ANIMATION_GUIDE.md) |
| **Prompts** | `ShellGF.UI` | `PromptModule` 提供短提示（`ShowTip`）与确认框（`Confirm` / `ConfirmAsync`）独立 FIFO 队列，自动接入 Popup 层并在转场时安全清空 | [PROMPT_GUIDE.md](Documentation~/PROMPT_GUIDE.md) |
| **Pooling** | `ShellGF.Pooling` | 基于 `PoolKey` + `PoolCatalog` 的预制体对象池；支持 `PreloadAsync`、`SpawnAsync`、`Spawn`、`Return`、`ReleaseAsync` 与可选 `IPoolable` 生命周期回调 | [POOL_GUIDE.md](Documentation~/POOL_GUIDE.md) |
| **Scenes** | `ShellGF.Scenes` | 基于 `SceneKey` + `SceneCatalog`（拖拽 `SceneAsset` 自动同步路径）的原生 Single 场景加载、加载进度通知、同目标任务合并与场景附加 `ResourceScope` 管理 | [SCENE_GUIDE.md](Documentation~/SCENE_GUIDE.md) |
| **Editor & WebGL** | `ShellGF.Editor` | Catalog Inspector 与 Key 校验、`ShellGF → 工具 → Excel 导表 / 本地化 Excel 导表 / 一键替换字体`、只读存档 Inspector、`WebGLTouchGuardPostBuild` 构建加固 | [CATALOG_GUIDE.md](Documentation~/CATALOG_GUIDE.md) / [FONT_GUIDE.md](Documentation~/FONT_GUIDE.md) |

---

## 环境要求与依赖

- **Unity 版本**：`2022.3` 及以上（推荐 LTS）。
- **Unity 官方包**（写入 `package.json`，UPM 会自动解析）：
  - `com.unity.addressables` (`1.22.3+`)
  - `com.unity.nuget.newtonsoft-json` (`3.2.1+`)
  - `com.unity.textmeshpro` (`3.0.7+`)
  - `com.unity.ugui` (`1.0.0+`)
- **自动补装的前置 Git 依赖**：
  - **[UniTask](https://github.com/Cysharp/UniTask)** (`2.5.11+`)：首次通过单 URL 安装 ShellGF 时，内置引导器 `UniTaskDependencyBootstrap` 会零报错自动通过 UPM 补装 UniTask，无需手动配置第二个 URL；若处于离线环境也可通过菜单 `ShellGF → 工具 → 安装前置依赖 (UniTask)` 重试。
- **可选依赖**：
  - **免费版 DOTween**（若工程中安装了免费版 DOTween 并定义了 `DOTWEEN` 编译宏，UI 开关动画、按钮气泡动画与黑幕淡入淡出将自动生效，无需 DOTween Pro；未安装亦可正常编译运行）。

---

## 安装指南（UPM）

### 方式一：通过 Unity Package Manager 单个 Git URL 安装（推荐）

在 Unity 编辑器中打开 **Window → Package Manager → `+` → Add package from git URL...**，直接粘贴**这 1 个地址**即可：

```text
https://github.com/Carlos-Lai-Dev/ShellGF.git#v0.34.2
```

> Unity 会自动解析并安装 `Addressables`、`TextMeshPro`、`Newtonsoft.Json`、`uGUI` 这 4 个官方包；若目标项目尚未安装 `UniTask`，ShellGF 内置的依赖引导器会自动通过 UPM 补装 `UniTask` 并在完成后自动激活全部核心程序集（全程零红错）。

若更习惯直接编辑宿主项目的 `Packages/manifest.json`，也可手动写入：

```json
{
  "dependencies": {
    "com.shellgf.core": "https://github.com/Carlos-Lai-Dev/ShellGF.git#v0.34.2"
  }
}
```

### 导入内置起步示例（`Samples~ / StarterGame`）

本包内置了不到 **1 MB** 的轻量完整起步示例（包含 `GameApplication` 入口、10 个模块装配组件、`Game*Keys`、`MenuScene` / `GameScene`、7 个 UI 预制体与双语上拉选择框、Catalog SO、存档模板与 Excel/JSON 示例，无 44 MB 大字体及第三方插件依赖）：

1. 在 Unity 中打开 **Window → Package Manager**，选中 **ShellGF Core**，展开右侧 **Samples**，点击 **`StarterGame (Complete Sample)`** 的 **Import**。
2. 点击 Unity 顶部菜单 **ShellGF → 工具 → 初始化 StarterGame 示例**（自动登记示例预制体与音效的 Addressables、同步 `SceneCatalog` 与 Build Settings 场景、并自动补齐目标工程默认 TMP 字体）。
3. 打开导入目录中的 `Game/Scenes/MenuScene.unity` 点击 Play 即可运行体验全套菜单、设置、双语切换、暂停、存档与转场流程。

### 方式二：通过本地目录安装（多项目联调推荐）

若本机多个 Unity 项目共用同一份源码，直接在各项目的 `Packages/manifest.json` 中使用 `file:` 协议引用本地路径：

```json
{
  "dependencies": {
    "com.cysharp.unitask": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.11",
    "com.shellgf.core": "file:D:/UnityPackages/com.shellgf.core"
  }
}
```

> 使用本地 `file:` 路径时，包内代码可在编辑器中直接修改并实时生效；若通过 Git URL（只读缓存）安装，框架内的枚举编辑器会自动识别只读状态并给出提示，不会报错。

---

## 快速上手

### 1. 组装启动入口（Bootstrap）

1. 在业务层创建 `GameApplication : GameBootstrap`（跨场景常驻单例），并按需要为各个模块编写继承 `FrameworkModuleComponent` 的薄装配组件（或直接复用你项目的组件模板）。
2. 在启动场景中建立层级，按依赖顺序排列模块子节点（`GameBootstrap.Awake` 会按子节点顺序扫描并登记，关闭时自动反向释放）：

```text
GameBootstrap (GameApplication)
└─ Modules
   ├─ Settings       (SettingsComponent)
   ├─ Save           (SaveComponent)
   ├─ Resources      (ResourceComponent)
   ├─ Config         (ConfigComponent)
   ├─ Localization   (LocalizationComponent)
   ├─ Audio          (AudioComponent)
   ├─ UI             (UIComponent)
   ├─ Prompts        (PromptComponent)
   ├─ Pool           (PoolComponent)
   └─ Scenes         (SceneComponent)
```

### 2. 定义游戏层业务 Key 与 Catalog SO

在游戏程序集（如 `Game/Ids/`）中定义常量表，并在对应 Catalog SO（`UICatalog`、`AudioCatalog`、`PoolCatalog`、`SceneCatalog`）的 Inspector 中填写相同的字符串 Key 并拖入资源引用：

```csharp
using ShellGF.Runtime.Audio;
using ShellGF.Runtime.UI;
using ShellGF.Runtime.Scenes;

public static class GameUIKeys
{
    public static readonly UIKey MainMenuPanel = new UIKey("MainMenuPanel");
    public static readonly UIKey SettingsWindow = new UIKey("SettingsWindow");
    public static readonly UIKey TipPopup = new UIKey("TipPopup");
    public static readonly UIKey ConfirmationPopup = new UIKey("ConfirmationPopup");
}

public static class GameAudioKeys
{
    public static readonly AudioKey ButtonClick = new AudioKey("ButtonClick");
    public static readonly AudioKey MenuMusic = new AudioKey("MenuMusic");
}

public static class GameSceneKeys
{
    public static readonly SceneKey MenuScene = new SceneKey("MenuScene");
    public static readonly SceneKey GameScene = new SceneKey("GameScene");
}
```

### 3. 常用业务调用示例

```csharp
// 打开/关闭 UI（自动管理 Addressables 资源、Window 导航栈与缓存）
await ui.OpenAsync(GameUIKeys.SettingsWindow);
ui.Close(GameUIKeys.SettingsWindow);

// 短提示与异步确认框
prompts.ShowTip("SavedSuccess");
bool confirmed = await prompts.ConfirmAsync("ConfirmQuit");

// 播放音乐与音效
await audio.PlayMusicAsync(GameAudioKeys.MenuMusic);
audio.PlaySound(GameAudioKeys.ButtonClick);

// 预制体对象池（按需加载并复用）
GameObject bullet = await pool.SpawnAsync(GamePoolKeys.Bullet, spawnPos, Quaternion.identity);
pool.Return(bullet);

// 数值配置（Excel 表格型 JSON & 嵌套结构化 JSON）
int hp = configs.Get<int>("Enemies", "EnemyBasic", "health");
var chapters = configs.GetDocument<ChapterConfigDocument>("Chapters");

// 多语言查询与格式化
string title = localization.Get("StartGame");
string msg = localization.Format("LevelProgress", current, total);

// 手动加载任意 Addressables 资源（默认随场景卸载自动释放）
Sprite icon = await resources.LoadAsync<Sprite>(iconReference);

// 用户设置与加密整档
settings.SetMusicVolume(0.7f);
settings.Save();
saves.Save();
```

### 4. 自定义扩展模块

只需实现 `IFrameworkModule`（需要逐帧更新则额外实现 `IFrameworkUpdateModule`），再挂一个继承 `FrameworkModuleComponent` 的组件到 `GameBootstrap/Modules` 下即可自动纳入生命周期管理：

```csharp
using Cysharp.Threading.Tasks;
using ShellGF.Runtime.Core;

public sealed class TimerModule : IFrameworkModule, IFrameworkUpdateModule
{
    public float ElapsedUnscaled { get; private set; }

    public UniTask InitializeAsync() => UniTask.CompletedTask;

    public void OnUpdate(float deltaTime, float unscaledDeltaTime)
    {
        ElapsedUnscaled += unscaledDeltaTime;
    }

    public UniTask ShutdownAsync() => UniTask.CompletedTask;
}
```

---

## 包目录结构

```text
com.shellgf.core/
├── package.json                 # UPM 包清单与 Unity 官方依赖
├── README.md                    # 框架总览与使用文档
├── CHANGELOG.md                 # 版本更新记录
├── Runtime/                     # 核心运行时代码（9 个按模块拆分的 .asmdef）
│   ├── Core/                    # FrameworkHost / IFrameworkModule / AtomicFile
│   ├── Bootstrap/               # GameBootstrap / FrameworkModuleComponent
│   ├── Settings/                # SettingsModule / ISettingsStorage / DisplayCatalog
│   ├── Resources/               # IResourceLoader / ResourceModule / ResourceScope
│   ├── Configuration/           # ConfigModule / ConfigCatalog / ConfigJsonCodec
│   ├── Localization/            # LocalizationModule / LocalizationCatalog
│   ├── Audio/                   # AudioModule / AudioCatalog / AudioWebGLVisibilityBridge
│   ├── UI/                      # UIModule / UIPanel / UIRoot / PromptModule
│   ├── Pooling/                 # ObjectPoolModule / PoolCatalog / IPoolable
│   ├── Scenes/                  # SceneModule / SceneCatalog / SceneReference
│   └── Saving/                  # SaveModule / SaveRoot / SaveData / SaveCipher / ISaveStorage
├── Editor/                      # 编辑器工具（ShellGF.Editor.asmdef）
│   ├── Catalogs/                # KeyCatalogInspector / CatalogKeyDrawer / EnumSourceWriter
│   ├── Configuration/           # Excel 导表窗口与配置表编辑器
│   ├── Excel/                   # 轻量无 Office 依赖的 .xlsx 读写器
│   ├── Localization/            # 本地化 Excel 导表、Key/语种维护窗口
│   ├── Saving/                  # 运行时只读存档 Inspector
│   ├── Scenes/                  # SceneReference PropertyDrawer
│   ├── UI/                      # 批量替换字体窗口
│   └── WebGL/                   # WebGLTouchGuardPostBuild 构建前后处理器
├── Plugins/
│   └── WebGL/
│       └── ShellGFWebAudioVisibility.jslib
├── Samples~/
│   └── StarterGame/             # 可在 Package Manager 一键导入的完整轻量起步示例（< 1 MB）
└── Documentation~/              # 各模块详细使用指南（带 ~ 后缀，不占用 Unity 导入开销）
```

---

## 模块详细文档

- [模块组装与生命周期 (MODULE_GUIDE.md)](Documentation~/MODULE_GUIDE.md)
- [目录 SO 与 Key 映射规范 (CATALOG_GUIDE.md)](Documentation~/CATALOG_GUIDE.md)
- [设置模块 (SETTINGS_GUIDE.md)](Documentation~/SETTINGS_GUIDE.md)
- [存档模块 (SAVE_GUIDE.md)](Documentation~/SAVE_GUIDE.md)
- [资源管理与所有权 (RESOURCE_GUIDE.md)](Documentation~/RESOURCE_GUIDE.md)
- [通用 JSON 数值配置 (CONFIG_GUIDE.md)](Documentation~/CONFIG_GUIDE.md)
- [多语言本地化 (LOCALIZATION_GUIDE.md)](Documentation~/LOCALIZATION_GUIDE.md)
- [音频与 WebGL 适配 (AUDIO_GUIDE.md)](Documentation~/AUDIO_GUIDE.md)
- [UI 分层与面板规范 (UI_GUIDE.md)](Documentation~/UI_GUIDE.md)
- [UI 统一开关与按钮动画 (UI_ANIMATION_GUIDE.md)](Documentation~/UI_ANIMATION_GUIDE.md)
- [通用短提示与确认队列 (PROMPT_GUIDE.md)](Documentation~/PROMPT_GUIDE.md)
- [预制体对象池 (POOL_GUIDE.md)](Documentation~/POOL_GUIDE.md)
- [场景切换与转场 (SCENE_GUIDE.md)](Documentation~/SCENE_GUIDE.md)
- [批量替换字体工具 (FONT_GUIDE.md)](Documentation~/FONT_GUIDE.md)
- [完整更新日志 (CHANGELOG.md)](CHANGELOG.md)

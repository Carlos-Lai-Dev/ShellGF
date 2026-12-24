# 项目开发规范

开发前阅读并遵循 `Assets/ShellGF/README/README.md` 中的设计原则和实现标准；模块分工见 `Assets/ShellGF/README/MODULE_GUIDE.md`。

后续新增、修改和重构以高内聚、低耦合、职责清晰及 SOLID 为依据，不以减少脚本数量作为架构决策的主要理由。按实际变化和测试需求抽象，避免机械增加接口或层次。

类名包含所属模块或领域前缀，私有嵌套类型也适用；避免单独使用 `Entry`、`Instance`、`Request` 等笼统名称，例如使用 `UIRuntimeEntry`、`PoolInstance`、`PromptRequest`。

每个模块都必须有简洁的 Markdown 使用文档，统一放在 `Assets/ShellGF/README`，沿用 `…_GUIDE.md` 命名。新增模块时同步添加文档，修改用法时同步更新；主要记录配置、常用代码和必要的生命周期说明，避免重复展开内部实现。在 README 和 MODULE_GUIDE 中维护入口。

默认只做代码及必要资产检查，不主动编译、运行测试或进入 Play Mode。用户后续明确指令优先。

与 Unity Editor 通信（查询控制台、状态、场景/资产操作、编译或测试等）统一使用 Unity True CLI（`C:\Users\Zeeb\.codex\skills\unity-true-cli\runtime\windows-x64\unity.exe command --project-path 'D:\UnityProjects\ShellGF' ... --json`，先通过 `--tags` / `--tag` 发现命令再调用），不使用其他 Unity 自动化通道。

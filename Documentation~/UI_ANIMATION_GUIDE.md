# UI 动画与转场黑幕（免费版 DOTween）

ShellGF 的 UI 开关动画、原生按钮点击气泡反馈与切场景黑幕淡入淡出均直接基于**免费版 DOTween**（`DG.Tweening.DOTween.To`）实现，**无需购买或安装 DOTween Pro**，也无需向任何面板或按钮挂载动画组件。

## 启用方式

1. 在目标 Unity 工程中安装免费版 **DOTween**（Asset Store 免费版即可），并在 DOTween Utility Panel 点击 **Setup DOTween...**。
2. 确保工程 Scripting Define Symbols 包含 `DOTWEEN` 宏（或在安装了 DOTween 后手动添加 `DOTWEEN`）。
3. 未安装 DOTween 时，所有动画调用都会静默跳过，面板、按钮和切场景依然正常立即可用，零编译报错。

## 配置位置（`UIRoot.prefab`）

选中 `UIRoot` 预制体根节点，直接在 Inspector 中调整以下参数即可全局生效：

- **统一 UI 动画**
  - `Enable Panel Transition`：是否启用面板打开/关闭的淡入淡出与弹性缩放。
  - `Open Duration` / `Close Duration`：打开与关闭动画时长（秒）；设为 `0` 表示无动画立即完成。
  - `Opening Alpha`：面板开始淡入时的初始透明度（默认 `0`）。
  - `Enable Button Bubble`：是否启用原生 `Button` 点击时的统一 Yoyo 气泡缩放。
  - `Button Scale` / `Button Half Duration`：按钮放大倍率（默认 `1.12`）与单程时长（默认 `0.1s`）。
- **场景黑幕**
  - `Fade Group`：全屏黑幕节点的 `CanvasGroup`。
  - `Fade Out Duration` / `Fade In Duration`：转场黑幕淡出（默认 `0.25s`）与淡入（默认 `0.3s`）时长。

## 生命周期特性

- 所有 UI 与黑幕动画均使用 `SetUpdate(true)`，因此在打开暂停窗口将 `Time.timeScale = 0` 后，按钮气泡和窗口关闭动画仍会流畅播放。
- 按钮点击期间会自动临时锁定当前面板 `CanvasGroup.interactable`，待按钮气泡动画与音效完成后再执行原业务 `onClick` 回调，防止双击连点。
- 若在动画播放中途关闭或销毁面板，框架会自动 `Kill` 对应 Tween 并还原原始缩放姿态，不会留下缩放偏移。

# UI 使用

## 配置界面

1. UI 预制体上的脚本继承 GameUIBase，按钮使用原生 Button；根节点配置 Canvas、CanvasGroup 和 GraphicRaycaster。
2. 预制体登记到 Addressables，再添加到 `Configs/UICatalog.asset`。
3. 选择显示层级和保留期限，保存映射。

Panel 是菜单、HUD 等常驻面板；Window 是设置等窗口；Popup 是上层提示。
菜单和窗口使用黑底白字，浮动窗口、提示和按钮带细白色外轮廓；按钮有黑色背景，悬浮时显示灰底。
白色边框使用 `Textures/UI/Border.png` 的九宫格 Image，关闭 Fill Center；面板边框位于 Card/Border，避免用 Outline 复制实心背景导致淡入淡出发白。
Game 界面透明，只保留右上角暂停按钮，不遮挡游戏画面；不保留标语、占位说明和阴影。
窗口只显示必要标题、控件和操作，设置与语言窗口不显示保存等提示文字。
脚本、预制体和 `GameUIKeys` 常量同名，后缀对应层级：MainMenuPanel、SettingsWindow、TipPopup。
打开子 Window 会收起上一层，关闭后自动返回。短提示和确认框在 Popup 层分别排队，见 [PROMPT_GUIDE.md](PROMPT_GUIDE.md)。

## Canvas 约定

普通面板、Window 和 Popup 的预制体根节点统一配置 Canvas、CanvasGroup 和 GraphicRaycaster，不额外配置 CanvasScaler；缩放和屏幕适配沿用 UIRoot。Canvas 关闭 Override Sorting，Sort Order 设为 0，开启 Vertex Color Always In Gamma Color Space，并启用 TexCoord1 通道供文本使用。前后关系仍由 UIRoot 的 Panel / Window / Popup 层级及同层物体顺序决定，不手填各面板深度。

Panel / Window / Popup 分组节点只使用 RectTransform，不添加 Canvas。UIRoot 根画布、Fade 黑幕和 AnimationPreview 预览画布保留。UIPanel 的组件要求用于编辑器挂载时补齐依赖，现有预制体也应直接保存这些组件。
纯展示的 TipPopup 保留禁用的 GraphicRaycaster，文字和图片关闭 Raycast Target，保持点击穿透。
每个面板作为独立的渲染批次边界，面板内部仍可合批，面板之间不合批；按钮和普通文本节点不再单独拆 Canvas。

## 游戏暂停

Game 界面右上角的“暂停”打开 `PauseWindow`，游戏时间倍率设为 0。
“继续游戏”关闭窗口并恢复原来的时间倍率；“返回主界面”确认后切换菜单，取消则保持暂停。
暂停时背景音乐也暂停，继续游戏后从原位置播放；窗口关闭、释放或销毁时恢复时间和本窗口暂停的音乐。
UI 动画和按钮音效仍可用；返回主界面时改为播放菜单音乐。
位置和样式编辑 `GameplayPanel.prefab` 与 `PauseWindow.prefab`；暂停窗口登记在 Window 层，随场景释放。

## 加载提示

启动和转场仅使用 `UIRoot.prefab/Fade` 黑幕，不显示加载文字或进度条。
首次进入菜单时黑幕默认全黑，菜单 UI 和音乐准备完成后淡入；后续转场先淡出，再加载场景、准备 UI 和音乐，最后淡入。加载失败时解除遮挡和输入锁，异常直接报告。不增加 UI 层级或独立加载场景。

转场入口调用 UI.PrepareForSceneChangeAsync：先通知提示模块取消请求，再淡出并等待黑幕显示；一次遍历关闭常驻界面、释放场景界面并清空导航。
并发切场或面板过渡期间应成对调用 `UI.PushInputLock()` / `UI.PopInputLock()`（引用计数输入锁），避免直接覆写 `UI.InputEnabled` 造成互相覆盖或输入永久锁定。

## 打开和关闭

框架启动后调用：

```csharp
var ui = GameApplication.Instance.UI;
ui.Open(GameUIKeys.SettingsWindow);    // 打开
ui.Close(GameUIKeys.SettingsWindow);   // 隐藏，保留缓存
ui.Release(GameUIKeys.SettingsWindow); // 销毁并释放资源
```

需要等界面准备好时，用 await ui.OpenAsync(...)，放在 async 方法中。
同一 `UIKey` 只保留一个实例。转场会清理“随场景释放”的缓存。
正常业务只负责打开、关闭界面，不需要逐次调用 Release 或 Dispose。Lifetime 对应的自动清理时机见 [RESOURCE_GUIDE.md](RESOURCE_GUIDE.md)。

## 按钮写法

在面板脚本中成对添加、移除监听：

```csharp
protected override void OnOpened() => returnButton.onClick.AddListener(ReturnToMenu);
protected override void OnClosed() => returnButton.onClick.RemoveListener(ReturnToMenu);
private void ReturnToMenu() => Game.SwitchScene(GameSceneKeys.MenuScene);
```

框架会先播放按钮动画和音效，再执行回调，不用业务代码手动等待。
界面关闭使用 CanvasGroup 隐藏，不会触发 OnDisable；关闭清理放在 OnClosed。
面板不提供 Inspector 打开、关闭事件；界面刷新与业务清理通过 OnOpened / OnClosed 实现。
动画在 UIRoot 配置，见 [UI_ANIMATION_GUIDE.md](UI_ANIMATION_GUIDE.md)。

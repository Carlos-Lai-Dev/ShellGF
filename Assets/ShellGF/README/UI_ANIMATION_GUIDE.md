# UI 动画配置

## 在哪里改

打开 `Prefabs/UI/UIRoot.prefab`，在根组件中设置：

- Opening Animation：界面打开动画。
- Closing Animation：界面关闭动画。
- Button Animation：按钮点击动画。
- Opening Alpha：打开动画开始时的透明度。

动画引用留空就跳过。共用动画只在 UIRoot 配置，不需要给每个按钮重复挂组件。

## 修改和预览

1. 在 AnimationPreview 下找到 PanelPreview 或 ButtonPreview。
2. 在 DOTween Animation 中调整时长、缓动和目标值。
3. 关闭 AutoGenerate、AutoPlay，启用 Independent Update，循环次数设为有限次。
4. 用 DOTween 的 Preview Controls 预览，结束后 Stop。

预览淡入前将 Alpha 设为 0，淡出前设为 1，按钮缩放预览前设为 1。
预览节点只在编辑器使用，运行时自动隐藏。

面板和按钮的边框使用空心九宫格 Image（Sliced、关闭 Fill Center），不要在实心背景上添加白色 Outline，避免透明度动画中出现整块发白。

## 实际播放

打开、关闭和点击时由框架自动播放，不用手动绑定播放或完成回调。
按钮动画和音效同时开始，全部结束后才执行按钮业务。
动画按完成或中断回调结束，不设置超时，也不会因播放时间过长自动释放窗口。

DOTween Animation 保持可选反射接入。固定布尔参数只装箱一次，CreateTween 复用只读参数数组；不重定向目标时跳过模板快照读取。反射读取布尔、整数等字段仍可能装箱，创建 Tween 和回调对象也有分配，不应把整个播放流程视为零 GC。

场景黑幕在 UIRoot/Fade 上单独配置：Fade Out 变黑，Fade In 恢复画面。
首次进入菜单时黑幕默认全黑，UI 和音乐准备完成后播放 Fade In；后续转场先播放 Fade Out，准备完成后播放 Fade In。不显示加载文字或进度条。LoadingRoot 是加载中界面的临时父节点。

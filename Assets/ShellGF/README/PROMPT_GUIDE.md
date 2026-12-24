# 通用提示

提示使用现有 Popup 层，不需要新增层级。框架就绪后调用：

```csharp
var game = GameApplication.Instance;
game.Prompts.ShowTip("NoticeSaved");               // 短提示
game.Prompts.Confirm("NoticeRestart", game.NewGame); // 确定后调用普通方法
```

需要等待结果时用 ConfirmAsync，确定返回 true，取消或转场返回 false。
文本参数和本地化一样传入；新文案先在 LocalizationCatalog 中添加 Key。
数值经 params object[] 传入时会装箱；请求保存原参数，显示及切换语言刷新时复用，不重新打包。该接口用于事件触发的提示，不应在 Update 中持续提交。

`PromptModule` 和 `IPromptView` 位于 `Runtime/UI`，命名空间为 `ShellGF.Runtime.UI`，与 UIModule 同属 ShellGF.UI 程序集。`PromptComponent` 仍在 `Game/Modules`，初始化顺序保持 UI → 提示，关闭时反向执行。

队列通过 UIModule 打开界面，再调用 IPromptView.Present 交付文案和结果；Game/UI 下的 TipPopup、ConfirmationPopup 实现该接口，分别在超时或用户选择时完成结果。提示模块只管理排队和清理，界面继续负责本地化、外观与按钮反馈。

## 显示规则

- 短提示自动消失，不挡输入；显示时间在 TipPopup 预制体的 Duration 修改。
- 确认框等待确定或取消，遮住下层界面，按钮沿用统一动画和音效。
- 两类提示分别排队，每类一次显示一条；确认框显示在短提示上方。
- 转场、批量关闭或退出会清空提示，未完成的确认不会执行业务。

关闭动画完成后才显示下一条。转场锁定输入期间不接收新提示，确认直接返回 false。
Clear 取消请求并关闭提示，已加载实例留作缓存；转场由 UI 按 Lifetime 释放，常驻项保留，框架关闭时全部释放。

## 修改外观

编辑 `Prefabs/UI/TipPopup.prefab` 和 `Prefabs/UI/ConfirmationPopup.prefab`。
它们已登记到 UICatalog 和 Addressables，保留期限为随场景释放。

退出游戏、返回菜单已接入确认；设置和语言窗口返回时自动保存，不显示保存提示。

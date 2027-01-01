# 音频使用

## 配置

选中 `Configs/AudioCatalog.asset`，填写音频 Key（如 `ButtonClick`、`MenuMusic`、`GameMusic`）并拖入已登记到 Addressables 的音频；业务代码通过 `GameAudioKeys` 常量表传入 `AudioKey`。

- Preload：启动后后台异步预热（不阻塞框架启动与首屏显示）；WebGL 端延后至首次交互按需加载解码，避免移动 WebView 手势前解码失败/挂起。
- Lifetime：选择随场景释放，或常驻缓存。
- ButtonClick：统一按钮音效；MenuMusic、GameMusic：菜单和游戏音乐。

## 常用代码

框架启动后使用；带 await 的代码放在 async 方法中。

```csharp
var audio = GameApplication.Instance.Audio;
await audio.PlaySoundAsync(GameAudioKeys.ButtonClick); // 加载并开始播放
await audio.PlayMusicAsync(GameAudioKeys.GameMusic);   // 播放循环音乐
audio.PauseMusic();  // 暂停背景音乐，保留播放位置
audio.ResumeMusic(); // 从暂停位置继续
audio.StopMusic();
audio.StopSounds();
```

等待音效播完，用 PlaySoundToEndAsync。
不带 Async 的 PlaySound、PlayMusic 要求音频已提前加载。
播放结束检测和音源回收由 FrameworkHost 统一逐帧调用 OnUpdate，业务不用自己轮询；游戏暂停时也会继续检测按钮音效。

## 音量和清理

音量、音乐及音效开关由 Settings 管理，修改后立即生效。
禁用音乐会静音并保留播放位置。
暂停窗口会真正暂停背景音乐（即使音乐仍处于 `PlayMusicAsync` 异步加载中也会在就绪后自动保持暂停），继续游戏时恢复；按钮音效仍正常播放。`PlaySoundToEndAsync` 在模块未初始化或音效关闭时安全返回。
应用失焦或切后台时，`GameApplication` 会自动静音 `AudioListener`；WebGL 平台同时由 `AudioWebGLVisibilityBridge` 与 `Plugins/WebGL/ShellGFWebAudioVisibility.jslib` 监听浏览器 `visibilitychange` / `pagehide` / `pageshow` 挂起和恢复 WebAudio。

停止播放仍保留缓存。转场清理“随场景释放”的音频，“常驻”保留到退出框架。
播放音频不需要配套手动释放 Clip；音源由模块自动回收，资源按 Lifetime 清理。完整规则见 [RESOURCE_GUIDE.md](RESOURCE_GUIDE.md)。
更换音频文件只改 Catalog；按钮动画与点击音效会由 GameUIBase 统一处理。

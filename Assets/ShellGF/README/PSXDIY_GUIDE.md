# PSX 原版风格：场景与导出

这是独立于 ShellGF 生命周期的 URP 视觉插件，不需要在 GameBootstrap 注册。当前只保留原版 PSX 风格，模式开关、备用参数和旧合并入口已移除；目录、菜单和包名沿用 PSXDIY。

## 使用入口

- 包：`outputs/PSXDIY-WithDemo.unitypackage`，包含插件与完整 Demo。
- 配置：**Tools > PSX DIY > Setup**，选择相机 Renderer，添加像素化、色阶、抖色、雾四个独立 Feature，并绑定 Volume。
- 相机：开启 Post Processing，Volume Layer Mask 包含 Volume 所在层。
- 参数：每项独立组件只有本项设置与 Enable Effect / Intensity；勾选左侧小框后调节。中文 Tooltip 直接说明调大、调小后的变化。
- 演示：**Tools > PSX DIY > Open Demo Scene** 打开 `Assets/PSXDIY/Demo/Psx_PBR.unity`。入口先处理未保存场景，然后设置 Gamma、为当前质量档指定随包参考 Pipeline，并配置演示相机。导入本身不修改项目设置。
- 预设：`Assets/PSXDIY/Presets/Default.asset` 和 `Assets/PSXDIY/Demo/Settings/PSXDemoVolume.asset`；两者均提供四个组件，并保留原版数值。默认像素网格 512×256，Demo 使用自己的已保存网格。

## 风格与材质

固定顺序为雾 → 像素化 → 色阶 → 点阵，位于 URP 内置后处理之前。颜色量化除数 12、点阵阈值 6、Scale=2、Strength=1、Pattern=2；原工程全屏基线为 16 / 10，当前值用于补偿普通 Lit 缺少逐材质色阶的外观差异。

物体保持 URP/Lit，Base Color 白色、Metallic=0、Environment Reflections 关闭。佛像 / 岩石 / 地面光滑度 0.4 / 0.212 / 0.25。主贴图引用 PixelGrid，分别为 512 / 256 / 256 的 Point、Repeat、无 mipmap 纹理；替换原图后需重新生成。

本次清理的是插件的备用算法和未使用的可选物体 Shader，原版全屏计算公式、物体材质和纹理不变。顶点抖动、仿射 UV 与原版特殊光照不在普通 Lit 全屏效果的复现范围内。材质映射见 [Demo 说明](../../PSXDIY/Demo/README.md)。

## 代码、原理与导出

效果代码位于 `Runtime/Effects/Pixelation`、`ColorPrecision`、`Dithering`、`Fog`；公共流程在 `Runtime/Common`。`Runtime/Compatibility` 仅保留旧 URP 绘制接口；编辑器工具在 `Editor/Setup`、`Inspectors`、`Compatibility`。

每个 Render Feature 的原理和性能见 [原理说明](../../PSXDIY/RENDER_FEATURE_GUIDE.md)，配置与旧文件清理见 [插件说明](../../PSXDIY/README.md)。使用 **Tools > PSX DIY > Export unitypackage** 更新包，导出整个 `Assets/PSXDIY`，不包含 ShellGF、ProjectSettings 或安装的 URP 包。

本次只进行代码、资产及包内容检查，没有主动请求额外编译、运行测试或进入 Play Mode；不自动保存当前场景。实际兼容范围见 [兼容说明](../../PSXDIY/COMPATIBILITY.md)。

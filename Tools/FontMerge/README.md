# 重建两份合并字体

游戏直接使用 Assets/ShellGF/Fonts 中已经生成的 CartoonCJK.ttf 与 PixelCJK.ttf。它们是各自独立的 TrueType 文件，不需要安装这些构建工具，也不依赖额外字体。

build_fonts.py 选择每个 Unicode 码点的唯一来源，统一 em 尺度，展开组件，将 CFF 曲线转换成 TrueType 二次曲线，合并字符映射、轮廓和水平度量。卡通日文/韩文字形的描边字重补偿烘焙到轮廓中，运行时没有分字体字重或 Fallback Font Asset。输出使用新的 ShellGF Cartoon CJK / ShellGF Pixel CJK 家族名并保留上游作者与 OFL 声明。

字形优先级：

- 卡通：ZCOOL KuaiLe → Yomogi → Gamja Flower → Noto Sans CJK SC → Liberation Sans。
- 像素：Fusion Pixel 12px proportional zh-Hans → Unifont BMP，仅补目标字符范围。

源文件只用于离线构建，不保留在 Assets 中。当前构建输入的临时副本位于 Temp/FontMergeInputs；清理 Temp 后，可从字体目录中 Licenses/NOTICE 与以下官方来源重新准备，并按 Fonts/MergeReport.json 校验 SHA-256：

| 输入文件名 | 官方来源 |
| --- | --- |
| cartoon-cn.ttf | Google Fonts ofl/zcoolkuaile/ZCOOLKuaiLe-Regular.ttf |
| cartoon-jp.ttf | Google Fonts ofl/yomogi/Yomogi-Regular.ttf |
| cartoon-kr.ttf | Google Fonts ofl/gamjaflower/GamjaFlower-Regular.ttf |
| cartoon-cjk.otf | notofonts/noto-cjk Sans/OTF/SimplifiedChinese/NotoSansCJKsc-Regular.otf |
| latin.ttf | TMP Essential Resources 的 LiberationSans.ttf，许可副本已保留 |
| pixel.ttf | TakWolf/fusion-pixel-font 2026.10.25 的 12px proportional TTF 发布包，选择 zh_hans 文件 |
| pixel-bmp.otf | GNU Unifont 18.0.01 的标准 OTF |

依赖安装到项目临时目录，避免改变全局 Python 环境：

```powershell
python -m pip install --target Temp/FontMergeDeps fonttools freetype-py
python Tools/FontMerge/build_fonts.py
```

报告中的输出路径以当前 Cartoon / Pixel 目录为准；第一次迁移的报告可能记录构建时旧目录路径，哈希和字形检查结果不受目录迁移影响。

重新生成源字体后，需要使用 Unity 原生 API 清空并重建两个 TMP 资产的动态图集及字形缓存，保持它们的 GUID 和材质引用。不要手写修改 .asset 序列化文件，也不要恢复已经删除的备用字库。

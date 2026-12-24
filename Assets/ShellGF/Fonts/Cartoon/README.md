# 卡通四语字体：CartoonCJK

CartoonCJK.ttf 是一份已经物理合并字形的独立字体，包含中文、英文、日文和韩文所需的常用字符。CartoonCJK.asset 是对应的单一 TMP 字体资产，Fallback Font Assets 为空，不再使用分语言字体或备用链。

## 使用

1. TMP Font Asset 选择 CartoonCJK.asset，Material Preset 选择 CartoonCJK_Outline.mat。
2. 同一文字对象直接输入中英日韩，字体不随语言切换。
3. 原有 UI 和默认 TMP 字体继续引用同一 GUID，改名与目录迁移已保留引用；现有动画配置继续使用。

## 文件

- CartoonCJK.ttf：唯一的运行时源字体，内部家族名 ShellGF Cartoon CJK。
- CartoonCJK.asset：Dynamic SDF，采样 72，Padding 10，2048×2048，多图集。
- CartoonCJK_Outline.mat：原有黑色描边材质，Outline Width 0.24。
- FourLanguagePreview.prefab / .png：和像素字体的四语对比。
- OFL.txt、Licenses、NOTICE.txt：上游作者、许可和派生修改声明。

主字体轮廓来自快乐体；缺少的字形离线合入 Yomogi、Gamja Flower、Noto CJK 与少量 Liberation Sans 字形。日文和韩文的细笔画补偿已烘焙到轮廓，不依赖额外材质或字体资产。所有来源不是同一个作者设计，字形风格会有差异。

合并文件含 40,487 个码点映射、40,469 个 glyph。四语字符集检查：ASCII 95、GB2312 加 ASCII 7,540、Shift-JIS 加基本假名 7,044、KS X 1001 加全部现代韩文音节 17,142，缺字均为 0。完整数据、源文件和输出哈希见 ../MergeReport.json。

只预热界面和预览文本，其余字符从这一份 TTF 动态加入图集。多张图集页仍属于同一个字体，不是额外语言字体。源 TTF 需要保留，不能因已生成 TMP 资产而删除。

统一字符映射意味着每个汉字采用一个默认字形，不再按地区选择不同写法。本包不增加自动翻译、复杂排版或全部 Unicode 支持。合并保留字形和度量，不移植上游完整 OpenType 地区替换与高级布局表。

已通过 Unity 原生字体读取、无备用链的四语样句检查和实际 TMP 编辑器渲染。未进入 Play Mode 或构建 Player。

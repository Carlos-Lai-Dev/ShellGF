# 像素四语字体：PixelCJK

PixelCJK.ttf 是一份已经物理合并字形的独立字体；PixelCJK.asset 是唯一对应的 TMP 字体资产。中英日韩在同一份字体内，Fallback Font Assets 为空，已删除 JP、KR、TC 分支和 Unifont 备用资产。

## 使用

1. TMP Font Asset 选择 PixelCJK.asset，使用它自带的 Material；也可以把 PixelText.prefab 放入 Canvas。
2. 字号优先使用 12、24、36、48 等整数倍，物体缩放保持 1，尽量对齐屏幕像素。
3. 四语对比预览位于 ../Cartoon/FourLanguagePreview.prefab 和 .png。

字体以 Fusion Pixel 12px 为主要字形，所需补充字符已从 Unifont BMP 离线合入，内部家族名 ShellGF Pixel CJK。共 44,852 个码点映射、44,284 个 glyph。ASCII、GB2312、Shift-JIS/假名、KS X 1001/现代韩文音节的检查均无缺字，见 ../MergeReport.json。

RASTER 采样尺寸 12、Padding 2、2048×2048 Dynamic 多图集。PixelText.shader 在纹素中心采样，保留点阵边缘，也适用于后续新增图集页。它不使用卡通字体的 SDF 描边材质。

只保留这一份源 TTF，动态增加新字符不需要其他字体。多个图集纹理仍属于同一字体。来自 16px 字库的补充轮廓已统一尺度，部分细节在小字号下会与原生 12px 字形不同；窗口和 Canvas 的非整数缩放也可能产生像素宽度不均。

本包当前支持目标为中文、英文、日文、韩文，不承诺旧字库的所有其他语言或补充平面字符。统一字形不按地区更换汉字写法，不提供复杂文字布局或彩色 Emoji 组合支持。

许可证、原作者与合并修改说明位于 Licenses 和 NOTICE.txt，派生字体按 OFL 1.1 使用。已进行原生字体读取、无备用链的四语样句检查及 TMP 静态渲染，未进入 Play Mode 或构建 Player。

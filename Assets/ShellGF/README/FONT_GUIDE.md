# 批量替换字体

1. 打开菜单 `ShellGF → 工具 → 一键替换字体`。
2. 项目目录默认 Assets，可改为自己的 UI 目录。
3. 拖入“目标 TMP 字体”：选择 TMP 字体 .asset，不是 .ttf。
4. 需要描边等效果时，再拖入该字体的 Material Preset。
5. 点击“一键替换字体”。可先点“扫描文本使用情况”查看数量。

例如：TMP 字体选 CartoonCJK.asset，材质选 CartoonCJK_Outline.mat。
旧版 Text / TextMesh 使用单独的 .ttf / .otf 字体字段；留空则不替换。
只有 .ttf / .otf 时，可先用 Window → TextMeshPro → Font Asset Creator 生成 TMP 字体资产。

工具处理所选目录的预制体、场景和未启用文本，保留字号、颜色、对齐及粗体等设置。
修改预制体和未打开的场景后自动保存；已打开的场景或预制体保留为待保存状态，可撤销后再决定保存。
“设为 TMP 默认字体”让之后新增的 TMP 文本使用所选字体。
退出 Play 后操作；替换结果会显示在工具窗口下方。

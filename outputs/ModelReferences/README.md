# 室内模型下载清单

整理日期：2026-11-11。模型包位于本目录，没有导入 Unity 工程，也没有修改模型或图片。

以下 ZIP 是从公开资源中提取模型和配套贴图后重新打包的结果，大小按 1 MB = 1,000,000 字节计算；不等于原仓库 ZIP 大小。原作者、授权和文件校验信息保留在各包中。

| 资源 | 内容 | 格式 | 实测 ZIP 大小 | 下载 |
| --- | --- | --- | --- | --- |
| [PSX Apartment Kit Free](https://github.com/Spyridon-Pikoulas/godot-psx-apartment-kit-free) | 15 个公寓模块，模型、atlas.png；CC BY 4.0 | GLB | 255,168 字节 / 0.255 MB | [仅模型包](PSX-Apartment-ModelsOnly.zip) |
| [PSX Hospital Kit Free](https://github.com/Spyridon-Pikoulas/godot-psx-hospital-kit-free) | 15 个医院模块，模型、atlas.png；CC BY 4.0 | GLB | 191,786 字节 / 0.192 MB | [仅模型包](PSX-Hospital-ModelsOnly.zip) |
| [Kenney Furniture Kit / GitHub GLB 整理库](https://github.com/Hidencod/tge-assets) | 140 个家具；CC0 | GLB | 507,056 字节 / 0.507 MB | [仅家具包](Kenney-Furniture-140-GLB.zip) |
| [Poly Haven Arm Chair 01](https://polyhaven.com/a/ArmChair_01) | 1 把古典扶手椅、配套 1K 基色 / 金属度 / 法线 / 粗糙度；CC0 | FBX | 2,544,591 字节 / 2.545 MB | [仅模型与 1K 贴图](PolyHaven-ArmChair01-FBX-1K.zip) |

公寓与医院原仓库实际只有 GLB；未发现 FBX / OBJ。模型及 atlas 依赖原 Godot 材质的顶点色设置，不能保证直接换成 URP/Lit 就得到相同外观，具体配置已写进包内说明。GLB 需要项目具备对应的导入流程。

公寓 / 医院需按 CC BY 4.0 署名：

- `PSX Apartment Kit Free by heyheythere - https://heyheythere.itch.io/psx-apartment-kit-free - CC BY 4.0`
- `PSX Hospital Kit Free by heyheythere - https://heyheythere.itch.io/psx-hospital-kit-free - CC BY 4.0`

作者网页提供在线模型预览：[公寓](https://heyheythere.itch.io/psx-apartment-kit-free)、[医院](https://heyheythere.itch.io/psx-hospital-kit-free)。

## 不打包、直接下单个模型

GitHub 模型库的公开分发地址，文件已实际下载并与源目录大小核对：

- [普通椅子 chair.glb](https://hidencod.github.io/tge-assets/packs/furniture-kit/chair.glb)：10,756 字节。
- [双人床 beddouble.glb](https://hidencod.github.io/tge-assets/packs/furniture-kit/beddouble.glb)：23,368 字节。
- [办公椅 chairdesk.glb](https://hidencod.github.io/tge-assets/packs/furniture-kit/chairdesk.glb)：39,016 字节。

来源目录：[catalog.json](https://hidencod.github.io/tge-assets/catalog.json)。原作者：[Kenney Furniture Kit](https://kenney.nl/assets/furniture-kit)。

## 其他网站的免费资源

下列大小来自作者页面显示，未自行下载测量，也不表示压缩包只含模型。付费完整版与免费样例分开列出。

| 免费资源页面 | 内容 / 格式 | 作者标注的下载大小 | 授权 |
| --- | --- | --- | --- |
| [PSX Modular House Interior Pack](https://dissonantvoid.itch.io/psx-retro-interior-pack) | 138 个房屋结构件 + 165 个道具，共 303 个资产；页面未明确格式 | `PSX modular house interior pack.zip`，10 MB；39 / 47 MB 是演示程序，非此模型包 | 自定义许可；可商用，不可再分发原始素材 |
| [Dusk House PSX — Free Kitchen](https://gamedevdeck.itch.io/dusk-house-psx-free-kitchen) | 房间模块、18 件厨房道具、6 种贴花；FBX / GLB，另含示例 | `DuskHousePSX_Kitchen_itch.zip`，872 kB | CC0；免费的是厨房部分 |
| [KayKit Furniture Bits](https://kaylousberg.itch.io/furniture-bits) | 50+ 低模家具；OBJ / FBX / glTF | 免费版 3.6 MB；Extra / Source 为付费版 | CC0 |
| [Quaternius Ultimate House Interior Pack](https://quaternius.com/packs/ultimatehomeinterior.html) | 123 个室内模型；FBX / OBJ / Blend | 未核实统一压缩包大小；[官方 Google Drive 下载目录](https://drive.google.com/drive/folders/1SNK9PwPi8xqqxmpU5xEZeiQjB26C1oX6?usp=sharing) | CC0 |
| [FREE Modular PSX Building Asset Pack](https://apfelgarten.itch.io/free-modular-building-kit) | 188 个模块、6 张贴图；FBX / Blend 等 | `modular_building_kit_by_ALEX.zip`，17 MB | CC0 |
| [PSX Old Objects — 90s TV Room](https://ghinem.itch.io/psx-free-pack) | 10 件旧客厅道具：CRT 电视、扶手椅、台灯等 | `PSX_Old_Objects_90s_TV_Room_FREE.zip`，2.3 MB | 自定义许可；可商用，不可再分发原始素材 |

继续找写实模型可用 [Poly Haven 家具分类](https://polyhaven.com/models/furniture)。大小随模型、格式、贴图分辨率变化；本目录的扶手椅是单独下载并按官方 API 大小及 MD5 校验的 1K FBX 版本，不能用它的体积代替网页默认 4K / Blend 选项的大小。Powered by Poly Haven。

itch.io 的 Name your own price 页面可以选择零元下载；表中付费额外内容没有计入免费资源。

所有本地 ZIP 的逐文件 SHA-256 和来源记录见包内 manifest.json；本目录汇总见 models-download-manifest.json。

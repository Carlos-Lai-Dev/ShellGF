# CultureCode 常用清单

整理日期：2026-11-04（Asia/Shanghai）。用于 ShellGF 本地化目录的 `Culture Code` 字段。

`CultureCode` 是 .NET `CultureInfo` 使用的语言／地区名称，用于数字、日期、货币等格式化。游戏的译文选择由 `Language` 和 `LocalizationCatalog` 映射决定。命名形式及有效值以 [.NET CultureInfo 官方说明](https://learn.microsoft.com/en-us/dotnet/api/system.globalization.cultureinfo)为依据。

本页提供常用代码速查；更多名称见[本机 .NET 枚举清单](CultureCodes.Runtime.md)。该附表是本机数据快照，Unity 的 Mono、IL2CPP 及不同目标平台可能有不同的可用集合。

## 当前项目已经配置的值

以下值读取自 `Assets/ShellGF/Configs/LocalizationCatalog.asset`，本次整理未修改该资产。

| 项目语言 | 当前 CultureCode | 类型 |
| --- | --- | --- |
| 简体中文 | `zh-CN` | 带地区的代码 |
| English | `en` | 中性语言代码 |
| 日本語 | `ja` | 中性语言代码 |
| 한국어 | `ko` | 中性语言代码 |

`en`、`ja`、`ko` 都是有效代码。需要明确采用某个地区的格式规则时，可以选择 `en-US`、`ja-JP`、`ko-KR` 等具体代码；中性语言本身也具有格式化规则。

## 常用语言／地区代码

代码按通常的大小写书写：语言小写、地区大写，例如 `en-US`。有些名称还带文字系统，例如 `sr-Latn-RS` 的 `Latn` 表示拉丁字母。名称组成规则参见 [CultureInfo：Culture names and identifiers](https://learn.microsoft.com/en-us/dotnet/api/system.globalization.cultureinfo#culture-names-and-identifiers)。

### 中文、日韩与东南亚

| 语言／地区 | CultureCode |
| --- | --- |
| 简体中文（中国大陆） | `zh-CN` |
| 简体中文（新加坡） | `zh-SG` |
| 繁体中文（台湾） | `zh-TW` |
| 繁体中文（香港） | `zh-HK` |
| 日语（日本） | `ja-JP` |
| 韩语（韩国） | `ko-KR` |
| 印度尼西亚语（印度尼西亚） | `id-ID` |
| 马来语（马来西亚） | `ms-MY` |
| 越南语（越南） | `vi-VN` |
| 泰语（泰国） | `th-TH` |
| 菲律宾语（菲律宾） | `fil-PH` |
| 缅甸语（缅甸） | `my-MM` |
| 高棉语（柬埔寨） | `km-KH` |
| 老挝语（老挝） | `lo-LA` |

### 英语及其地区变体

| 语言／地区 | CultureCode |
| --- | --- |
| 英语（美国） | `en-US` |
| 英语（英国） | `en-GB` |
| 英语（加拿大） | `en-CA` |
| 英语（澳大利亚） | `en-AU` |
| 英语（新西兰） | `en-NZ` |
| 英语（新加坡） | `en-SG` |
| 英语（印度） | `en-IN` |

### 欧洲语言及常见地区变体

| 语言／地区 | CultureCode |
| --- | --- |
| 法语（法国） | `fr-FR` |
| 法语（加拿大） | `fr-CA` |
| 法语（比利时） | `fr-BE` |
| 法语（瑞士） | `fr-CH` |
| 德语（德国） | `de-DE` |
| 德语（奥地利） | `de-AT` |
| 德语（瑞士） | `de-CH` |
| 意大利语（意大利） | `it-IT` |
| 西班牙语（西班牙） | `es-ES` |
| 西班牙语（墨西哥） | `es-MX` |
| 西班牙语（阿根廷） | `es-AR` |
| 西班牙语（智利） | `es-CL` |
| 西班牙语（哥伦比亚） | `es-CO` |
| 西班牙语（拉丁美洲） | `es-419` |
| 葡萄牙语（葡萄牙） | `pt-PT` |
| 葡萄牙语（巴西） | `pt-BR` |
| 荷兰语（荷兰） | `nl-NL` |
| 荷兰语（比利时） | `nl-BE` |
| 俄语（俄罗斯） | `ru-RU` |
| 乌克兰语（乌克兰） | `uk-UA` |
| 波兰语（波兰） | `pl-PL` |
| 捷克语（捷克） | `cs-CZ` |
| 斯洛伐克语（斯洛伐克） | `sk-SK` |
| 匈牙利语（匈牙利） | `hu-HU` |
| 罗马尼亚语（罗马尼亚） | `ro-RO` |
| 保加利亚语（保加利亚） | `bg-BG` |
| 希腊语（希腊） | `el-GR` |
| 土耳其语（土耳其） | `tr-TR` |
| 瑞典语（瑞典） | `sv-SE` |
| 丹麦语（丹麦） | `da-DK` |
| 挪威书面语（挪威） | `nb-NO` |
| 新挪威语（挪威） | `nn-NO` |
| 芬兰语（芬兰） | `fi-FI` |
| 冰岛语（冰岛） | `is-IS` |
| 爱沙尼亚语（爱沙尼亚） | `et-EE` |
| 拉脱维亚语（拉脱维亚） | `lv-LV` |
| 立陶宛语（立陶宛） | `lt-LT` |
| 克罗地亚语（克罗地亚） | `hr-HR` |
| 斯洛文尼亚语（斯洛文尼亚） | `sl-SI` |
| 塞尔维亚语（拉丁字母，塞尔维亚） | `sr-Latn-RS` |
| 塞尔维亚语（西里尔字母，塞尔维亚） | `sr-Cyrl-RS` |
| 加泰罗尼亚语（西班牙） | `ca-ES` |
| 巴斯克语（西班牙） | `eu-ES` |
| 加利西亚语（西班牙） | `gl-ES` |

### 南亚、中东与非洲

| 语言／地区 | CultureCode |
| --- | --- |
| 印地语（印度） | `hi-IN` |
| 孟加拉语（孟加拉国） | `bn-BD` |
| 孟加拉语（印度） | `bn-IN` |
| 泰米尔语（印度） | `ta-IN` |
| 泰卢固语（印度） | `te-IN` |
| 马拉地语（印度） | `mr-IN` |
| 乌尔都语（巴基斯坦） | `ur-PK` |
| 尼泊尔语（尼泊尔） | `ne-NP` |
| 僧伽罗语（斯里兰卡） | `si-LK` |
| 蒙古语（西里尔字母，蒙古国） | `mn-MN` |
| 阿拉伯语（沙特阿拉伯） | `ar-SA` |
| 阿拉伯语（埃及） | `ar-EG` |
| 阿拉伯语（阿联酋） | `ar-AE` |
| 希伯来语（以色列） | `he-IL` |
| 波斯语（伊朗） | `fa-IR` |
| 斯瓦希里语（肯尼亚） | `sw-KE` |
| 南非荷兰语（南非） | `af-ZA` |
| 祖鲁语（南非） | `zu-ZA` |
| 阿姆哈拉语（埃塞俄比亚） | `am-ET` |

## 常用中性语言代码

中性语言代码通常不限定地区；中文的 `zh-Hans`、`zh-Hant` 额外区分简体与繁体文字系统。

| 语言 | CultureCode |
| --- | --- |
| 简体中文 | `zh-Hans` |
| 繁体中文 | `zh-Hant` |
| 英语 | `en` |
| 日语 | `ja` |
| 韩语 | `ko` |
| 法语 | `fr` |
| 德语 | `de` |
| 西班牙语 | `es` |
| 葡萄牙语 | `pt` |
| 意大利语 | `it` |
| 俄语 | `ru` |
| 阿拉伯语 | `ar` |

## 在项目中怎么填

选中 `Assets/ShellGF/Configs/LocalizationCatalog.asset`，新增语言时：

1. 语言标识填写未使用过的 C# 枚举成员名，例如 `French`。
2. 显示名称填写玩家看到的名称，例如 `Français`。
3. 地区代码填写上表中的有效值，例如 `fr-FR`。

编辑器会通过 `CultureInfo.GetCultureInfo(cultureCode)` 解析地区代码。该方法对不支持的名称可能抛出 `CultureNotFoundException`；某些现代 .NET 环境也可能接受没有专有文化数据的合法标签，因此“调用成功”不等于所有平台都具备完全相同的数据。行为说明见 [GetCultureInfo 官方文档](https://learn.microsoft.com/en-us/dotnet/api/system.globalization.cultureinfo.getcultureinfo)。

`Format()` 使用这里的 CultureCode 格式化参数；它不会自动翻译文案，也不会自动为游戏创建新语言。

## 如何获取更多代码

本机附表通过 `CultureInfo.GetCultures(CultureTypes.AllCultures)` 生成，按名称排序，并区分具体区域、中性语言和不变区域。

下面的 PowerShell 命令可查看执行它的 .NET 运行环境所枚举出的名称：

```powershell
[System.Globalization.CultureInfo]::GetCultures(
    [System.Globalization.CultureTypes]::AllCultures
) | Sort-Object Name | Select-Object Name, EnglishName, IsNeutralCulture
```

若需要某个 Unity Player 的实际集合，应在对应运行环境中调用同一个 C# API，而不是把 PowerShell 的结果当作 Unity 的跨平台白名单。本次只整理文档和本机 .NET 数据，未运行 Unity 编译、测试或 Play Mode。

`GetCultures()` 的枚举结果也不是 `GetCultureInfo()` 可接受名称的穷尽列表。例如部分环境中的 `zh-CN`、`zh-TW` 是别名，能够解析但未必出现在枚举结果中。空字符串 `""` 则表示 `InvariantCulture`，适用于固定格式，不作为玩家语言选项。参见 [CultureInfo 的平台差异说明](https://learn.microsoft.com/en-us/dotnet/api/system.globalization.cultureinfo)和 [GetCultures 官方文档](https://learn.microsoft.com/en-us/dotnet/api/system.globalization.cultureinfo.getcultures)。

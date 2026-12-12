# Baskerville 标题与随包字体

正式图库的 macOS 开发预览使用本机安装的 Baskerville 常规和半粗。图库通过 CoreText 按 PostScript 名选取字面，在运行时绘制实际作品标题。项目资源中没有加入 Baskerville 字库或标题图集。Unity 编辑器、macOS Development Build 和带 `-approvedWarmLocalFontPreview` 的专用 macOS 截图构建均可使用本机字形。常规发行构建与缺少该字体的环境使用项目内 Rubik 回退。移动端随包字体等授权与对应文件到位后再接入。[正式图库五屏实测](../../../Acceptance/2026-12-12/warm-library-game/index.html)

## 确认稿命中的字面

在 macOS 26.7.3 上，Chrome 159.0.8154.59 将全部 80 个衬线标题实例解析为下列两个直立字面。五种尺寸均覆盖图库、每日、收藏、编织。12 条不同文案共包含 40 个常规实例与 40 个半粗实例。

| 实际 PostScript 名 | 字重 | 确认稿用途 | 需要核对的商业款式 |
| --- | ---: | --- | --- |
| Baskerville | 400 | CSS 请求 500 的页面标题、作品标题、分区标题 | [Monotype Baskerville Pro Roman](https://www.myfonts.com/products/pro-roman-baskerville-mt-346966) |
| Baskerville-SemiBold | 600 | 品牌名、图库卡片、收藏作品名 | [Monotype Baskerville Pro Semi Bold](https://www.myfonts.com/products/pro-semi-bold-baskerville-mt-346970) |

本机来源为 `/System/Library/Fonts/Supplemental/Baskerville.ttc`。两个字面均记录版本 `13.0d1e10`，唯一 ID 日期为 2017‑06‑15，单位为 2048 UPM。Regular 的数据版权为 Monotype Typography Ltd，SemiBold 为 Agfa Monotype Corporation。系统集合的 SHA-256 为 `11f63e492099fbcfb50ad4f2ac373485af16c049fd6c975ef4ea79ae53222ef9`。商业页面只确认产品和款式；交付文件的轮廓、字宽、字距与系统构建是否一致仍待比对。

## 授权与采购

Apple 的 macOS Tahoe 26 许可第 2.E 条允许在 Apple 软件运行时显示、打印，并将内容嵌入权限指向各字体的嵌入限制。两字面的 OS/2 `fsType=0`，OpenType 将其描述为可安装嵌入，并保留原许可条件。据此及目前的授权状态，无法确认可将该系统 TTC 随独立 Android 游戏发行。[Apple 许可 §2.E](https://www.apple.com/legal/sla/docs/macOSTahoe.pdf#page=3) · [OpenType 嵌入字段](https://learn.microsoft.com/en-us/typography/opentype/otspec190/os2#fstype)

询价时可提供上表的两个 PostScript 名、系统版本和用途，向该家族的发行商索取可在本机评测的对应直立文件，并确认报价覆盖 YarnScapes 的 Unity 移动游戏。项目当前 Android 标识为 `com.reconstruction.yarnscapes.offline`。该产品提供 **App** 许可，网页链接的 EULA 第 2、3、7 节涉及平台、嵌入文件不得被提取、许可期限及用户规模。当前条款给出的合计上限是 25,000 名 Registered Users，其定义包含下载者。若报价涉及更大规模、桌面发行或额外的平台，需向发行商对应询价。[字体家族许可](https://www.myfonts.com/collections/baskerville-mt-font-monotype-imaging?tab=licensing) · [该家族 App EULA](https://www.myfonts.com/pages/license-agreement?id=eula_2280) · [Monotype 游戏授权说明](https://www.monotype.com/resources/expertise/understanding-game-licensing-monotype)

## 验证与复测

`Tools/CheckApprovedWarmHeadings.py` 在本机重开 20 个原型视口，比对整屏原始像素，并检查所有 80 个标题的实际 PostScript 名、字号、字重、字距、布局框、文本范围。默认模式另做 80 个本机同字面隔离正对照。输出含测量数据。字体文件、字形描摹、字形图片及图集均无须归档。[本轮测量](../../../Acceptance/2026-12-12/approved-warm-calibration/fonts/headings.json)

在获许可评测的候选 TTF / OTF 到位后，第二条命令分别检查两种字重的字符覆盖、坐标单位、逐字轮廓与 advance、实际标题的 DOM 字宽和浏览器绘制结果。测试采用 80 个标题各自的字号、字距和 DPR 2。隔离绘制采用同一透明画布环境与文本起点。字形检查按原始轮廓表示严格比较，厂商若改变轮廓编码，须结合单词像素和实屏结果判断。技术预检仅针对确认稿文字和这些字号。最终游戏像素由 Unity 实屏门禁验收。

```sh
python3 -B Tools/CheckApprovedWarmHeadings.py --output /tmp/yarn-headings-reference
python3 -B Tools/CheckApprovedWarmHeadings.py --regular /path/to/vendor-roman.otf --semibold /path/to/vendor-semibold.otf --output /tmp/yarn-headings-candidate
```

需要 Node、桌面 Chrome、Python 3、Pillow 和 fontTools，以及上述 macOS 参考版本。运行时从 Unity 项目根目录执行。候选渲染在本机临时目录中完成。已有 Rubik Regular/Bold 的错字形负对照在 80 个标题中全数检出，并返回退出码 1。[负对照](../../../Acceptance/2026-12-12/approved-warm-calibration/fonts/negative-control.json)

## Rubik 正文的动态图集

图库、分类和底栏继续使用现有 Rubik。其他页面的正文、日历数字和说明文字按需加载 `PageRubik-Regular.ttf` 或 `PageRubik-Medium.ttf`。这两个 Unity 资源分别与原字重的 TTF 逐字节相同，各有独立的导入 GUID。日历的日期和不同字号因此进入另外的图集，返回图库时沿用图库原来的字形纹理坐标。粗体沿用原有资源。

两个副本合计 350,588 字节，均为 The Rubik Project Authors 的 Rubik 2.300，使用同一份 SIL Open Font License 1.1。Regular 的 SHA-256 为 `cc6a4222027f8e57ff86a50c5ba88f12326d7223bde9bf6531538633ebad3343`，Medium 为 `d73c60557ccc500ea9828bcc34437e7ea7a0d05f1c60c87be85790ebe8e62dbc`。[随包 Rubik 授权原文](../../../Assets/Resources/Fonts/Rubik-OFL.txt)

macOS Unity 2022.3.62f2 的两次独立 Game View 冷启动中，1080×2340 和 2160×4680 的图库均在两次每日、两次收藏往返后与各自首帧全屏逐像素相同。以相同路线比较所有 Rubik 纹理的 Unity Profiler 占用，两个分辨率分别净增 0.75 MiB、2.00 MiB。同一场景实测的每日与收藏页保持原字重，隔离前后最大通道差为 1。[冷启动、字重与内存记录](../../../Acceptance/2026-12-12/warm-game-complete/font-atlases/verification.json)

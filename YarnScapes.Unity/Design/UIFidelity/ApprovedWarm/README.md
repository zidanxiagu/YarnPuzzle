# 暖灰白版 Unity 还原脚手架

2026-12-12 确认稿以暖灰白为底色，沿用自然绿、图库 15 px 分类标签和加粗的底栏。图库、每日、收藏和编织各有五张原尺寸确认图。[查看互动样稿](../../Reviews/2026-12-12-ui-and-levels/selected/friendly.html) · [查看 20 组确认稿、游戏实屏与差异图](../../../Acceptance/2026-12-12/approved-warm-scaffold/comparison/index.html)

## 正式游戏

Bootstrap 的图库、每日、收藏、编织和设置使用同一逻辑尺寸与安全区。每日同时支持无排期提示和可翻月的日历，收藏读取完成与进行中的真实存档。编织画板保留针格、线轴、拖动和缩放。作品详情、完工奖励、重玩确认、退出和保存失败提示沿用同一组字体、配色与控件。在验收页可查看五种比例的原尺寸实屏、各页设计来源和交互记录。[整套实屏对照](../../../Acceptance/2026-12-12/warm-game-complete/index.html)

## 正式图库

从游戏起始场景 Bootstrap 进入 Library 即可看到暖灰图库。图库接入已校准的分类栏与底栏，按当前目录和存档生成续玩区、可滚动的作品卡和灰彩进度。确认稿的四件作品排在前两行，正式游戏保留完整的 14 件作品。五种比例的对比页提供整页、原尺寸截图、局部差异及交互结果。[确认稿与正式游戏实屏](../../../Acceptance/2026-12-12/warm-library-game/index.html)

普通 Game View 与桌面 Player 依据渲染分辨率和宽高比换算逻辑尺寸。1080×2340 的手机预设对应 360×780，五种确认稿比例仍使用原逻辑尺寸。iOS 和 Android 读取设备的界面密度。图库从每日或收藏返回时使用同一换算，窗口、安全区或实际画布尺寸变化时会重新排版。[底部导航往返复测](../../../Acceptance/2026-12-12/library-tab-return/README.md)

## 此前的隔离校准

五种屏幕尺寸的图库分类栏已逐像素通过，包括全部标签、下划线圆角与分隔线，共 401,760 个像素。三枚底栏图标在图库、每日和收藏中的 45 个位置共 274,536 个像素，也全部一致。测试同时检查了 25 次分类点击和 45 次底栏点击。[五种比例的确认稿与游戏实屏](../../../Acceptance/2026-12-12/approved-warm-calibration/comparison/index.html) · [分类栏复验](../../../Acceptance/2026-12-12/approved-warm-calibration/categories/README.md) · [底栏复验](../../../Acceptance/2026-12-12/approved-warm-calibration/nav/README.md)

将两组控件同时放进独立运行的 Unity Player 后，五个图库视口的 20 个区域共 493,272 个像素与确认稿完全一致。两次冷启动得到的五张截图和状态记录也逐字节一致。在对比页选择“分类栏”或“底栏三枚图标”可查看同一尺寸的实际控件和原始整帧。[独立 Player 截图与复验命令](../../../Acceptance/2026-12-12/approved-warm-calibration/player-controls/README.md)

标题保留 Baskerville 常规与半粗。本机已确认 20 张样稿的 80 个标题实例。正式图库的 macOS 开发预览调用本机两款字面。拿到发行授权与对应文件后，复验字形、字宽、字距及实际文字像素，再接入移动端。[本机预览、授权与候选文件预检](HEADINGS.md)

## 首轮脚手架实测记录

| 检查 | 结果 | 证据 |
| --- | --- | --- |
| 从样稿复现基准 | 浏览器重新渲染的 20 张画面与确认图逐像素相同 | [原稿与资源指纹](baseline.json) · [实测布局和字体](layout.json) |
| Unity 原生公共框架 | 五种尺寸的页面底色、内容下方留白、底栏分隔线和底部留白共 3,040,884 个像素相同 | [校准区域与逐项计数](../../../Acceptance/2026-12-12/approved-warm-scaffold/frame-report.json) |
| 底栏图标 | 三枚图标的原始 SVG 在浏览器中可复现全部 45 个区域。Unity 在 390×844 上绘制图库选中图标，按确认稿白底合成后，6,076 个像素全部一致。通用透明 PNG 方案在 45 区域内仍有 1,980 个像素不同 | [图标源与复验说明](nav-icons/README.md) · [Unity 白底样本](../../../Acceptance/2026-12-12/approved-warm-scaffold/nav-native/white-control/result.json) · [透明图标的 Unity 实测](../../../Acceptance/2026-12-12/approved-warm-scaffold/nav-native/result.json) |
| 图库分类栏 | 五种尺寸共 25 次点击全部命中正确标签，分隔线均与稿件一致。390×844 时有 4,587 个像素不同，其中 4,567 个在文字区域，20 个在圆角下划线 | [控件三图对照](../../../Acceptance/2026-12-12/approved-warm-scaffold/categories/comparison-390.png) · [五种尺寸的分类栏结果](../../../Acceptance/2026-12-12/approved-warm-scaffold/categories/README.md) |
| 游戏截图复现 | macOS Player 冷启动两次，每次生成全新隔离存档，20 对 PNG 的文件哈希全部相同 | [两轮哈希](../../../Acceptance/2026-12-12/approved-warm-scaffold/repeatability.json) |
| 正式游戏整页 | 0/20 通过。场景、视口、安全区与指定存档状态核对通过，20 组均有画面差异 | [图库对照示例](../../../Acceptance/2026-12-12/approved-warm-scaffold/library-390-comparison.webp) · [完整报告](../../../Acceptance/2026-12-12/approved-warm-scaffold/comparison/report.json) |

## 固定的画面和游戏状态

逻辑尺寸为 **360×800、376×668、390×844、576×768、700×740**。每种视口按 2 倍物理像素截图，使用英文文案、全窗口安全区。确认稿使用 macOS Chrome 159.0.8154.59，游戏截图来自 Unity 2022.3.62f2 的 macOS Metal Player。

| 页面 | 验收时的可见状态 |
| --- | --- |
| 图库 | All 选中，续玩 Sunflower 为 33%。缩略图涵盖灰色未开始、局部着色进行中、全彩已完成。 |
| 每日 | 无排期作品的空状态。 |
| 收藏 | Completed 分组中有一件作品 Pocket Camera。 |
| 编织 | Sunflower，240/720 针，六个线轴中选中 4 号。校验实际填入的 240 个针格索引。 |

## 接入原生界面

1. 在使用逻辑像素坐标的全屏 Canvas 下给容器挂载 `ApprovedWarmFrame`。本矩阵按 2 个物理像素对应 1 个逻辑像素接入，使用屏幕 Canvas 时可设置 `CanvasScaler.ScaleMode.ConstantPixelSize` 和 `scaleFactor = 2`。调用 `Configure(showNavigation, bottomSafeInset)`，后一个参数用逻辑像素。将页面挂在 `Content`，三个底栏入口挂在 `Navigation`。编织页关闭底栏。框架自适应宽度上限为 670，视口高度不超过 710 时使用短底栏。[原生框架](../../../Assets/Scripts/Presentation/Blueprint/ApprovedWarmFrame.cs)
2. 从布局文件选择 `screens["library-390"].nodes` 等页面记录。`box` 是左上角为原点的 `[x, y, width, height]`，单位为逻辑像素。按节点的 `appearance` 在 `styleTable` 找到实际字号、行高、字间距及字形。保留小数精度到渲染阶段。390×844 的图库底栏是 `[0,777,390,67]`，分类文字是 15 px。底色为 `#F5F5F0`，底栏为 `#FFFFFF`，分隔线为 `#DBDDD6`，自然绿选中态为 `#26704D`。[五种尺寸的节点与字体](layout.json)
3. 正文字体使用项目内的 Rubik。在已确认的背景、位置、DPR 和英文分类标签上，使用按源字体独立绘制的文字素材。其他文字或布局使用原生 Rubik。底栏采用从独立 SVG 生成的单图标素材及真实按钮。标题实际命中 Baskerville 和 Baskerville-SemiBold。作品和线轴继续关联素材和游戏进度。[分类栏接入](../../../Acceptance/2026-12-12/approved-warm-calibration/categories/README.md) · [底栏接入](../../../Acceptance/2026-12-12/approved-warm-calibration/nav/README.md)
4. 先接入共享导航、字体与图库，再逐页接入每日、收藏、编织。每页在五种尺寸下运行同一套截图检查，并用真实按钮验证导航、筛选、续玩、换线轴及存档回读。发布用的整页判定要求 20/20 均通过。

## 复验

在项目目录 `YarnScapes.Unity` 运行。Python 3 需安装 Pillow。重新测量浏览器样稿时还需 Node 与桌面 Chrome。

**重新从游戏取证**用下面的一条脚本。它检查基准，渲染原生框架，点击并测量分类栏和底栏图标，构建 macOS Player，再从 Bootstrap 截图并生成整页报告。每次使用全新输出目录。项目已在编辑器打开时，可用 `--project` 指向同版本的独立项目副本。`--unity` 可指定编辑器路径。[一键脚本](../../../Tools/RunApprovedWarmScaffold.sh)

```sh
warm_run=$(mktemp -d)
sh Tools/RunApprovedWarmScaffold.sh --output "$warm_run/scaffold"
```

若要单独复测本轮控件，使用 `sh Tools/RunApprovedWarmScaffold.sh --controls-only --output "$warm_run/controls"`。该模式校验框架、分类栏、三页底栏及独立 Player 中的组合画面，全部零差异返回 0。

运行后打开 `$warm_run/scaffold/comparison/index.html`，切换页面和尺寸可并排查看确认稿、实屏与差异。总脚本返回 0 表示公共框架、分类栏、底栏图标和 20 张整页均通过，1 表示比对未通过，2 表示构建、抓图或运行环境有误。

**重新检查设计来源**可以独立运行以下命令。

```sh
python3 Tools/VerifyApprovedWarmUI.py --check-baseline
node Tools/MeasureApprovedWarmLayout.cjs --check
python3 Tools/TestApprovedWarmUI.py
```

下面的命令直接复查本次已归档截图。比较器按原尺寸比较每个像素的 RGBA 四个通道，只要任一通道相差一级就记录为差异。它还检查场景、游戏状态、安全区、构建与截图指纹。通过返回 0，当前施工前整页结果返回 1。每次比较都会输出 HTML 和 JSON，可点开原尺寸图。

```sh
warm_archive=Acceptance/2026-12-12/approved-warm-scaffold
warm_report=$(mktemp -d)
python3 Tools/CheckApprovedWarmFrame.py --frames "$warm_archive/frame"
python3 Tools/VerifyApprovedWarmUI.py --actual "$warm_archive/actual" --output "$warm_report"
```

Unity 编辑器中可从 **YarnScapes → UI Fidelity → Approved Warm → Render Frame Calibration** 单独生成框架校准图。组件通过原生 UGUI 和 GPU 渲染生成图像，校验阶段才读取确认图。正式游戏截图由 `Bootstrap` 场景中的真实按钮、关卡与存档生成。[校准入口](../../../Assets/Editor/UIFidelity/ApprovedWarmFrameProof.cs) · [原生截图入口](../../../Assets/Scripts/Presentation/ApprovedWarmCapture.cs)

这套“100%”的可复验范围是以上四页、五种视口及固定状态。互动样稿中的作品详情、设置、其他弹窗与按压态，以及带系统栏的 iOS/Android 真机，需要各自的目标画面与复验记录。

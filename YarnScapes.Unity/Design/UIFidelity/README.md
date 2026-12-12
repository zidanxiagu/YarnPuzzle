# 从效果图到 Unity 的还原与验收

**2026-12-12 确认的暖灰白版**采用独立的布局测量、原生 Unity 校准和四页五尺寸的截图验收。施工入口见[暖灰白还原脚手架](ApprovedWarm/README.md)，当前正式游戏画面见[20 组原尺寸对比](../../Acceptance/2026-12-12/approved-warm-scaffold/comparison/index.html)。

## 既有第七轮实现记录

旧版参考布局已接入 Bootstrap 流程，当时的视觉还原未通过。该轮基准为 `aigc/market-study-2026-11-17/round-7-selected-ui` 下三张原图。
此前 v3 混用第九轮 S5 首页与第七轮游戏/收藏页，属于错误的参考选择；旧测量不能证明对齐当前目标。
三个源图完整复制到 Editor/References，并在布局和文字表中锁定 SHA-256。

## 2026-11-18 指定第七轮对齐 v4

正式三页使用 **941×1672** 固定画板，在 safe-area 内等比缩放。恢复第七轮的青色分类/导航选中态、
白色选中文字和图标、珊瑚主按钮，以及珊瑚色线轴选中环；重测收藏导航与设置入口。

`typography-v2.json` 保存原图固定文案的前景轮廓和可见区域。`ReferenceLabel` 用原生 UGUI 几何绘制
相同固定文案；关卡名、进度等动态内容仍用 Fredoka 原生字体。语义 text、真实事件和存档逻辑保持可用。
`symbols-round7.json` 保存图标和装饰轮廓。运行资源没有整页参考位图，不用屏幕截图覆盖真实 UI。
`Tools/BuildRound7Captions.py` 可从锁定原图重建这些数据；常态以外的动态文案仍须单独审阅。

检验新增相同文案前景形状 IoU，避免仅匹配外框。按钮文字的杂边已剔除，字形网格限制低于 UGUI 上限；
面板改为柔和投影并修正透明边缘，进度条端头按实际高度切片。

证据入口：[第七轮原图 / Unity 实际页面](../../Acceptance/2026-11-18/round7-alignment-v4/comparison.html)，
[验证范围及剩余差异](../../Acceptance/2026-11-18/round7-alignment-v4/REPORT.md)。
实际画面来自正式 Bootstrap 的三页与隔离存档。不同题材、动态文字、Logo 和材质仍有差异，
局部形状与几何检验不能替代完整视觉验收。

## 2026-11-18 正式页面接入

`ReferenceUI` 读取同一份坐标契约，供 `YarnScapesApp` 的首页/收藏页和 `YarnScapesRuntime` 游戏页使用。
正式页面现在包含独立生成的透明 Logo、无字珊瑚按钮与蜂蜜色按钮候选皮肤；当前选中态使用第七轮青色。文字和图标仍是原生控件。
资产位于 `Assets/Resources/UIArtV2`，生成提示词在项目根 `aigc/ui-integration-2026-11-18/asset-prompts.json`。
这些是新生成的候选资产，并非从参考图获得的原始设计资产，也没有自动更改原契约的资产批准状态。

卡片使用真实关卡的格子/色板生成针织预览，游戏仍使用真实 WeaveKit 棋盘。收藏统计和续玩进度来自存档。
素材题材、字形、织物和皮肤仍存在差异；功能检查通过不代表逐像素视觉通过。

v2 曾在较长竖屏中扩展卡片/棋盘内容区，并按可用宽度缩小文字，导致实际比例仍与参考图不同。
这些做法已由上面的 v3 固定画板与字形校准替代；v2 报告保留为历史证据。

实际截图、交互检查和对照报告见 [ui-integration-v2](../../Acceptance/2026-11-18/ui-integration-v2/REPORT.md)。

## 已定位的问题

| 问题 | 工程中的证据 | 导致的差距 | 修正约束 |
| --- | --- | --- | --- |
| 布局由百分比和经验值拼接 | `YarnScapesApp.BuildFeatured` 使用高度 `.198`，内部按钮高度 `.22` | 换算到参考图后，继续编织面板约 332 px，对照约 500 px；按钮约 73 px，对照约 122 px | 941×1672 像素坐标契约，矩形容差 ≤0.5 px；其他屏幕只等比缩放 |
| 字号整体偏小、字体未经匹配 | 主按钮字号 40，按原 1080 宽布局换算仅约 35 px；参考契约约 59 px；`YarnTheme` 用 Fredoka 替代 T1 | 标题、CTA、卡片文字的占比和字形均不符 | 字体槽位独立验收，禁止 best-fit；当前 Fredoka 明确标为候选 |
| Logo 与图标被临时重画 | `FrameworkUI.Brand` 组合文字与 `YarnIcon` 线图形 | 缺少原 Logo 的球体、包边、字形、体积、阴影 | 精确 Logo 透明资产 + 独立图标图集 |
| 只复用了颜色，没有复用皮肤 | `ToySurface` 简单渐变/边缘，背景使用纯色 | 按钮厚度、高光曲面、蓝色面板边缘、背景质感缺失 | 背景、面板、CTA、青色选中态、工具按钮独立皮肤与九宫格边界 |
| 卡片画面和占比不一致 | 卡片直接加载恢复目录中的 `sourceResource`，保留透明外边和原始像素内容 | 效果图是满幅编织插画，游戏内变成留白中的小幅素材 | 正式卡片插画占满指定槽位，内容必须与验收 fixture 一致 |
| 毛线和棋盘不是同一目标 | 现有 Rainbow Star / V9 柔和显示色，与参考 Ocean Dream 完全不同 | 题材、织物密度、色彩、填充区域都无法直接对比 | 同一关卡、色板、填充索引、进度和视口，再验收材质；棋盘槽位必须挂真实渲染器 |
| 信息结构自行增删 | 额外分页、All artwork、Tap to weave，分类改为恢复目录 | 画面密度与层级变化，挤压内容 | 静态基准只使用契约中的元素；动态状态另有明确版式 |
| 交互验收代替了视觉验收 | 旧 39 项检查覆盖点击、存档和完成流程 | 功能通过却没有发现明显视觉差距 | 功能、几何、资产、逐像素比对独立记录；缺一项均不能视觉通过 |

上面的尺寸是基于代码与参考图人工标注的定位数据，不是从 AI 图中恢复的原始设计稿尺寸。
契约的 `layoutStatus` 为 `round7-remeasured-needs-visual-review`，需要在叠图中完成精修后才能批准。

## 文件与入口

- 唯一布局与资产契约：`Assets/Resources/UIBlueprint/t1c1-v1.json`。
- 锁定参考图：`Assets/Editor/UIFidelity/References`，保留源文件 SHA-256。放在 Editor 目录，不进入运行资源。
- 已生成原生 Prefab：`Assets/Prefabs/UIBlueprint/home.prefab`、`gameplay.prefab`、`collection.prefab`。
- 隔离场景：`Assets/Scenes/UIBlueprint.unity`。正式 Bootstrap 使用 `ReferenceUI` 接入相同测量契约和真实流程。
- 原生视图：`Assets/Scripts/Presentation/Blueprint/UIBlueprintView.cs`。
- 视觉工作台：Unity **YarnScapes / UI Fidelity / Comparison Workbench**。
- 重新生成：**YarnScapes / UI Fidelity / Generate Scaffold**。
- 构建预览：**YarnScapes / UI Fidelity / Build Scaffold Mac** → `Builds/UIBlueprint.app`。
- 美术交接表：[asset-handoff.csv](asset-handoff.csv)。21 类资产仍未交付/批准。
- 差异与测试报告：[REPORT.md](../../Acceptance/2026-11-18/ui-fidelity/REPORT.md)。

## 坐标与层级

画板 **941×1672**；原点左上；所有 `rect` 为全画板绝对 `[x,y,width,height]`。
`parent` 只指定层级，生成器负责转换到父节点局部坐标，禁止人工重复转换。
三个页面合计 128 个节点具有稳定 ID，真实按钮、图标、文本、图片和棋盘视口分开。
主按钮可用 `labelRect` 锁定文字区，给图标留出位置。禁止靠动态缩小字体解决溢出。

屏幕适配为 safe-area 内统一 `min(width/941, height/1672)` 等比缩放，不拉伸。
长屏/横屏的额外区域作为画板外空间；在没有第二套批准布局前，不改变画板内部间距。
基准验收不采样经过缩放的桌面窗口：Mac Retina 会将 941 px 宽取整为 942 px，
因此通过 Unity Camera + 原生 941×1672 RenderTexture 输出同一个 UGUI 树。

## 资产交付与皮肤

背景交付 941×1672 或其整数倍；不得烘焙文字、按钮或卡片。
Logo、装饰、图标提供透明边缘，记录包围盒与留白；图标按 `icons/<name>` 加载，
其中导航使用 `book`、`calendar`、`album`。当前图片槽位均使用明确命名的占位块。

面板、主按钮、青色选中态、工具按钮应提供独立 Sprite，Unity Sprite Importer 使用 Full Rect，
关闭不必要压缩与 mipmap；九宫格边界必须保护圆角、阴影和高光，不拉伸这些区域。
常态、按下、禁用、选中分别交付/定义。当前 Button 的颜色反馈只是脚手架，不能充当最终按压材质验收。
不要直接切出带字按钮再叠一层动态文字，也不要用一张全屏图片承载交互。

T1 是概念标签，不是字体文件名。需要匹配/明确字体、字重、字距、行高、基线、阴影和数字字形；
若必须保留 AI 独有标题字形，可为固定标题提供独立透明字形资产，动态标题/数值仍需正式字体。
在 `fontStatus` 与字体资产未批准前，界面即使看起来相近也不会视觉通过。

每件卡片需要无 UI 边框/文字的独立插画。Ocean Dream 需要真实关卡数据、填充索引与毛线材质证据，
不能通过把参考棋盘截图放进 `board` 槽位来关闭这个要求。

## 接入游戏逻辑

`UIBlueprintView` 是表现层，无存档访问；它提供：

```csharp
view.ActionRequested += action => controller.Handle(action);
view.SetText("resume-title", artworkTitle);
view.SetText("resume-percent", percent + "%");
view.SetProgress("resume-progress", progress01);
view.Mount("board", actualWeaveKitBoardRect);
```

按钮 action 在契约中列出，包括 `resume`、`home`、`collection`、`art:<id>`、`color:<id>`、
`save`、`reset`、`fit`、`zoom-in`、`zoom-out` 和筛选。生产控制器必须显式映射关卡与这些事件，
不能把示例卡片名称偷偷映射到不相关的旧关卡。
`UIBlueprintPreview` 仅实现三页浏览和继续/返回，其他事件记录 `BLUEPRINT_ACTION_UNBOUND`。
它不会假装完成保存、编织、分类或设置，也不会读取/写入用户进度。

当前画面使用固定 fixture：Ocean Dream 68% 与收藏 12/3 摘要、6 张可见完成卡。
这只是参考图校准数据；接入生产时由 view-model 提供真实状态，另外保存相同 fixture 做视觉回归。

## 验收流程

1. 锁定源图 SHA、状态和尺寸；严格使用指定第七轮目录，禁止混入其他轮次。
2. 在 Unity 工作台载入真实截图，切换 Reference / Actual / Overlay / Difference，逐节点叠图修正。
3. 按素材交接表补齐资产，确定字体和毛线表现；资产状态只有在交付审阅后才改为 `approved`。
4. 接入真实控制器和 deterministic fixture。以 `production` 元数据捕获原生尺寸；禁止覆盖参考图。
5. 运行严格视觉门禁；全部阻断项解除后才能记录为 1:1 通过。屏幕适配/触摸测试单独执行。

从 Unity 工程目录运行：

```sh
'./Builds/UIBlueprint.app/Contents/MacOS/YarnScapes Offline Core' \
  -screen-fullscreen 0 -screen-width 540 -screen-height 960 \
  --ui-blueprint-output "$PWD/Acceptance/2026-11-18/ui-fidelity/scaffold"

python3 Tools/VerifyUIFidelity.py --page home \
  --actual Acceptance/2026-11-18/ui-fidelity/scaffold/home.png \
  --capture Acceptance/2026-11-18/ui-fidelity/scaffold/home.capture.json \
  --output Acceptance/2026-11-18/ui-fidelity/comparison/home

python3 Tools/TestUIFidelity.py
```

第二条命令当前应返回 **1 / BLOCKED**。`--diagnostic-only` 只使进程返回 0 便于批量生成报告，
不会改变 `accepted:false`。报告提供自包含 HTML（对照、透明度滑杆、区域表）、50% 叠图和 4 倍差异图。

严格门禁要求：原生尺寸、源图/契约/截图哈希一致、同一 fixture、所有节点坐标误差 ≤0.5 px、
批准后的字体/布局/资产、`production` 来源、无参考图覆盖，以及 **0 容差像素匹配**。
这是一条严格的完成定义，不是对当前素材状态作出的“已经能 1:1”承诺。
不同平台的字体栅格化若必须允许容差，需要单独定义平台基准；不能悄悄放宽后仍称逐像素一致。

# YarnPuzzle

YarnScapes 离线 Unity 工程、可复用的 WeaveKit 包，以及素材恢复、材质迭代和验收资料。

## 获取与运行

本仓库使用 **Git LFS** 保存 APK、图片、音频和归档文件。首次获取：

```sh
git lfs install
git clone https://github.com/zidanxiagu/YarnPuzzle.git
cd YarnPuzzle
git lfs pull
```

1. 使用 **Unity 2022.3.62f2** 打开 `YarnScapes.Unity`，不是仓库根目录。
2. 等待 Unity 导入素材并恢复 Packages。
3. 打开 `Assets/Scenes/Bootstrap.unity`，点击 Play。

游戏支持选色、连通区域编织、缩放拖拽、自动存档与完成反馈。工程详细说明见
[YarnScapes.Unity/README.md](YarnScapes.Unity/README.md)。

## 目录

| 路径 | 内容 |
| --- | --- |
| `YarnScapes.Unity/Assets` | 场景、项目脚本、原始及转换后的素材、关卡 |
| `YarnScapes.Unity/Packages/com.weavekit.runtime` | 独立 Core/Unity 程序集、毛线渲染、动画反馈及最小示例 |
| `YarnScapes.Unity/ProjectSettings` | Unity 项目配置 |
| `YarnScapes.Unity/Tools` | 素材准备、关卡导入和验收脚本 |
| `YarnScapes.Unity/Acceptance` | 历次报告、截图、日志、检查结果和独立复用工程 |
| `YarnScapes.Unity/aigc` | 毛线材质参考与设计图 |
| `aigc` | 配色概念图及排版脚本 |
| 根目录 `*.apk` / `*.apk.manifest.bin` | 本地原始安装包及清单输入 |

Unity 缓存、自动生成的工程文件、用户设置和构建输出不纳入版本控制；首次打开后可重新生成。
`Assets` 和嵌入包的 `.meta` 文件均保留。

## 复用与验证

[WeaveKit 接入说明](YarnScapes.Unity/Packages/com.weavekit.runtime/README.md)
介绍独立包的接口、最小示例和接入限制。包可整体复制到其他 Unity 工程的 `Packages` 目录。

在 Unity 菜单执行 **YarnScapes / Verify WeaveKit and Build** 可运行核心检查并构建 Windows Player。
已记录的历史结果及验证范围见
[重构验收报告](YarnScapes.Unity/Acceptance/2026-11-10/refactor-reuse-v1/REPORT.md)。

## 当前设计状态

- **UI 框架已获用户确认（2026-11-19）。** 保留原有脚手架、素材契约和严格像素门禁作为历史测量工具，不将 UI 确认等同于所有美术逐像素一致。
- **主体图册（2026-12-12）。** 13 个主题各有一件新针织作品，另保留「Ginger Kitten」，共 14 件。图库、收藏与完成页共用暖白纯色底。姜猫原关卡与存档继续沿用。[作品总览](YarnScapes.Unity/Acceptance/2026-12-12/subject-album/album-contact-sheet.png) · [五种屏幕改版对比](YarnScapes.Unity/Acceptance/2026-12-12/subject-album/gallery-five-sizes.jpg) · [工程说明](YarnScapes.Unity/README.md)。
- 当前唯一视觉基准为用户指定的 `aigc/market-study-2026-11-17/round-7-selected-ui`。此前 v3 混用第九轮首页，不能作为本目标的对齐结论。
- 已按第七轮修正固定文案轮廓、控件排布、青色选中态、白色选中文字、珊瑚按钮及线轴选中环。
  [指定原图与实际游戏对照](YarnScapes.Unity/Acceptance/2026-11-19/native-gallery-and-ui/compare.html) · [量化色差](YarnScapes.Unity/Acceptance/2026-11-19/native-gallery-and-ui/appearance.json)。
  实际作品保留原有关卡内容；动态字体、重建面板底色与线轴细节仍有局部差异，不将局部测量通过称为整页 1:1。
- 针织关卡采用图片进度遮罩；立体毛线外观来自已确认图片。WeaveKit 网格毛线渲染保留作其他项目和无新图关卡的回退路径。
- 用户要求颜色鲜亮、柔和，避免灰褐和过低饱和。
  [鲜彩奶油配色预览](aigc/yarn-color-bright-preview-2026-11-11.png) 是概念设计，**尚未应用到工程**。
- 原版 Lottie、动画时序一致性、Android 真机手势与性能仍需单独验证。
  历史检查通过不代表这些事项已经完成。

部分工具与历史报告包含制作时的 Windows 绝对路径；在其他电脑运行工具前应检查其输入与输出路径。

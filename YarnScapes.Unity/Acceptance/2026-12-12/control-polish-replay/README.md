# 游戏控件、品牌标志与重织复测

[离线查看改动前后](index.html) · [图库页头和按钮边缘](header-buttons-390.png) · [标志和齿轮对照](brand-settings-390.png) · [运行测量](verification.json) · [透明彩色标志](design/YarnMark.png) · [齿轮源图](design/SettingsGear.svg)

五种原生窗口覆盖 16 种画面状态，共 80 对实屏。改动前图片由上版游戏再次渲染，其全部 80/80 张 PNG 与上轮原工作版本的字节一致。新标志和齿轮采用本轮游戏设计，比较左图展示原游戏的形状和色彩。

## 标志和设置入口

390×844 上，主页标志从 25 × 25 增至 34 × 34 个逻辑像素，启动标志从 52 × 52 增至 64 × 64。主页从旧图的 2 个显著色相区间变为 5 个。色相以 30° 分箱，饱和度至少 0.22 且占彩色像素至少 1%的区间参与计数。

齿轮可见控件盒从 21 × 21 变为 30 × 30，触控盒从 44 × 44 变为 48 × 48 个逻辑像素。图库、每日、收藏、编织与两种作品详情状态合计 30 次测量，最大中心移动 0.000 逻辑像素。五种比例在四个主入口都点击了触控盒距左边界一个逻辑单位的位置。每日与收藏还核实了返回后的分组、件数与续玩记录。

## 按钮边缘

七档屏幕检查 77 个控件区域。以边缘带实测像素加权，音乐开关勾选时 RGB 平均绝对误差为 4.78 → 0.77，通道差至少 16 的边缘像素占比为 12.64% → 0.03%。开关关闭时平均误差为 4.87 → 0.74，弹窗取消按钮为 0.73 → 0.12。小数缩放的部分弧边和高密度线轴仍有差异。[七档边缘指标、样本与微距](edges/README.md)

对续玩、浏览图库、返回图库、下一作品、重织、确认/取消等直边按钮，真实可达样本共 88 个。固定切线探针的孤立突点由 5 个变为 5 个。探针检查直边附近四条水平或垂直线，仅在两侧邻点 RGB 差不超过2、中心分别偏离两侧至少12/255时计数。它补充了圆角与抗锯齿的视觉检查。各控件的采点量及变化保存在 [运行测量](verification.json)。

## 重织与运行日志

最终独立 macOS Player 运行主流程通过 190/190 项检查。另一个全新进程执行专门的重织路径，通过 6/6 项检查。测试从完成收藏中的相机进入重织确认，验证取消、确认清空、选轴织入一格、保存、再次进入并检查精确针脚索引。另一个关卡的既有进度也参与核对。正常流程、专门重织和快速复拍三份 Player 日志的异常记录均为零。主流程中人为制造的 5 次测试存档写入冲突用于验证重试。

独立快速入口重复捕获四个主页，原始 PNG 字节一致 20/20。本机字体预览配置、macOS Metal 与零安全区内边距是本报告的采集条件。[主流程](after/flow-390.json) · [专项重织步骤](runtime/replay-checks.json) · [重开关卡实屏](runtime/replay-reopened-390.png) · [Editor PlayMode 正反例](replay/verification.json) · [构建摘录](runtime/build.log) · [构建源码指纹](runtime/build-sources.json)

## 直接查看

[360×800 四个主屏](pages-360.png) | [376×668 四个主屏](pages-376.png) | [390×844 四个主屏](pages-390.png) | [576×768 四个主屏](pages-576.png) | [700×740 四个主屏](pages-700.png)

|390×844 局部|原倍|放大三倍|
|---|---|---|
|启动标志|[1×](crops/startup-BrandYarn-1x.png)|[3×](crops/startup-BrandYarn-3x.png)|
|图库标志|[1×](crops/library-BrandYarn-1x.png)|[3×](crops/library-BrandYarn-3x.png)|
|设置齿轮|[1×](crops/library-SettingsIcon-1x.png)|[3×](crops/library-SettingsIcon-3x.png)|
|续玩按钮|[1×](crops/library-ContinueLast-1x.png)|[3×](crops/library-ContinueLast-3x.png)|
|收藏分组|[1×](crops/collection-MyCompleted-1x.png)|[3×](crops/collection-MyCompleted-3x.png)|
|重织确认|[1×](crops/replay-confirm-DialogConfirm-1x.png)|[3×](crops/replay-confirm-DialogConfirm-3x.png)|

## 复跑

在隔离 Unity 工程中使用 2022.3.62f2 和 Bootstrap 场景构建原生播放器。通过 --warm-control-review 可附加只读边界记录以及四个设置入口的边缘点击测试。各进程使用独立的新存档与输出目录。

```sh
"$unity" -batchmode -quit -projectPath "$project" -executeMethod YarnScapes.Editor.ApprovedWarmBuild.Build -approvedWarmBuildPath "$run/Review.app" -approvedWarmLocalFontPreview -logFile "$run/build.log"
player="$run/Review.app/Contents/MacOS/YarnScapes Offline Core"
"$player" -screen-fullscreen 0 -screen-width 720 -screen-height 1600 --approved-warm-output "$run/game" --warm-game-review --warm-control-review -logFile "$run/game.log"
"$player" -screen-fullscreen 0 --approved-warm-output "$run/replay" --warm-replay-review -logFile "$run/replay.log"
"$player" -screen-fullscreen 0 --approved-warm-output "$run/repeat" --warm-control-review -logFile "$run/repeat.log"
python3 Tools/ReviewControlPolish.py --stage before --actual "$before/game" --previous "$previous/game"
python3 Tools/ReviewControlPolish.py --stage after --actual "$run/game" --run-root "$run"
node Tools/CheckControlPolishReport.cjs Acceptance/2026-12-12/control-polish-replay
```

真实 Unity Editor PlayMode 同一路径的裁切异常从 9 次变为 0 次。生成线轴数字时，所需的 CanvasRenderer 已随组件建立，旧的已加载数字图层也会在重新启用时补全。[编辑器正反例与日志](replay/verification.json)

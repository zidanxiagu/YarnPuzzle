# 界面字体与编织线轴

[五屏交互对照](index.html) · [线轴实屏近景](spool-tray-390.png) · [文字局部](typography-390.png) · [完整测量](verification.json)

五种比例都从正式 Bootstrap 场景运行，每种拍摄 16 个状态，共 80 对实屏。左图取自上一轮最终版本，附加的旧字体测量经对应原生 PNG 的 SHA-256 核对。两版使用相同的初始存档。

## 字体调整

390 × 844 的真实组件记录显示，作品名、分区标题、月份和弹窗标题改用 Rubik Medium。字标和页面主标题保留展示字体。正文字体与编号共用 Rubik 的字形。下表为选定控件的字体和逻辑字号。

|位置|同一段文字|改动前|本轮|
|---|---|---|---|
|图库|Sunflower|Baskerville · 29.5|Rubik-Medium · 22|
|图库|Ginger Kitten|Baskerville-SemiBold · 19|Rubik-Medium · 16|
|图库|Not started|Rubik-Regular · 12.5|Rubik-Regular · 14|
|每日|No artwork scheduled|Baskerville · 26|PageRubik-Medium · 20|
|收藏 · 已完成|Pocket Camera|Baskerville-SemiBold · 28|PageRubik-Medium · 22|
|日历展开|December 2026|Baskerville · 22|PageRubik-Medium · 20|
|重玩确认|Start again?|Baskerville · 27|PageRubik-Medium · 22|
|编织|1|WarmSpoolFiguresMedium · 14|PageRubik-Medium · 16|
|编织|Yarn colors|Baskerville · 26|PageRubik-Medium · 20|
|编织|240 / 720 stitches|WarmProgressFiguresRegular · 14|WarmProgressFiguresRegular · 14|

## 线轴与画板

六个线轴编号在五种比例的 30 个可见文本框里均实测到深墨色字形像素。像素颜色落在 #232925 与纯白纸面之间，容许抗锯齿各通道 4/255 的舍入偏差。实色文字与白底的对比度为 14.84:1。换线轴后，选中环和画板当前色同步更新。托盘保留 Yarn colors，选中编号由环直接指出。

|逻辑尺寸|原托盘高度|本轮高度|本轮画板视口高度|
|---|---:|---:|---:|
|360 × 800|151.5|124.0|470.2|
|376 × 668|131.5|112.0|366.7|
|390 × 844|151.5|124.0|511.2|
|576 × 768|151.5|124.0|435.1|
|700 × 740|151.5|124.0|407.1|

## 真实交互

主流程 190 项通过，涵盖图库、每日、收藏、设置、编织、完成和确认弹窗。实际织入后保存，再次进入及使用设置、恢复标签页均通过。专门重织的 6 项检查覆盖取消、重开、上次针脚和其他关卡存档。四个主屏由另一个进程复拍，原始 PNG 的 SHA-256 在 20 帧均一致。

独立向日葵逐轴测试 50 项通过。另用单独构建的 12 色向日葵验证 86 项，包括分页、点击全部 12 个线轴和双位数的显示。额外测试将原关卡的每个染色编号拆成两个同色编号，正式目录及正式截图均使用原关卡。[12 色实屏](dense-spools/dense-spools-390.png) · [该尺寸逐轴步骤](dense-spools/checks-390.json)

在 376 × 668 的独立长名样例中，图库卡和编织标题分别跨行展示。我们直接对成图识别文字，核对最后一个词 Garden 及整段内容。相同方法核验了重织、退出、保存失败和作品不可用四个弹窗的正文。五种比例的 20 组弹窗都测量了标题至正文、正文至按钮的间距及按钮命中。[原倍文字、识别结果与截图来源](reading/inputs.json) · [光学读取](reading/observed.json) · [长标题图库](dense-spools/long-title-card-376.png) · [长标题编织页](dense-spools/long-title-weave-376.png) · [本机预览与发行包的长标题](long-display-title/verification.json)

## 字体与覆盖

[3× 和小数缩放线轴](spool-densities/README.md) · [针脚单至三位编号测试](stitch-labels/verification.json)

品牌和页主标题保留衬线预览。分区标题 20、重点卡片和弹窗标题 22、正文和主按钮及线轴编号 16、状态文字 14 个逻辑像素。[普通发行包的字体与读数验证](packaged-fonts/verification.json)

本轮对照保留 macOS 本机标题预览，可以看到标题、品牌与正文在同一场景的实际字形。普通发行构建的标题来自包内 Rubik。每张 .type.json 记录处于画面范围内的活动 Text 组件、字体资源、字号和物理边界，覆层后可能同时存在被遮住的底层标签。PageRubik 与 Rubik 使用同一套字形并独立缓存。WarmProgressFiguresRegular 使用 Rubik 的等宽数字。

[360 × 800 主屏](pages-360.png) | [376 × 668 主屏](pages-376.png) | [390 × 844 主屏](pages-390.png) | [576 × 768 主屏](pages-576.png) | [700 × 740 主屏](pages-700.png)

[主流程示例](after/flow-390.json) · [设置和标题字体原始数据](after/settings-390.type.json) · [实屏和控件位置](result.json) · [重织检查](runtime/replay-checks.json)

### 复跑

用独立工程副本构建 macOS Bootstrap Player，执行方法为 YarnScapes.Editor.ApprovedWarmBuild.Build。新旧主屏使用相同的本机字体预览，向日葵存档和五组窗口。先运行 --warm-game-review --warm-control-review --warm-type-review，再分别从全新输出目录运行 --warm-spool-review、--warm-replay-review 和普通截图模式。12 色测试仅在另一份独立源码副本中执行 --dense-copy，然后构建并运行 --warm-spool-review --warm-dense-fixture。每次均指定 --approved-warm-output 和全新的隔离目录。旧版字体坐标已按 PNG 哈希归档。如要复测它们，可在旧工作副本上仅启用 SaveTypeObservations 旁路记录，保留原有页面及旧版交互检查，运行后通过可选参数 --old-fonts 指向旧图目录。

```sh
python3 Tools/ReviewTypographySpool.py --baseline
python3 Tools/ReviewTypographySpool.py --dense-copy "$isolated_project"
python3 Tools/ReviewTypographySpool.py --ocr-inputs --run "$final_build_dir" --dense "$dense_build_dir"
swiftc Tools/ReadWarmReviewText.swift -o "$final_build_dir/read-text"
"$final_build_dir/read-text" Acceptance/2026-12-12/typography-spool-cleanup/reading/*.png > Acceptance/2026-12-12/typography-spool-cleanup/reading/observed.json
python3 Tools/ReviewTypographySpool.py --run "$final_build_dir" --dense "$dense_build_dir"
```

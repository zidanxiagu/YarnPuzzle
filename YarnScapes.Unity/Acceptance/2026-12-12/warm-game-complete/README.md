# 游戏全界面五屏验收

[打开离线对照页](index.html) · [390×844 三页对照](overview-390.png) · [每日五屏](daily-five.png) · [收藏五屏](collection-five.png) · [编织五屏](weave-five.png)

16 种界面状态共 80 张实屏，采自 Unity 2022.3.62f2 的 macOS 独立播放器与真实 Bootstrap 场景。五种逻辑视口为 360×800、376×668、390×844、576×768、700×740，物理像素为各边的 2 倍。所有截图保留完整窗口和实际存档，PNG 配套 JSON 记录原生尺寸、设备、构建标识、画面状态和文件 SHA-256。对照页默认打开 390 像素宽的每日页。

## 与确认稿的关系

|对照类型|游戏状态|验证方式|
|---|---|---|
|已锁定的 20 张确认图|图库、每日空态、收藏已完成、向日葵编织|逐张校验确认稿和依赖文件哈希，再比较原尺寸 RGBA 四通道|
|本次从同一可点击原型导出的 20 张设计对照|全局设置、已完成相机详情、进行中收藏、编织设置|Chrome 在对应视口和 DPR 下渲染原设计文件，记录原型 URL 参数、浏览器版本和每图哈希|
|40 张原生状态图|启动品牌页、日历展开、收藏空态、退出确认、重玩确认、作品不可用、保存失败、刚刚完成|检查实际层级、导航、按钮、存档和原生尺寸。这些状态没有独立设计对照图|

设置页保留了正式游戏的两个图库筛选项。详情页保留了下一作品、重玩及回图库的入口。从收藏进入时，顶部返回按钮回到原来的收藏分组。刚刚完成画面还会显示完成提示。各状态在离线页内可单独查看。

## 全屏像素测量

五种比例按其物理像素数加权。每个页面总计 7,314,784 个像素，任何一个 RGBA 通道的一级差异都会计入。下表中的一致率表示四通道完全相同的像素占比。

|原确认图|完全相同像素占比|不同像素数|逐张全屏完全相同|
|---|---:|---:|---:|
|图库|89.83%|744,232|0/5|
|每日|98.16%|134,783|0/5|
|收藏|92.83%|524,376|0/5|
|编织|82.26%|1,297,749|0/5|

图库与上一轮已交付的五张真实游戏图库逐像素一致。图库、每日、收藏的整个底栏在 15 个对照里逐像素一致。图库分类栏在 5 个对照里逐像素一致。编织棋盘区域不同像素占 31.18%，线轴区占 12.38%。作品针脚、已填色的实际位置、可选线轴和原生渲染细节影响这些差异。各区域的范围和每档计数见 [测量数据](result.json)。原二十图的严格 RGBA 门禁结果为 0/20，全部二十组通过了原尺寸及存档状态校验。[严格门禁报告](strict-report.json)

## 实际交互

每个窗口检查 30 项，一次全矩阵共 150 项。两次独立进程共通过 300 项检查。80/80 对实屏逐像素一致。测试通过 Unity EventSystem 射线命中实际按钮和棋盘，核对从磁盘重新加载的设置与针脚索引。物品缺失用正常的打开作品入口传入不存在的目录 ID。退出确认通过游戏正常的返回处理函数触发。保存错误由隔离存档的临时目标冲突触发，随后恢复测试目录再点重试。打开日历、切换月份、回收藏、开关双向保存、撤销/确认重玩、点最后一针完工及打开下一作品都实际执行。五种启动图来自调整播放器分辨率后重新加载同一个 Bootstrap 场景的品牌展示帧。

所有比例使用同一组基础存档。相机已完成，水獭与向日葵进行中，向日葵已织 240/720 针、选择第 4 号线轴。空收藏和启动使用空存档。最后一针用只缺一针的相机记录进入真实关卡，以真实指针填完并验证磁盘记录。空目录和失败注入均限制在测试存档内。

- [截图及每个窗口的交互记录](actual/) · [五档视觉对照和测量](result.json) · [独立进程复拍](repeatability.json)
- [普通发行配置与高分辨率视口](runtime-checks.json) · [编织手势和线轴专项](weave-interaction/verification.json) · [高分辨率字体图集检查](font-atlases/verification.json)
- [构建日志摘录](logs/build.log) · [播放器日志](logs/player.log) · [构建源文件指纹](build-sources.json) · [离线页面自检](browser-check.json)
- [补充设计原图与文件指纹](prototype/source.json)

普通发行另行通过 150/150 项相同交互检查。在 1080×2340 与 2160×4680 的 Game View 中，每种尺寸经过四次标签往返后，图库均与首次展示逐像素一致，每日、收藏与图库的实际 Canvas 和底栏边界一致。

本轮截图包启用本机 CoreText 预览，使用该 Mac 已安装的 Baskerville 和 Baskerville Semibold。项目没有随包分发这两款字体的授权字体文件，普通发行使用项目内置 Rubik 路径。实屏的安全区在这些桌面窗口内均为零内边距，移动设备刘海、系统栏与具体厂商字体仍需相应设备覆盖。

## 复跑

在隔离的 Unity 工程副本中保留同版本的 Assets、Packages、ProjectSettings。以下命令在 YarnScapes.Unity 项目目录运行，macOS 需要登录桌面、Unity 2022.3.62f2、Google Chrome，以及安装 Pillow 的 Python 3。路径可按本机环境调整。两次截图使用不同的空输出目录。

```sh
project="/absolute/path/to/isolated-unity-project"
run="/absolute/path/to/new-run"
archive="$run/report"
mkdir -p "$archive/prototype"
unity="/Applications/Unity/Hub/Editor/2022.3.62f2/Unity.app/Contents/MacOS/Unity"
"$unity" -batchmode -quit -projectPath "$project" \
    -executeMethod YarnScapes.Editor.ApprovedWarmBuild.Build \
    -approvedWarmBuildPath "$run/Review.app" -approvedWarmLocalFontPreview \
    -logFile "$run/build.log"
player="$run/Review.app/Contents/MacOS/YarnScapes Offline Core"
"$player" -screen-fullscreen 0 -screen-width 720 -screen-height 1600 \
    --approved-warm-output "$archive/actual" --warm-game-review -logFile "$run/player.log"
"$player" -screen-fullscreen 0 -screen-width 720 -screen-height 1600 \
    --approved-warm-output "$run/repeat" --warm-game-review -logFile "$run/repeat.log"
node Tools/CaptureWarmSupplementaryDesign.cjs "$archive/prototype"
python3 Tools/ReviewWarmGame.py "$archive" --repeat "$run/repeat"
```

以上复跑工具重新生成截图、原型对照、差异图、测量与复拍报告。若需将原二十图作为严格零差异门禁独立调用，运行 `python3 Tools/VerifyApprovedWarmUI.py --actual "$archive/actual" --output "$run/strict"`。只要有一个像素不同，严格门禁便返回非零退出码。

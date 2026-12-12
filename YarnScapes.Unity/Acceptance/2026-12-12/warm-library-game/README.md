# 正式图库 · 五种比例验收

[打开离线并排对比](index.html) · [390 × 844](library-390-comparison.webp) · [576 × 768](library-576-comparison.webp) · [700 × 740](library-700-comparison.webp)

真实游戏从 Bootstrap 启动。五种屏幕比例的完整分类栏和底部导航均与确认稿逐像素一致。整页零容差对比通过 0/5，共 744,232 / 7,314,784 像素有差异；续玩区域、作品卡及标题仍能测到差异。报告可分别切换整页、图库标题、分类栏、续玩、第一张作品卡、完整底栏和三个导航图标。

| 逻辑视口 | 整页不同像素 | 差异比例 | 分类栏不同像素 | 底栏不同像素 | 交互通过 |
| --- | ---: | ---: | ---: | ---: | ---: |
| 360 × 800 | 145,004 | 12.59% | 0 | 0 | 14/14 |
| 376 × 668 | 119,367 | 11.88% | 0 | 0 | 24/24 |
| 390 × 844 | 156,460 | 11.88% | 0 | 0 | 14/14 |
| 576 × 768 | 171,905 | 9.72% | 0 | 0 | 14/14 |
| 700 × 740 | 151,496 | 7.31% | 0 | 0 | 14/14 |

交互检查覆盖 14 件真实作品的顺序与筛选、续玩已绣 240/720 格的向日葵、打开作品、设置及底部导航往返。376 × 668 额外确认横滑可选 Food、隐藏已完成作品后显示 13 件、恢复设置后回到 14 件、相机可打开完成页，以及退出弹窗的两个按钮均在安全区内。三次真实指针拖动可到达最后一件作品，入关后返回能保留原浏览位置。[短屏交互日志](actual/library-376.interactions.json)

macOS Unity 2022.3.62f2 的同一预览构建以全新隔离存档冷启动两次。两次的五张原始 PNG、截图元数据与交互记录均逐字节一致。DPR 2、完整窗口安全区，用 ScreenCapture.CaptureScreenshotAsTexture 直接读回。编译标记 YARNSCAPES_LOCAL_FONT_PREVIEW 仅启用本机 CoreText 的 Baskerville 和 Baskerville-SemiBold，Development Build 关闭。[两轮哈希](repeatability.json) · [图库运行元数据](actual/library-390.json) · [区域测量](report.json)

普通发行配置的交互冒烟同样通过 80/80，标题使用 Rubik Medium / Bold 回退。工程没有打包 Baskerville 字体文件。[360](release-fallback/library-360.interactions.json) · [376](release-fallback/library-376.interactions.json) · [390](release-fallback/library-390.interactions.json) · [576](release-fallback/library-576.interactions.json) · [700](release-fallback/library-700.interactions.json)

## 复跑

从 Unity 工程根目录执行。PROJECT 指向同版本源码的独立 Unity 工程，OUT 指向一个新目录。报告生成器会核对确认图哈希、两种字体来源、窗口和存档状态。

```sh
PROJECT="$PWD"
OUT="/private/tmp/warm-library-game-new"
UNITY="/Applications/Unity/Hub/Editor/2022.3.62f2/Unity.app/Contents/MacOS/Unity"
mkdir "$OUT"
"$UNITY" -batchmode -quit -projectPath "$PROJECT" -executeMethod YarnScapes.Editor.ApprovedWarmBuild.Build \
  -approvedWarmLocalFontPreview -approvedWarmBuildPath "$OUT/Bootstrap.app" -logFile "$OUT/build.log"
"$OUT/Bootstrap.app/Contents/MacOS/YarnScapes Offline Core" -screen-fullscreen 0 -screen-width 720 -screen-height 1600 \
  --approved-warm-output "$OUT/actual" --warm-library-review -logFile "$OUT/player.log"
python3 Tools/ReviewWarmLibraryGame.py "$OUT"
```

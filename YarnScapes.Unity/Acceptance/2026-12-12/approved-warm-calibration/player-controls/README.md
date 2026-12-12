# 独立 macOS Player 的图库控件实屏

独立场景 ApprovedWarmControlPlayer 将当前分类栏、底栏图标和底框组合在同一个 Unity 世界空间 Canvas 中，由实际窗口通过 ScreenCapture.CaptureScreenshotAsTexture 采集原尺寸 RGBA。图库的其他区域留空。五种比例均为 DPR 2，在本机 macOS Metal 玩家窗口、四边安全区为零的条件下验证。

每屏先点五个分类并回到 All，再点三个导航按钮并回到 Library。25 次分类点击、15 次导航点击均按预期更新状态。五条完整分类栏和十五个图标槽合计 493,272 个像素，实测 RGBA 差异为零。五份完整窗口截图及其状态记录在两次独立冷启动后逐字节相同。[区域报告](result.json) · [独立冷启动哈希](repeatability.json)

| 逻辑视口 | 独立 Player 实屏 | 运行态数据 |
| --- | --- | --- |
| 360 × 800 | [720 × 1600](library-360.png) | [事件与来源](library-360.json) |
| 376 × 668 | [752 × 1336](library-376.png) | [事件与来源](library-376.json) |
| 390 × 844 | [780 × 1688](library-390.png) | [事件与来源](library-390.json) |
| 576 × 768 | [1152 × 1536](library-576.png) | [事件与来源](library-576.json) |
| 700 × 740 | [1400 × 1480](library-700.png) | [事件与来源](library-700.json) |

## 复跑

从 Unity 项目根目录执行。PROJECT 应指向待测源码的独立工作区。OUT 需要是一个新路径。构建命令仅在批处理模式下运行，临时创建独立测试场景，专用编译标记只传给本次构建。启动时只需传入输出目录，Player 会等待 Unity 的启动画面退场后采集。

```sh
PROJECT="$PWD"
OUT="/private/tmp/yarn-warm-control-run"
UNITY="/Applications/Unity/Hub/Editor/2022.3.62f2/Unity.app/Contents/MacOS/Unity"
python3 Tools/CheckApprovedWarmControlPlayer.py --fixture "$OUT"
YARN_WARM_CONTROL_APP="$OUT/Controls.app" "$UNITY" -batchmode -quit -projectPath "$PROJECT" \
  -executeMethod YarnScapes.Editor.ApprovedWarmControlPlayerBuild.Build -logFile "$OUT/build.log"
"$OUT/Controls.app/Contents/MacOS/YarnScapes Offline Core" \
  -screen-fullscreen 0 -screen-width 720 -screen-height 1600 \
  --warm-controls-output "$OUT" -logFile "$OUT/player.log"
python3 Tools/CheckApprovedWarmControlPlayer.py --captures "$OUT"
```

[专用 Player 入口](../../../../Assets/Scripts/Presentation/Blueprint/ApprovedWarmControlPlayer.cs) · [隔离构建器](../../../../Assets/Editor/UIFidelity/ApprovedWarmControlPlayerBuild.cs) · [状态和 RGBA 校验工具](../../../../Tools/CheckApprovedWarmControlPlayer.py)

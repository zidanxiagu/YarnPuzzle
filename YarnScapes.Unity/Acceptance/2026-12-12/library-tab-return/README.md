# 图库底栏返回 · 游戏实屏

[打开离线九种视口对照](index.html) · [用户反馈效果的 2160 × 4680 复现](2160x4680-comparison.webp) · [1080 × 2340 预设](1080x2340-comparison.webp)

复现使用真实 Bootstrap 入口和与反馈图相同的作品状态。猫、相机已完成，推荐作品是未开始的水獭，图库共有 14 件作品。独立参数 `--library-tab-proof` 只提供隔离存档、窗口尺寸、输入事件和测量，运行中未传入 `--approved-warm-output`。所有 PNG 均直接取自游戏屏幕帧缓冲。

在 2160 × 4680 的真实固定分辨率 Game View 中，修复前根 Canvas 倍率为 2，图库占宽 62.04%，14 件作品全部完整可见。修复后倍率为 6，占宽 100%，首屏可见 4 件，其中 2 件完整可见。1080 × 2340 模拟预设从倍率 2 修正为 3，首屏可见数从 6 件恢复为 4 件。1290 × 2796 和与附件完全同比例的 1272 × 2812 也实测通过。

| 原生像素尺寸 | 运行环境 | Canvas 倍率 | 图库占屏宽 | 首屏可见作品 | 修复后滑至末件所需手势 |
| --- | --- | ---: | ---: | ---: | ---: |
| 2160 × 4680 | 编辑器 Game View | 2 → 6 | 62.04% → 100.00% | 14 → 4 | 3 |
| 1080 × 2340 | 编辑器 Game View | 2 → 3 | 100.00% → 100.00% | 6 → 4 | 3 |
| 1290 × 2796 | 编辑器 Game View | 2 → 3 | 100.00% → 100.00% | 8 → 6 | 2 |
| 1272 × 2812 | 编辑器 Game View | 2 → 3 | 100.00% → 100.00% | 8 → 6 | 2 |
| 720 × 1600 | macOS Player | 2 → 2 | 100.00% → 100.00% | 4 → 4 | 3 |
| 752 × 1336 | macOS Player | 2 → 2 | 100.00% → 100.00% | 4 → 4 | 3 |
| 780 × 1688 | macOS Player | 2 → 2 | 100.00% → 100.00% | 4 → 4 | 3 |
| 1152 × 1536 | macOS Player | 2 → 2 | 100.00% → 100.00% | 4 → 4 | 3 |
| 1400 × 1480 | macOS Player | 2 → 2 | 95.71% → 95.71% | 4 → 4 | 4 |

每种尺寸先记录初次进入，然后通过 EventSystem 在原生 UGUI 上顺序点按「每日 → 图库」「收藏 → 图库」各两轮。修复后共 36 次返回、72 次底栏点击，各视口的四次返回图均与该视口首次进入的完整 PNG 字节相同。四个高分 Game View 的修复前画面也同样稳定，说明反馈中的桌面化尺度可以在返回路线中重现。这次测量未观察到每点一次底栏就继续变小。

对修复后的全部 45 份图库状态，尺寸稳定后的连续帧都保留同一个 Canvas 实例。真实指针拖动能改变列表位置，2 至 4 次手势就能让第 14 件作品的实际 Button 成为射线命中目标。最宽的近方形平板保留双侧留白，实测内容占宽 95.71%。[逐次截图哈希、内容宽度和按钮测量](report.json)

五种普通 macOS Player 视口的修复前后原始 PNG 均逐字节相同。工程的五屏确认图回归另有独立归档。[原五屏视觉与交互复验](approved-five-regression.json)

高分窗口在本机 macOS 桌面受操作系统限制，无法提供超过 1938 像素高的常规独立窗口。四项高分证据来自 Unity 2022.3.62f2 真正的固定分辨率 Game View 与 Bootstrap Play Mode，五项较低尺寸证据来自独立 macOS Player。所有九种均记录实际帧缓冲尺寸。尚未在实体 iPhone 或 Android 手机上运行本组自动化。

## 复跑

使用独立工程副本。四个高分视口需有图形界面的 Editor，命令会进入 Bootstrap Play Mode 并在完成后退出。输出目录应为新路径。

```sh
UNITY="/Applications/Unity/Hub/Editor/2022.3.62f2/Unity.app/Contents/MacOS/Unity"
"$UNITY" -projectPath "$PROJECT" -executeMethod YarnScapes.Editor.LibraryTabGameViewProof.Run \
  --library-tab-proof "$OUT_EDITOR" --tab-proof-sizes 1080x2340,1290x2796,1272x2812,2160x4680 -logFile "$OUT_EDITOR_LOG"
"$UNITY" -batchmode -quit -projectPath "$PROJECT" -executeMethod YarnScapes.Editor.ApprovedWarmBuild.Build \
  -approvedWarmBuildPath "$APP" -logFile "$OUT_BUILD_LOG"
"$APP/Contents/MacOS/YarnScapes Offline Core" -screen-fullscreen 0 -screen-width 720 -screen-height 1600 \
  --library-tab-proof "$OUT_PLAYER" --tab-proof-sizes 720x1600,752x1336,780x1688,1152x1536,1400x1480 -logFile "$OUT_PLAYER_LOG"
```

相同探针应用于修复前后源码，生成四组输出后，在 Unity 工程根目录使用对照工具汇总测量和截图。

```sh
python3 Tools/ReviewLibraryTabReturn.py --before-editor "$BEFORE_EDITOR" --after-editor "$AFTER_EDITOR" \
  --before-player "$BEFORE_PLAYER" --after-player "$AFTER_PLAYER" --output "$REPORT"
```

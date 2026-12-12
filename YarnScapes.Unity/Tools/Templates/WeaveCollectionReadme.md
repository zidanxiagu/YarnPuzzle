# 编织和收藏五屏对照

[打开整页和局部对照](index.html) · [分区原始数据](result.json)

五种逻辑视口为 360×800、376×668、390×844、576×768、700×740，DPR 均为 2。设计源为已锁定的十张完整确认图。替换前照片和存档记录来自上一轮 warm-game-complete 独立 Unity 构建。编织对准向日葵 240/720 针、4 号线轴及相同的 240 个针脚索引哈希，收藏对准已完成分组和一件相机作品。

## 最终数据

[编织五屏](weave-five.png) · [收藏五屏](collection-five.png) · [390×844 局部对照](details-390.png)

{{MEASUREMENTS}}

## 指标和范围

- 严格相同率要求 RGBA 四通道完全相同。表格同时列出 RGB 三通道的相同率。JSON 还保留 Alpha 唯一变化、RGB 显著差异与 Alpha 误差均值所需的整数计数。
- RGB 平均绝对色差取三个颜色通道差值的绝对值求均值，范围 0 到 255。显著差异指任一通道绝对差达到 16。两个指标分别反映平均强度和较大差距的覆盖面积。
- 所有区域取自确认稿的布局 JSON，先用 DPR 转为原生像素，再向外取整并裁至视口。五屏合计按每个区域的物理像素数加权。
- 针脚和相机以确认稿图片矩形内可见的非图垫色像素为掩膜。地面只统计图垫和图内空白。彩色针脚的定义为 RGB 最大值与最小值之差超过 28，其余为低彩度针脚。实际保存的填色状态由存档和棋盘元信息单独验证。
- 线轴图形按六个素材矩形统计，编号按六个徽章矩形统计。字形只统计徽章中央 65% 半径内偏离该徽章平涂色的确认图像素。选中环来自 4 号线轴的确认稿椭圆和 2 逻辑像素内描边，边缘各留一个物理像素供抗锯齿计算。
- 卡片外框排除图垫与文字区，图垫排除相机图案。整卡、标题、类型、打开作品、分组控件、浏览按钮及底栏另行测量。区域之间可以重叠，不可把它们的像素数相加作为全页总数。
- 局部图使用完整原始帧的同一坐标裁切。只有界面上显示的预览随窗口缩放，数值比较不平移、不缩放、不进行色彩拟合。

## 复跑

使用项目内 Tools/ReviewWeaveCollection.py，依赖 Python 3、NumPy 与 Pillow。先运行下列命令重建旧图测量。

```sh
python3 Tools/ReviewWeaveCollection.py --stage before
```

原先的独立播放器通过本轮采集入口重拍的十帧，与上一轮归档的 PNG 文件哈希全部一致。[基准复拍记录](baseline-replay.json)

分别在阶段一和最终源码的隔离工程构建正式 Bootstrap 场景的 macOS 独立 Player，用与上一轮相同的本机 Baskerville 字体预览配置。两次输出各选一个全新目录。

```sh
"$unity" -batchmode -quit -projectPath "$project" \
  -executeMethod YarnScapes.Editor.ApprovedWarmBuild.Build \
  -approvedWarmBuildPath "$run/Review.app" -approvedWarmLocalFontPreview -logFile "$run/build.log"
"$run/Review.app/Contents/MacOS/YarnScapes Offline Core" \
  -screen-fullscreen 0 -screen-width 720 -screen-height 1600 \
  --approved-warm-output "$run/actual" -logFile "$run/player.log"
python3 Tools/ReviewWeaveCollection.py --stage stage1 --actual "$first/actual"
"$last/Review.app/Contents/MacOS/YarnScapes Offline Core" \
  -screen-fullscreen 0 -screen-width 720 -screen-height 1600 \
  --approved-warm-output "$last/journey" --warm-game-review -logFile "$last/journey.log"
python3 Tools/ReviewWeaveCollection.py --stage final --actual "$last/actual" --journey "$last/journey"
node Tools/CheckWeaveCollectionReport.cjs Acceptance/2026-12-12/weave-collection-alignment
```

两次 Player 均使用自动生成的独立存档。工具核对确认稿锁、实际帧与 JSON 的 SHA-256、原生尺寸、场景、游戏状态和参考图覆盖层状态后才生成报告。

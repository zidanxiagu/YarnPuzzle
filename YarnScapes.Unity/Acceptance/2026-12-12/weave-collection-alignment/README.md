# 编织和收藏五屏对照

[打开整页和局部对照](index.html) · [分区原始数据](result.json)

五种逻辑视口为 360×800、376×668、390×844、576×768、700×740，DPR 均为 2。设计源为已锁定的十张完整确认图。替换前照片和存档记录来自上一轮 warm-game-complete 独立 Unity 构建。编织对准向日葵 240/720 针、4 号线轴及相同的 240 个针脚索引哈希，收藏对准已完成分组和一件相机作品。

## 最终数据

[编织五屏](weave-five.png) · [收藏五屏](collection-five.png) · [390×844 局部对照](details-390.png)

已核对 10 张独立 Unity 实屏的尺寸、存档状态和构建来源。RGB 平均色差下降 10/10，整页 RGBA 完全相同 0/10。

|五屏加权区域|严格相同率，前 → 后|RGB 平均色差，前 → 后|显著差异占比，前 → 后|
|---|---:|---:|---:|
|编织整页|82.26% → 84.27%|1.868 → 0.992|3.11% → 1.31%|
|可见针脚|0.00% → 11.96%|4.770 → 2.098|11.02% → 1.99%|
|画板外框|99.08% → 99.77%|0.154 → 0.002|0.49% → 0.00%|
|线轴图形|32.82% → 33.59%|5.729 → 2.549|15.67% → 9.03%|
|六枚编号|80.28% → 90.08%|13.549 → 0.995|16.48% → 3.46%|
|编号中心字形|19.99% → 72.54%|63.369 → 0.131|69.63% → 0.00%|
|选中环|36.97% → 74.95%|39.362 → 1.430|50.41% → 6.01%|
|进度轨道|96.03% → 98.76%|2.858 → 0.269|3.65% → 0.60%|
|收藏整页|92.83% → 93.85%|2.351 → 1.141|2.79% → 1.19%|
|相机图案|0.17% → 7.59%|7.929 → 1.086|20.80% → 0.03%|
|整张收藏卡|83.72% → 85.48%|3.212 → 0.729|4.55% → 0.82%|
|收藏分组|93.94% → 96.91%|3.065 → 1.860|3.81% → 2.29%|
|相机标题|86.84% → 92.10%|17.825 → 3.975|11.79% → 5.34%|
|Browse 按钮|92.47% → 96.99%|7.787 → 2.394|6.81% → 2.48%|

进度轨道的平均色差从第一阶段的 5.421 降至 0.269。

从编号更新前到最终构建，六枚徽章的平均色差由 4.136 变为 0.995，字形掩膜由 29.383 变为 0.131。五种编织画面的编号矩形外共 5,142 像素变化，其中 4,582 个在选中环边带。选中素材框以外的 52 个变化像素中，有 52 个在紧邻的一物理像素边带，边带外余 0 个。收藏 PNG 字节相同 5/5。[两次候选直接比较](final/figure-regression.json) · [六枚编号放大图](numbers-390.png)

|原生逻辑视口|编织整页 RGB 色差，前 → 后|收藏整页 RGB 色差，前 → 后|
|---|---:|---:|
|360×800|2.600 → 1.020|3.354 → 1.663|
|376×668|2.585 → 1.352|2.912 → 1.923|
|390×844|1.841 → 1.110|2.812 → 1.131|
|576×768|1.650 → 0.949|2.114 → 0.889|
|700×740|1.319 → 0.763|1.430 → 0.691|

图库 PNG 与上一轮游戏字节相同 5/5。每日页 Browse 按钮以外变化 0 像素。按钮四物理像素边带的平均色差从 52.845 变为 0.004。[共享界面回归](shared/regression.json)

独立主流程交互通过 150/150。两次独立游戏进程的原始 PNG 字节相同 10/10。[主流程和复拍](final/journey.json)

本机预览使用 macOS 已安装的 Baskerville，采集窗口四侧安全区均为零。

[阶段一原生数据](stage1/metrics.json) · [最终原生数据](final/metrics.json) · [离线交互检查](browser-check.json)

[针脚玩法](stitches/verification.json) · [线轴耗线与恢复](spool-supply/verification.json) · [缩略图状态](thumbnail/verification.json)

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

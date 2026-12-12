# 按钮的按压、回弹与取消

[实际按钮的四个状态](button-phases.png) · [操作与网格读数](interactions.json) · [完整实屏指纹与像素核对](verification.json)

使用 Unity 2022.3.62f2 的独立 macOS Metal Player，在 390 × 844 逻辑视口、780 × 1688 原生像素下完成 26 项检查。八个游戏画面中的活动按钮都接入了同一反馈。分类、底栏、设置入口、作品卡、音乐开关、确认弹窗、每日浏览按钮、收藏分组均实测了按住时的图形尺寸、复位尺寸和命中区。

正式输入模块实际处理了作品卡拖动、按住后移出、三次快速点按、键盘提交、禁用与重新显示。时间缩放设为 0 时，线轴的可见网格仍压缩并短暂越过原尺寸，随后准确复位。整个过程保留向日葵原先的 240/720 针和 4 号选中轴。

复位时新版整屏与按压前的 RGBA 差异为 0 像素。按住时，续玩按钮和线轴分别改变 29108、6978 个像素，变化范围保存在度量文件中。上图来自原生截图同一坐标的原倍裁片。

## 运行与查看

使用 Tools/RunApprovedWarmScaffold.sh 所用 Unity 版本和独立工程副本，以 YarnScapes.Editor.ApprovedWarmBuild.Build 构建 Bootstrap macOS Player。然后在独立输出目录中运行下面命令。

```sh
"$player" -screen-fullscreen 0 -screen-width 780 -screen-height 1688 --approved-warm-output "$fresh_output" --warm-motion-review -logFile "$fresh_output.log"
python3 Tools/ReviewWarmButtonMotion.py "$fresh_output" Acceptance/2026-12-12/navigation-motion/button-motion
```

[静止的线轴](spool-rest.png) · [按住](spool-held.png) · [回弹](spool-rebound.png) · [复位](spool-released.png) · [Player 日志](player.log)

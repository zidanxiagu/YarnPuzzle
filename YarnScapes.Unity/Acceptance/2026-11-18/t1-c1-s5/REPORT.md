# T1+C1 / A / S5 游戏内实现

**后续评审：视觉未通过。** 下述 39 项通过仅覆盖功能与所选颜色字段，不能证明效果图还原。
问题定位、原生脚手架及新的视觉门禁见 [后续报告](../ui-fidelity/REPORT.md)。

日期：2026-11-18。Unity 2022.3.62f2，macOS / Apple M1 Max，540 × 960 竖屏 Player。

## 实现内容

- T1：内置 Fredoka Medium / Bold 圆润字体，标题、按钮和正文分级。
- C1：深蓝文字 `#17345C`，珊瑚主按钮使用奶油白文字 `#FFF7E6`。
- A：珊瑚色主按钮 `#F66B55`，带高光、底边厚度、按压下沉、悬停及禁用反馈。
- S5：蜂蜜金 `#FFC847` 用于导航、分类、收藏筛选和线轴选中态；深蓝文字/图标与勾选标识辅助区分状态。
- 浅天蓝背景、近白面板、边框和阴影形成层次；进度条使用青色局部对比。
- 首页继续编织、真实作品卡片、游戏内返回/设置/缩放/保存/重置、收藏筛选、每日页和确认弹窗使用同一套控件。

核心样式位于 `Assets/Scripts/Presentation/YarnTheme.cs`；`ToySurface`、
`ThemeButtonFeedback` 和 `YarnIcon` 提供原生 UGUI 控件表现。WeaveKit 的选中格与数字颜色
通过 `PresentationSettings` 注入；默认值保留原表现，避免改变独立接入项目。

## 实际运行画面

以下均为构建后的 Unity Player 截图，不是概念图。

| 首页 | 游戏 | 收藏 |
| --- | --- | --- |
| ![首页](visual-final/01-home.png) | ![游戏](visual-final/03-gameplay.png) | ![收藏](visual-final/05-collection.png) |

[毛线放大](visual-final/03b-gameplay-detail.png) · [按钮按下](visual-final/02-button-pressed.png) ·
[进行中](visual-final/04-in-progress.png) · [每日页](visual-final/06-daily.png) · [设置](visual-final/07-settings.png)

视觉截图通过显式 `--theme-output` 参数生成独立存档，含六件完成作品及一件约 68% 的作品，
便于展示收藏和继续编织状态。普通启动不生成这些记录。实际游戏始终读取玩家自己的存档。
截图使用项目现有的关卡图片及 V9 毛线显示材质；概念图中的鲸鱼等插画未替换到关卡。

## 验证结果

Mac 构建成功，0 错误、0 警告。39 项运行检查全部通过：视觉与控件 14 项、真实编织流程 19 项、独立进程重启 6 项。正常用户存档前后一致。

## 可重复验证

在 Unity 菜单运行 **YarnScapes / Build T1 C1 Mac Preview**，产物为
`Builds/YarnScapes-T1C1.app`，构建结果见 [build.json](build.json)。

以该应用的 `Contents/MacOS/YarnScapes Offline Core` 为可执行文件，附加
`-screen-fullscreen 0 -screen-width 540 -screen-height 960` 及下列参数：

1. `--theme-output <独立视觉输出目录>`：字体、主题颜色、实际按压、导航、截图和正常存档未变化检查。
2. `--framework-acceptance-output <全新独立流程输出目录>`：真实 UGUI 导航、编织、保存、恢复、完成、取消重玩及资源缺失处理。
3. `--framework-acceptance-output <上一步同一目录> --framework-resume`：单独重启进程后检查进度、完成记录和设置。

视觉检查报告：[theme-checks.json](visual-final/theme-checks.json)。
流程报告：[runtime_checks.json](runtime/runtime_checks.json)。
重启报告：[resume_checks.json](runtime/resume_checks.json)。
汇总：[validation-summary.json](validation-summary.json)。

测试只写入输出目录中的独立进度；正常用户存档前后做一致性检查。
本次覆盖 macOS Player；Android 真机触摸、性能和原版动画一致性不在本次验证范围。

## 字体来源

Fredoka 来自 [Google Fonts 官方仓库](https://github.com/google/fonts/tree/main/ofl/fredoka)，
采用 SIL Open Font License 1.1。工程内保留许可证与原始字体 SHA-256；
从可变字体生成 Medium 500 / Bold 700 静态实例，宽度轴为 100。

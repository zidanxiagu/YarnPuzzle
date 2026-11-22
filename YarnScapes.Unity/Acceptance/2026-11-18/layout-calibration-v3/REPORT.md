# 正式 UI 尺寸、文字与排版校准 v3

本轮直接修改正式 Bootstrap 页面。保持 T1+C1、珊瑚色主按钮和 S5 蜂蜜色选中态。
三页 123 个控件框已对齐现有参考测量契约；24 段相同文案的可见字形位置/尺寸误差为 0–1 px。
这是尺寸与排版的局部验收，不是整页美术、字体笔画或毛线质感的 1:1 结论。

## 直接查看

- [三页可调透明度叠图](comparison.html)：切换首页/游戏/收藏、参考/实际/并排、50%/100% 显示，点击测量行定位。
- 原生正式页面：[首页](final/native/home.png)、[游戏页](final/native/gameplay.png)、[收藏页](final/native/collection.png)。
- [长屏首页实际截图](final-tall/01-home.png)：390×844，画板等比居中，额外空间留在画板外。
- [无存档首页](framework-final/01_library.png)：引导标题和开始按钮完整显示，不通过缩小字号容纳。
- [结构化测量摘要](measurement-summary.json)、[标准屏完整测量](final/layout-report.json)、[长屏完整测量](final-tall/layout-report.json)。

## 根因与修正

| 根因 | 工程修正 |
| --- | --- |
| 画板高度按屏幕比例增加，卡片/棋盘随之拉高，内部间距改变 | `ReferenceArtboard` 固定 941×1672，仅按 safe-area 等比缩放；扩展区域在画板之外 |
| 使用字号数值代替可见字形大小，字体 ascender/descender 与贴图透明边缘未计入 | `ReferenceLabel` 根据参考 PNG 中的字形边界校准字宽、字高和基线，保留原生动态 Text |
| 自定义标题字号、按字数缩小、手写局部矩形覆盖参考尺寸 | 正式页面读取同一布局契约；卡片采用固定文字比例，收藏标题左对齐，超长作品名使用省略 |
| 按钮 PNG 含透明边缘和阴影，正确的 122 px 控件只显示约 110 px 按钮 | Sprite 使用不含扩散阴影的主体边界，文字与图标仍独立；首页按钮可见高度现为 122 px，参考 121 px |
| 图标自身有内边距，RectTransform 相同但可见图标偏小 | 原生图标按实际顶点包围盒适配参考尺寸 |
| 线轴区域无法同时完整显示六个，编号和选中标记偏小 | 重设线轴盒子、零额外布局间隔、编号/标记大小，保留真实滚动并补右侧翻动按钮 |
| 新玩家首页采用比续玩状态更长的文案 | 首次进入使用 “Start weaving / LET'S WEAVE”，固定文字比例下完整显示；增加无截断检查 |

## 测量证据

坐标原点为左上角，单位为 941×1672 设计像素。生产测量来自实际运行的 `ReferenceElement` 节点。
截图由 Camera 直接渲染到原生尺寸 RenderTexture，不是把 540×960 截图拉大。
字体检查直接读取 PNG 像素，避免“文字框一样大就算通过”。

| 检查 | 实测结果 | 检查阈值 |
| --- | --- | --- |
| 控件矩形（首页 50、游戏 23、收藏 50） | 123/123，最大坐标/尺寸偏差 0 px | ≤0.5 px |
| 相同文案的可见字形（12+5+7） | 24/24，最大偏差 1 px | ≤2 px |
| 首页珊瑚按钮可见边缘 | 最大偏差 1 px | ≤4 px |
| 游戏页珊瑚按钮可见边缘 | 最大偏差 2 px | ≤4 px |
| 收藏页珊瑚按钮可见边缘 | 最大偏差 4 px | ≤4 px |
| 540×960 与 390×844 两种实际窗口 | 两组原生布局/文字检查均通过，实际窗口保留等比画板 | 不拉伸内部布局 |

例如首页 “Continue weaving” 的可见宽度从 v2 约 **403 px** 恢复到 **480 px**，
当前参考与实际均为 `[232,328,480,50]`；首页 “Library” 均为 `[316,127,313,79]`。
旧数据见 [v2 字形测量](v2-text-measurement.txt)，旧截图按设计像素换算，仅作为改动前诊断。
参考图哈希、当前截图哈希和所有节点逐项结果记录在完整测量 JSON 中。

37 个文字样式来自锁定的参考图。24 段内容相同的文案进入像素边界对比；其余真实作品名、统计值
内容不同，沿用相同文字比例/基线并记录原文与实际显示文案，不冒充同内容像素一致。
游戏/收藏页参考的旧青色选中态在生产中保持用户之后选定的 S5 蜂蜜色。

## 交互与构建

Unity 2022.3.62f2 Mac 构建成功，0 errors、0 warnings，见 [build.json](build.json)。
两种屏幕各通过 23 项主题/点击检查，包含分类、按钮按压、六线轴后的翻动入口、保存、返回和收藏：
[标准屏](final/theme-checks.json)、[长屏](final-tall/theme-checks.json)。
最终构建的真实编织流程 21 项、独立进程重启恢复 6 项均通过，结果见 [流程检查](framework-final/runtime_checks.json) 和 [重启检查](framework-final/resume_checks.json)。
所有验收使用独立目录内的存档，不修改正常玩家存档。

最后一次构建只调整了无存档状态的两句文案和对应回归检查；续玩状态的三页叠图来自相同布局与皮肤版本。
`pass-1`、`pass-2`、`verified`、`tall` 和 `framework` 保留迭代证据，不是本轮最终交付截图。

## 复现

在 Unity 中执行 `YarnScapes / Build T1 C1 Mac Preview`，构建入口仍是 Bootstrap。
运行 player 时传 `--theme-output <独立目录> --layout-evidence` 可同时生成真实屏幕截图及原生测量。

```sh
python3 Tools/VerifyProductionLayout.py \
  Acceptance/2026-11-18/layout-calibration-v3/final/native \
  --output Acceptance/2026-11-18/layout-calibration-v3/final/layout-report.json

python3 Tools/BuildLayoutComparison.py \
  Acceptance/2026-11-18/layout-calibration-v3/final \
  --output Acceptance/2026-11-18/layout-calibration-v3/comparison.html
```

仍需单独核对的内容是字体具体笔画、Logo/装饰形状、皮肤光影、卡片插画和毛线材质。
原严格视觉门禁、参考 PNG、素材批准状态没有修改；不以局部边界通过替代整页视觉验收。

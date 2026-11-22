# 正式游戏 UI 接入与实机对照

2026-11-18。正式 Bootstrap 的首页、游戏页和收藏页已接入参考尺寸与独立皮肤，能够继续、编织、保存和浏览真实关卡。

**当前是可运行的视觉改进版，仍不是 1:1 还原成品。** 本次没有放宽原视觉门禁，也没有把功能通过标成视觉通过。

- [参考图 / 修改前 / 修改后三页对照](comparison.html)
- [首页](verified/01-home.png)、[游戏页](verified/03-gameplay.png)、[收藏页](verified/05-collection.png)
- [长屏首页](verified-tall/01-home.png)、[长屏游戏页](verified-tall/03-gameplay.png)、[长屏收藏页](verified-tall/05-collection.png)
- 可运行构建：`Builds/YarnScapes-T1C1.app`；Unity 打开 `Assets/Scenes/Bootstrap.unity` 运行即可。

## 已落地的修改

1. `ReferenceUI` 直接读取 `t1c1-v1.json` 的测量坐标用于正式页面，主面板、卡片、导航、画布和按钮不再靠旧百分比估算。941×1672 下首页继续按钮高度为 122；较长竖屏增加卡片和画布内容高度。
2. 内置 imagegen 生成独立透明 Logo、无文字珊瑚色按钮、无文字蜂蜜色按钮。原始 PNG 完整保存到 `Assets/Resources/UIArtV2`，运行时按透明边界创建 Sprite，九宫格保护圆角和高光。文字、图标和点击逻辑仍为原生控件。
3. 深海军蓝文字、暖白动作文字和圆体字体统一；修正字体行高裁切，实际检查标题/按钮/导航的字形网格，避免“尺寸正确但文字不显示”。收藏标题改为正确的页面坐标。
4. 卡片直接从真实关卡的格子和色板生成预览，去掉旧缩略图十字绣纹理与新针织纹理重复叠加；调色板恢复明亮的原始色相。实际格子、关卡 ID、完成判定和存档结构不变。
5. 分类仍连接真实目录；修复末尾按钮被裁切、可见分类切换后整排跳动。保留分页、不可用作品提示和筛选设置。续玩百分比采用一致的四舍五入。
6. 游戏页保留真实 WeaveKit 编织、线轴、缩放、保存和重置；调整按钮和工具栏尺寸，保存图标与文字按契约分开定位。CanvasRenderer 依赖修复保留。

## 验证证据

- [构建报告](build.json)：成功，0 错误、0 警告。
- [最终界面检查](verified/theme-checks.json)：22 项，覆盖实际点击、分类、文字渲染、皮肤加载、保存、收藏与设置返回。
- [长屏检查](verified-tall/theme-checks.json)：同组 22 项；390×844。标准截图为 540×960。
- [真实编织流程](framework/runtime_checks.json)：19 项，覆盖自然编织完成、部分进度续玩、取消重置、完成收藏、分页和不可用资源提示。
- [独立进程恢复](framework/resume_checks.json)：6 项，覆盖设置、部分进度、完成状态恢复。
- [渲染组件依赖](../canvas-renderer-fix/checks.json)：7 项，覆盖自动 CanvasRenderer 和 RectMask2D/ScrollRect 强制裁切。

编织主流程在本轮布局接入后执行；后续卡片与排版修正又执行了最终界面检查和独立进程恢复。测试使用各报告目录中的隔离存档；报告均检查正常用户存档没有变化。手机比例是在 Mac Player 中模拟，未把它等同于真机或刘海安全区验证。

## 仍存在的视觉差异

- 参考图使用 Ocean Dream、Forest Song、Cozy Fox 等满幅卡通作品。当前实际关卡仍是 Rainbow Star 等原有图案；没有把参考插画当成不相关关卡的封面。
- Fredoka 是 T1 的候选替代字体，新 Logo 和按钮也是参照生成的候选资产；不是原始设计文件的精确导出。
- 画廊的程序化针织预览和游戏 V9 毛线仍与参考图较粗、蓬松的颗粒不同。首页缩略图显示完整图案，进度条显示真实恢复进度；缩略图尚未同步显示每个已填格。
- 参考游戏/收藏图来自第七轮，实际选中态按后续 S5 蜂蜜色统一。当前两套内容不是同一视觉 fixture，不能以逐像素分数声称一致。

以上差异在对照页原样展示；没有加工游戏截图或以全屏参考图片代替真实 UI。

## 资产和提示词

生成方式：**OpenAI 内置 imagegen**，不是 CLI。3 张原始透明 PNG 均完整复制进工程：

- `Assets/Resources/UIArtV2/logo-v1.png`
- `Assets/Resources/UIArtV2/coral-button-v1.png`
- `Assets/Resources/UIArtV2/honey-button-v1.png`

[生成资产哈希清单](generated-assets.json)，[完整提示词](../../../../aigc/ui-integration-2026-11-18/asset-prompts.json)。皮肤导入使用 4096 上限、无 NPOT 缩放、无压缩、保留 alpha；图片不包含按钮文字或图标。

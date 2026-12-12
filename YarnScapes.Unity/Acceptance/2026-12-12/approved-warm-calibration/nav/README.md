# 底栏按钮图标的 Unity 校准

五种屏幕比例分别渲染图库、每日和收藏。三枚图标的 45 个区域合计 274,536 像素，RGBA 四通道差异为零。每页依次点击三个原生 Button 并返回起始页，45 次指针命中、选中态更新和回调均通过。[逐槽结果与坐标](result.json) · [三枚图标的原尺寸 Unity 输出](library-390.png)

## 素材与验证边界

图集由已确认的六种 SVG 图标状态生成。导出器在与稿件尺寸相同的纯白视口内，按批准布局单独绘制三枚 SVG，只截取每枚图标 98 × 62 的绘制框。五种视口的采样边缘略有不同，45 个位置去重后保留 21 枚图标，共用 490 × 310 的无损点采样图集。图集中每格只含一枚图标。确认图在 Unity 输出之后用于比较。[原生图集](../../../../Assets/Resources/ApprovedWarmNav/icons.png) · [视口与状态映射](../../../../Assets/Resources/ApprovedWarmNav/mapping.json)

零差异的范围是固定白底、DPR 2 下的图标；导航文字、整页、其他设备和底色需分别实测。组件在其他宽高下选择最近的采样。对透明或变色背景，可继续使用设计目录中原有的透明素材。

## 正式接入

将 ApprovedWarmNavGlyph 挂到现有的 Library、Daily 和 My 三个 UGUI Button。导航逻辑保持由 Button 原有的 onClick 处理。布局完成后，以逻辑视口宽高和按钮左上角的逻辑坐标调用 Bind。切换页面时对三个图标调用 SetSelected。屏幕尺寸或安全区发生变化时重新绑定。图标子节点关闭射线检测，按钮的整个触控区域继续接收输入。[可复用组件](../../../../Assets/Scripts/Presentation/Blueprint/ApprovedWarmNavGlyph.cs)

```csharp
glyph.Bind(tab, tab == currentTab, logicalViewport, buttonTopLeft);
glyph.SetSelected(tab == currentTab);
```

## 独立复测

从 Unity 项目根目录运行。PROJECT 指向含场景及校准组件的项目，OUT 使用新路径。

```sh
PROJECT="$PWD"
OUT="/private/tmp/yarn-nav-buttons-new"
UNITY="/Applications/Unity/Hub/Editor/2022.3.62f2/Unity.app/Contents/MacOS/Unity"
python3 Tools/CalibrateWarmNavButtons.py --fixture "$OUT"
YARN_WARM_NAV_BUTTON_OUTPUT="$OUT" "$UNITY" -batchmode -quit -projectPath "$PROJECT" \
  -executeMethod YarnScapes.Editor.ApprovedWarmNavButtonProof.Render -logFile "$OUT/unity.log"
python3 Tools/CalibrateWarmNavButtons.py --captures "$OUT"
```

已提交的图集可以直接使用。需要从锁定的原始路径重建图集时，运行 `python3 Tools/CalibrateWarmNavButtons.py --bake`。生成阶段使用本机 Chrome 和 Node，校验阶段通过 Unity 原生 RGBA 渲染目标读取所有像素。

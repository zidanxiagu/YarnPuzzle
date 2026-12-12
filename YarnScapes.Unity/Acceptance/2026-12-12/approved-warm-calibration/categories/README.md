# 图库分类栏原生校准

五种屏幕的完整分类栏均与批准的 All 选中态逐像素相同。Unity 使用五个 UGUI Button，指针射线在每个标签中心触发回调并更新唯一选中的下划线。每个尺寸还测试了替换成图集以外的文字后，原生 Rubik 是否接管绘制。

| 逻辑屏幕 | 受检物理像素 | 不同像素 | 最大通道差值 | 通过的点击 |
| --- | ---: | ---: | ---: | ---: |
| 360 × 800 | 60,822 | 0 | 0 | 5 |
| 376 × 668 | 63,612 | 0 | 0 | 5 |
| 390 × 844 | 65,844 | 0 | 0 | 5 |
| 576 × 768 | 97,278 | 0 | 0 | 5 |
| 700 × 740 | 114,204 | 0 | 0 | 5 |

`library-*.png` 是 Unity 原生隔离画布的完整渲染。比较器按 `fixture.json` 对应的权威布局测量分类栏整块区域，输出 `strip-*.png`、`approved-strip-*.png` 和 `result.json`。打开 `comparison-390.png` 可按原始像素查看批准稿、UGUI 和差异图。全黑差异表示所有通道均无变化。

## 字形与交互

`Tools/BakeApprovedWarmCategoryInk.cjs` 从已锁定的 Rubik Regular、Medium 两份 WOFF2、设计色值和几何数据开始，每次仅在独立的空白文档里绘制一个英文词或圆角条。采用独立透明合成层，与确认稿的滚动图层使用相同的字缘混合。Python 打包器只保留有墨迹的前景，字缘按已批准的纸色合成。图集保存 44 个去重后的词形和 1 个圆角条。两种状态和五种屏幕所需的亚像素位置均有记录。下划线中段由 Unity 拉伸，分隔线和点击热区由实时 UGUI 生成。

文字仍保存在 UGUI Text 上。分类控件通过 `GetCaption`、`SetCaption`、`Selected` 和 `SelectionChanged` 提供语义及操作接口。动态文字、未校准的位置或像素密度使用原生字体。带底色的字缘适用于批准的纸色。适配其他主题时可在 Build 中关闭 useApprovedInk。本次截图校准覆盖英文和 DPR 2 的 All 选中态。其他四种选中状态验证了文字、点击和下划线切换；后续需要相应的批准截图才能验收视觉一致性。系统读屏和真机安全区需单独验证。

## 复测

在 YarnScapes.Unity 目录运行。编译所需的字图集已随工程保存。重烘焙需 macOS 版 Chrome 159.0.8154.59、Node 和带 Pillow 的 python3。输出到新目录可独立验证来源和确定性。

```sh
run_dir=$(mktemp -d)
node Tools/BakeApprovedWarmCategoryInk.cjs --output "$run_dir/ink"
cmp "$run_dir/ink/CategoryInk.png.bytes" Assets/Resources/ApprovedWarm/CategoryInk.png.bytes
cmp "$run_dir/ink/CategoryInkLayout.json" Assets/Resources/ApprovedWarm/CategoryInkLayout.json
python3 Tools/CheckApprovedWarmCategories.py --fixture "$run_dir/fixture.json"
YARN_WARM_CATEGORY_FIXTURE="$run_dir/fixture.json" \
YARN_WARM_CATEGORY_OUTPUT="$run_dir/captures" \
/Applications/Unity/Hub/Editor/2022.3.62f2/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit -projectPath "$PWD" \
  -executeMethod YarnScapes.Editor.ApprovedWarmCategoryProof.Render \
  -logFile "$run_dir/render.log"
python3 Tools/CheckApprovedWarmCategories.py --captures "$run_dir/captures"
```

Unity 需要图形渲染设备。待测工程已有编辑器窗口时，可使用内容相同的隔离工程执行。比对所用的项目内已确认 WebP 只在 Python 的参考锁及最后的对比步骤中读取，生成字形和运行时控件不读取任何确认截图。

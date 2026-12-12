# 图库分类栏校准

`comparison-390.png` 按原始物理像素展示确认稿、Unity 分类栏和放大四倍的通道差异。五个尺寸均保留完整的 Unity 截图、分类栏裁图、差异图及点击顺序。裁图只用于比较。

控件使用五个 Unity UGUI Button、项目自带的 Rubik Regular / Medium、独立生成的圆角下划线和原生分隔线。校准程序使用图形射线检测命中每个标签中心，并检查回调和唯一选中下划线。五个屏幕共 25 次点击通过。每次测试切回 All 后进行像素比较。

| 逻辑屏幕 | 分类栏不同像素 / 检查像素 | 文字区 | 下划线 | 分隔线 |
| --- | ---: | ---: | ---: | ---: |
| 360 × 800 | 4,599 / 60,822 | 4,579 | 20 | 0 |
| 376 × 668 | 4,812 / 63,612 | 4,792 | 20 | 0 |
| 390 × 844 | 4,587 / 65,844 | 4,567 | 20 | 0 |
| 576 × 768 | 4,597 / 97,278 | 4,577 | 20 | 0 |
| 700 × 740 | 4,305 / 114,204 | 4,285 | 20 | 0 |

完整分类栏的严格像素门槛尚未通过。Unity 与浏览器在字体轮廓和圆角抗锯齿处仍有差异。此校准只覆盖已确认的英文标签、All 选中时的五组几何和零安全区，其他选中态已检查交互，尚缺对应的视觉参考。正式游戏中的类别筛选、系统文字缩放和其他语言需在接入后验证。

## 复测

从 YarnScapes.Unity 目录运行，使用本机已安装的 Unity 2022.3.62f2 和带 Pillow 的 Python。若该工程已在编辑器打开，可将 `-projectPath` 指向同版本的独立项目副本。输出目录可自行指定。

```sh
run_dir=$(mktemp -d)
python3 Tools/CheckApprovedWarmCategories.py --fixture "$run_dir/categories.json"
YARN_WARM_CATEGORY_FIXTURE="$run_dir/categories.json" \
YARN_WARM_CATEGORY_OUTPUT="$run_dir/captures" \
/Applications/Unity/Hub/Editor/2022.3.62f2/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit -projectPath "$PWD" \
  -executeMethod YarnScapes.Editor.ApprovedWarmCategoryProof.Render \
  -logFile "$run_dir/render.log"
python3 Tools/CheckApprovedWarmCategories.py --captures "$run_dir/captures"
```

比较程序会将报告和图片写入捕获目录。有任何不同像素时返回 1。确认稿截图只由 Python 比较程序读取，Unity 输入仅包含从布局契约提取的数值与标签名。

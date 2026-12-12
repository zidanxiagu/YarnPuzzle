# Unity 底栏图标校准

使用 Unity 2022.3.62f2 和 Apple M1 Max，在白底原生 UGUI 场景中绘制六张透明图标。每个 RawImage 的屏幕尺寸与纹理同为 98 × 62 像素，使用点采样、无损纹理和标准 UGUI 材质。摄像机按五种视口的两倍尺寸直接输出。

图库、每日与收藏共有 45 处图标对照。274,536 个图标区域像素中，1,980 个与确认稿不同，最大通道差 47。45 个区域均有差异。[逐项结果](result.json)

另以图库 390 × 844 的选中图标检验固定白底。三个原始 SVG 单独绘制在一个空白视口上，从该源渲染中按物理坐标 (98,1568) 取出 98 × 62 的图标交给 Unity。与确认稿对比范围为 (97,1568) 至 (195,1630)，6,076 个像素全部相同。此结果适用于该图标、该位置及白底。[素材来源与哈希](white-control/source.json) · [白底原始 SVG 视口](white-control/source-svg-viewport.png) · [输入 Unity 的单枚图标](white-control/library-active@2x.png) · [原生实测](white-control/result.json)

在项目根目录运行以下命令可复测透明图标。将 PROJECT 设置为含校准源码的 Unity 工程；若正式工程正在打开，可以指定独立副本。OUT 使用一个尚未创建的新目录。

```sh
PROJECT="$PWD"
OUT="/private/tmp/yarn-nav-native-new"
UNITY="/Applications/Unity/Hub/Editor/2022.3.62f2/Unity.app/Contents/MacOS/Unity"
python3 Tools/CheckApprovedWarmNavUnity.py --fixture "$OUT"
YARN_WARM_NAV_OUTPUT="$OUT" YARN_WARM_NAV_ASSETS="$PWD/Design/UIFidelity/ApprovedWarm/nav-icons" \
  "$UNITY" -batchmode -quit -projectPath "$PROJECT" \
  -executeMethod YarnScapes.Editor.ApprovedWarmNavProof.Render -logFile "$OUT/unity.log"
python3 Tools/CheckApprovedWarmNavUnity.py --captures "$OUT"
```

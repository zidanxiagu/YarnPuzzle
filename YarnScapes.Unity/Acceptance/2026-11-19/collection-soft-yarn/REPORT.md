# 收藏图毛绒材质正式接入 · 2026-11-19

已将用户确认的 `aigc/collection-soft-yarn-2026-11-19/round2-locked-art` 方案接入正式 `KnitGalleryPreview`。
范围包括首页作品、继续编织预览、收藏图，以及使用同一组件的其他预览；现有游戏棋盘渲染保持原样。
没有替换成上一轮重绘插画，关卡格子、色块位置、原始色板文件和作品构图均保留。

## 实际效果

- [收藏页原生截图](runtime/native/collection.png)
- [首页原生截图](runtime/native/home.png)
- [长屏收藏页](tall/05-collection.png)

## 实现

`Assets/Resources/UIArtV2/KnitGallery.shader` 在原始格子颜色上应用柔和配色和毛绒明暗。
`SoftYarnLighting.cginc` 与已确认的编辑器预览共用，避免效果图与正式渲染分叉。
`fuzzy-wool-tile.png` 与确认稿的材质纹理字节一致，使用 Repeat、mipmap 和 Trilinear 采样；没有再次生成关卡插画。
保留原有 UGUI stencil、RectMask2D 和透明裁切。修复布局变化后缓存的 stencil 材质未同步 `_ArtFit` / `_Grid`，防止针脚比例异常。

## 验证

- Unity Mac 构建成功，0 错误 / 0 警告，见 [构建记录](build.json)。
- 540×960 和 390×844 两种窗口均通过 26 项主题验收；检查材质/纹理实际加载、圆角遮罩参数、分类、续玩、保存、收藏、设置和正常用户存档未改变。
- 原始关卡与布局 107 份输入文件 SHA-256 均未改变；见 [输入哈希](input-hashes.json)。
- 与接入前的原生截图比较，首页与收藏页在作品窗口之外的变化像素为 0，游戏页全图变化像素为 0；见 [UI 保持验证](ui-preservation.json)。
- 正式页面布局检验通过，见 [布局记录](runtime/layout-report.json)。
- 两种窗口的作品区域原生渲染和节点矩形完全一致；少量动态字体像素出现 1/255 色阶差异，详见 [验证记录](validation.json)。
- 使用隔离验收存档，未修改正常用户进度。

## 运行

直接打开 `Assets/Scenes/Bootstrap.unity` 进入 Play Mode 即使用新材质，不需要预览开关。
Unity 菜单 `YarnScapes / Build T1 C1 Mac Preview` 输出 `Builds/YarnScapes-T1C1.app`。
本次截图为真实游戏渲染；显微纤维在缩略图中会随 mipmap 平滑，放大时更清晰。

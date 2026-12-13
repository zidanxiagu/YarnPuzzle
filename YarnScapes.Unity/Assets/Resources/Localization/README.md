# 本地化

`WarmText.cs` 里的英文是唯一的事实来源。这里放的是覆盖表：只写需要改的 key，
没有写的 key 继续用英文，因此半成品翻译不会让界面出现空字符串或 `??`。

## 新增语言

1. 复制 `strings.de.json` 为 `strings.<code>.json`，`<code>` 用 `WarmText.Apply` 认识的
   两字母代码：`de fr es it pt ru tr ja ko zh ar he`。
2. 只翻译 `value`，不要动 `key`。
3. 覆盖表按 `Application.systemLanguage` 自动加载，不需要改代码。

## 格式

```json
{ "entries": [ { "key": "tab.library", "value": "Bibliothek" } ] }
```

`{0}` `{1}` 是占位符，顺序由英文原文决定，翻译时只能调整位置不能删除。
`{0} pieces` 这类带数量的文案分单复数两个 key（`.one` / `.other`），
俄语和波兰语如果需要多形式，请另开语言文件并在 `WarmText.Count` 加分支。

## 长度

德语和俄语普遍比英文长 1.5–2 倍。界面为此做了三件事，翻译时不要依赖它们兜底：

- 底部导航、设置行、按钮标题开启 `resizeTextForBestFit`，文字会缩小而不是溢出。
- 分类条在放不下时收紧内边距；仍放不下才转横向滚动，并且右缘有渐隐提示。
- 卡片标题按词换行，长标题会把卡片撑高，不会裁剪。

## 校验

```sh
python3 Tools/CheckWarmText.py
```

检查代码里用到的每个 key 都在 `WarmText.cs` 里有英文，且各语言文件的 key 都存在。

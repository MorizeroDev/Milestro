# 从 TextMesh Pro 迁移

[English](../../en/guides/coming-from-tmpro.md) | [简体中文](coming-from-tmpro.md)

## 导览

- **可与 TMP 同场景共存**：Milestro 与 TextMesh Pro 可留在同一项目、同一场景里，先只把剧情对话或竖排面板迁到 `TextBlock` 验证效果与预算。可选的 `Milestro.RichText.TMPro` 兼容解析器仅依赖 `Milestro` 与 `party.para.util.colors`，不依赖 `Unity.TextMeshPro` 包。
- **不能直接替换 `TMP_Text`**：Milestro 将显示、样式配置与尺寸测量拆成不同组件——`TextBlock` 负责显示文字并暴露 `Text`，自动附带的 `TextBlockRenderTextureProducer` 保存字体、字号和富文本设置，可选的 `TextBlockLayoutElement` 负责向 Unity 布局系统报告文字所需的尺寸。
- **已有 TMP 字符串怎么处理**：常见存量 TMP 富文本可通过 **TMPro 兼容解析器**直接运行，但**一个组件一次只能选一种解析器**，不能在同一段里自动混用 TMP 标签与 `<ruby>`；原样粘贴支持边界与改写对照见下方[富文本兼容与改写](#rich-text-comparison)。
- **哪些脚本需要重写**：引用 `TMP_Text` / `TMP_FontAsset` / TMP 材质预设或逐字符顶点网格的脚本，需要迁移到 `TextBlock`、`TextBlockRenderTextureProducer` 与 `FontRegistry` 字体族列表。

<a id="what-milestro-adds"></a>
## Milestro 能补上哪些文本能力？

| Milestro 带来的能力 | 适合的场景 |
| --- | --- |
| 原生 Ruby / Furigana | 日文读音、中文拼音、双侧注音与教学文本 |
| 原生中日韩竖排 | 视觉小说、阅读器、漫画与书页式 UI |
| 纵中横与竖排标点布局 | 日文或中文竖排中的日期、数字与短英文 |
| 逐片段控制 OpenType 特性 | 字体提供对应特性时，可在富文本中对单段文字开启或关闭（如只让计分板用等宽数字，或只让某一段用斜线分数） |

<a id="key-terms"></a>
## 术语速查：FreeType、OpenType 与 TMP 字体资产

下面五个概念分别对应字体读取、排版特性与资源格式：

- **FreeType**：读取并光栅化字体文件的底层库。
- **OpenType**：字体格式规范，字体文件可在其中携带 `chws`、`frac`、`tnum` 等特性标签，用来声明字形替换或间距调整规则。
- **`TMP_FontAsset`**：TMP 使用的 Unity 字体资产，保存 TMP 渲染所用的字形信息、图集与材质引用。
- **字体子集文件**：从原始字体文件中裁剪字符范围后得到的新字体文件，只保留所需字符和字形，仍可采用 OpenType 格式。
- **Milestro**：直接读取原始字体文件，并将字体内置的 OpenType 特性与 Milestro 自身的排版规则结合起来渲染。

<a id="font-comparison"></a>
## 同一任务对比：TMP 静态 / TMP 动态 / Milestro

如果项目已经用 TMP 动态字体和回退链解决了缺字问题，迁移价值主要不在字体烘焙，而在 Ruby、竖排等 TMP 需要额外布局工作的场景。例如**给中文对白里的地名加拼音**，把该对话框换成 `TextBlock`（配置字体注册与 **Milestro Rich Text** 解析器）后，即可在同一句里直接写 `<ruby>上<rt>shàng</rt></ruby><ruby>海<rt>hǎi</rt></ruby>`；代价是该文本框采用共享 `RenderTexture` 渲染。

假设项目**已有西文字体，现在需要补齐中文界面与玩家自由输入的昵称（含生僻字或 Emoji）**。评估三种方案时，可把三个环节分开看：动态补字决定何时把字形写入图集，字体回退决定缺字时去哪里找，排版规则决定字形最终如何排列。

| 维度 | TMP 静态图集（Static `TMP_FontAsset`） | TMP 动态字体（Dynamic `TMP_FontAsset`） | Milestro（`FontRegistry` + `fontFamilies`） |
| --- | --- | --- | --- |
| **需准备的资产** | 为每种字重/语言预先生成字符集并烘焙 `TMP_FontAsset` 图集 | 创建基础与回退 `TMP_FontAsset`（Dynamic）并挂入 Fallback 链，仍需保留原字体文件（自定义 TMP 材质预设为可选） | 将原 `.ttf`/`.otf`/`.ttc`/`.woff2` 副本加 `.bytes` 后缀导入为 `TextAsset`，启动时调用 `FontRegistry.RegisterFont` 并填写内部字体族名（**不把 Unity `Font` 拖到组件上**） |
| **缺字与玩家昵称** | 静态图集无法按需补字；未命中字符仍可由回退字体提供，整条链都缺字时需扩充字符集重烘或补充回退资产 | 运行时按需向动态图集写入字形；多字体按 `TMP_FontAsset` 回退链查找，跨平台一致同样需自带覆盖目标字符的字体 | 按 `fontFamilies` 顺序查找已注册字体，末尾回退系统字体；系统回退适合先看效果，**跨平台一致外观同样需要自带并注册目标字体** |
| **排版与富文本差异** | 依赖 TMP 排版模型与 TMP 标签 | 依赖 TMP 排版模型与 TMP 标签；适合已稳定运行的常规横排 UI | 原生支持单/双侧 `<ruby>`、中日韩竖排与纵中横、可变字体轴及逐片段 OpenType 特性（如相邻标点挤压 `chws`、分数 `frac`、等宽数字 `tnum`） |
| **运行时纹理/图集成本** | 固定占用预烘焙 SDF 图集显存 | 动态图集随运行时出现的字形增长，可能触发多页图集 | **按需生成图集**：默认按段落光栅化到共享 `RenderTexture` 图集（2048 页约 16 MiB），高频改字会触发重排与纹理上传（见[渲染机制](../reference/rendering.md)与[Windows 桌面实测基线](../reference/rendering.md#desktop-baseline)） |

![Unity Game 视图下 TextMesh Pro 动态字体与 Milestro TextBlock 并排对比](../../assets/compare-tmp-vs-milestro-zh.png)

> **对比条件与读图要点**：两栏均使用霞鹜文楷（`LXGW WenKai` 1.530）、栏宽 `520 px`、字号 `34`、文字颜色 `#f1f5f9`、关闭自动字号、未设描边；TMP 侧为动态 SDF 多图集（每页 `1024×1024`）。
> - **第 1、2 组**：两侧输入相同的纯文本并关闭富文本解析；第 1 组对比相邻全角标点（`？」`、`：《`、`，「`）的默认间距差异，第 2 组同宽混排断行一致，展示常规横排迁移时的版式保真。
> - **第 3 组**：左侧为不含标记的纯文本基线，右侧使用 **Milestro Rich Text** 行内标记（`<ruby>` 注音与局部 `'frac' 1` 分数），展示组件级注音与逐片段特性的写法。完整参数与复现脚本见 [`apps/docs-preview-unity/README.md`](../../../apps/docs-preview-unity/README.md)。

## 迁移步骤

### 1. 完整案例：把一个现有 TMP 对话框迁到 Milestro

从一个常见的 TMP 对话框脚本开始：

```csharp
using TMPro;
using UnityEngine;

public sealed class DialogueView : MonoBehaviour
{
    [SerializeField] private TMP_Text dialogueText;

    public void ShowDialogue(string content)
    {
        dialogueText.text = content;
    }
}
```

建议在场景里先**复制一份**该对话框对象、隐藏原对象并保持原有 `DialogueView.cs` 不动，方便随时回退：

1. **保留 `RectTransform` 并替换组件**：在副本上移除 `TextMeshProUGUI` 与旧的 `DialogueView` 脚本，点击 **Add Component → Milestro → Text Block**（自动附加 `TextBlockRenderTextureProducer`）。
2. **注册原字体并恢复基础样式**：将原 `.ttf`/`.otf` 字体副本加 `.bytes` 后缀导入为 `TextAsset`，启动时通过 `FontRegistry.RegisterFont` 注册一次，再在 `producer.textStyle.fontFamilies` 中填入字体内部族名（完整流程见[字体注册与回退](fonts.md)）。
3. **新建 `MilestroDialogueView.cs` 挂到副本上，先用 `TMPro` 兼容解析器跑通旧文案**，重新绑定副本上的 `dialogueText`，并把调用方改指向该副本（若调用方字段原本声明为 `DialogueView`，先改为 `MilestroDialogueView` 再重绑）：

```csharp
using Milestro.Components;
using Milestro.Model;
using Milestro.RichText.TMPro;
using UnityEngine;

public sealed class MilestroDialogueView : MonoBehaviour
{
    [SerializeField] private TextBlock dialogueText;

    private TextBlockRenderTextureProducer producer;

    private void Awake()
    {
        producer = dialogueText.GetComponent<TextBlockRenderTextureProducer>();
        producer.textStyle.size = 42f;
        producer.textStyle.textColor = Color.white;
        producer.paragraphStyle.textAlign = TextAlign.Start;
        producer.wrapMode = TextBlockWrapMode.Wrap;
        producer.richTextParserId = TMProRichTextParser.Id;
    }

    public void ShowDialogue(string content)
    {
        // 原有 TMP 富文本可直接运行，例如：
        // "<color=#ef4444>锄禾</color>日当午，汗滴禾下土。"
        dialogueText.Text = content;
    }
}
```

4. **需要加入 `<ruby>` 注音、纵中横或逐片段 OpenType 特性时，切到 `Milestro Rich Text`**：每个组件一次只能选一种解析器。如果在 **TMPro** 兼容解析器下直接写 `<ruby>`，标签会原样显示并输出警告；切到 `XmlRichTextParser.Id` 后，**迁移单位是送进该文本框解析器的所有字符串**（不只是展示注音的那一条）——同一对话框后续收到的旧本地化文案若含 `<color=…>` 也需改写为严格 XML 标记，动态纯文本（如含 `A&B` 的玩家昵称）则只转义动态内容本身：

| 阶段 | 解析器 | 送入 `ShowDialogue(string)` 的文案示例 |
| --- | --- | --- |
| 旧 TMP 颜色标签 | `TMPro` 兼容解析器 | `<color=#ef4444>锄禾</color>日当午，汗滴禾下土。` |
| 改为合法 Milestro 标记 | `Milestro Rich Text` | `<font color="#ef4444">锄禾</font>日当午，汗滴禾下土。` |
| 再加注音 | `Milestro Rich Text` | `<font color="#ef4444">锄禾</font>日当午，<ruby>汗滴<rt>hàn dī</rt></ruby>禾下土。` |

在 `MilestroDialogueView.cs` 顶部引入 `Milestro.RichTextParser`，将 `Awake()` 中的解析器赋值替换为 `XmlRichTextParser.Id`，保留原有的 `ShowDialogue(string)` 入口：

```csharp
using Milestro.Components;
using Milestro.Model;
using Milestro.RichTextParser;
using UnityEngine;

public sealed class MilestroDialogueView : MonoBehaviour
{
    [SerializeField] private TextBlock dialogueText;

    private TextBlockRenderTextureProducer producer;

    private void Awake()
    {
        producer = dialogueText.GetComponent<TextBlockRenderTextureProducer>();
        producer.textStyle.size = 42f;
        producer.textStyle.textColor = Color.white;
        producer.paragraphStyle.textAlign = TextAlign.Start;
        producer.wrapMode = TextBlockWrapMode.Wrap;
        producer.richTextParserId = XmlRichTextParser.Id;
    }

    public void ShowDialogue(string content) => dialogueText.Text = content;

    public void ShowRubyDialogue()
    {
        ShowDialogue(
            "<font color=\"#ef4444\">锄禾</font>日当午，" +
            "<ruby>汗滴<rt>hàn dī</rt></ruby>禾下土。");
    }

    public void ShowGreeting(string playerName)
    {
        // 只转义动态纯文本（例如 "A&B" -> "A&amp;B"），不要转义外层富文本标记
        var safeName = EscapeXml(playerName);
        ShowDialogue(
            $"<font color=\"#ef4444\">{safeName}</font>：" +
            "<ruby>锄禾<rt>chú hé</rt></ruby>日当午。");
    }

    private static string EscapeXml(string value) => string.IsNullOrEmpty(value)
        ? string.Empty
        : value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
```

- **竖排与解析器无关**：竖排是组件设置（`producer.paragraphStyle.writingMode = WritingMode.VerticalRl`），纯文本与 **TMPro** 解析器均可切换；Ruby 注音和纵中横则需要 **Milestro Rich Text**。
- **简单单行纯文本标签**（分数、按钮文字、状态栏等，不需要换行或富文本）：可改用更轻量的 `TextLabel`（`textLabel.Text = "Score: 1200";`，详见 [TextLabel](text-label.md)）。
- **随时回退**：原对象和 `DialogueView.cs` 都保持原样，决定暂不迁移时把调用方与引用改回原对象、删除副本并重新启用原对象即可。

### 2. 核对布局、换行与字号拟合

在 Milestro 中，**让文本框随内容缩放**（`TextBlockLayoutElement`）与**缩小字号塞进固定框**（`producer.enableAutoFontSize`）是两个独立设置，按需分别配置。核对 `wrapMode`、`paragraphStyle.singleLine`、`textOverflow` 与 `margin`，详见[布局与尺寸](layout.md)。

### 3. 迁移可编辑输入框

将 `TMP_InputField` 换为 `TextInput`（自带光标、选区与输入法组合管理，无需额外的子文本组件）：

```csharp
// TextMesh Pro:
// inputField.text = "Name";
// inputField.characterLimit = 32;
// inputField.onValueChanged.AddListener(OnChanged);

// Milestro:
input.Text = "Name";
input.characterLimit = 32;
input.onValueChanged.AddListener(OnChanged);
```

注意 `TextInput` 需要 `com.unity.inputsystem` `1.16.0+` 与 `InputSystemUIInputModule`，详见[输入与 IME](input.md)。

## 无法一对一迁移的功能

- **TMP 材质预设与逐字符顶点网格脚本**：`TextBlock` 没有直接对应的 TMP 材质预设或逐字符顶点数组；整体渐变与染色请使用 `TextGradient` 和 uGUI `Graphic.color`（见[布局与尺寸：颜色渐变](layout.md)）。
- **行内 `<pos>` / `<space>` 绝对定位与 `<rotate>` 任意角度旋转**：段落缩进与字距改用 `text-indent` / `cspace`，竖排字形方向改用 `text-orientation` 与纵中横（见[竖排与纵中横](vertical-writing.md)）。
- **忽略未知标签的宽容行为**：**Milestro Rich Text** 严格按 XML 解析（未知标签报错、字面 `&` 需写 `&amp;`）；需要宽容保留未知标签的存量文案，请继续选用 **TMPro** 兼容解析器。
- **单开关自适应**：`TextBlockLayoutElement` 改变框大小，`enableAutoFontSize` 改变框内字号，按需分别配置。

## 概念对照

| TMP | Milestro |
| --- | --- |
| `TMP_Text.text` | `TextBlock.Text`；单行标签为 `TextLabel.Text` |
| `fontSize` | `producer.textStyle.size`；`TextLabel` 为 `fontSize` |
| `font` / `TMP_FontAsset` | `textStyle.fontFamilies`（通过 `FontRegistry` 与系统回退解析） |
| `color` | `textStyle.textColor`；`TextLabel` 为 `color` |
| `alignment` | `paragraphStyle.textAlign`；文字方向另设 `textDirection` |
| `enableWordWrapping` | `wrapMode` 与 `paragraphStyle.singleLine` |
| Overflow | `textOverflow`：`Clip`、`Ellipsis`、`Overflow`、`Page`、`Linked` |
| Margins | `producer.margin`（支持 `px`、`%`、`vw`、`vh`、`em`） |
| Auto Size | `enableAutoFontSize`、`fontSizeMin`、`fontSizeMax` |
| ContentSizeFitter | `TextBlockLayoutElement`；`TextLabelRenderTextureProducer` 实现 `ILayoutElement` |
| `<link>` | Milestro Markup 用 `<a href="shop">商店</a>`（可选 `id`）；**TMPro** 兼容解析器可直接沿用 `<link="shop">商店</link>`（`shop` 同时作为 `href` 与 `id`）；二者均通过 `TextBlock.onLinkClicked` 触发回调 |
| `<sprite>` | Milestro Markup 用 `<img .../>` / `<sprite .../>`；**TMPro** 兼容解析器支持常用 TMP `<sprite>` 语法；二者均通过 Provider 加载或借用 Unity 资源 |
| `TMP_InputField` | `TextInput`（内置光标、选区与输入法管理） |
| `characterLimit` | `TextInput.characterLimit`（按 Unicode 标量） |
| 内容类型 / 键盘 | `contentType`、`keyboardType` |
| 富文本 | `richTextParserId` 选择 **Milestro Rich Text**、**Markdown** 或可选 **TMPro** 解析器，默认纯文本 |

<a id="rich-text-comparison"></a>
## 富文本兼容与改写对照

判断旧本地化表怎么迁，需要分开看两个问题：**（1）不改原文、直接切到 `TMPro` 兼容解析器能否原样跑通**；**（2）改用 `Milestro Rich Text`（Milestro Markup）后如何表达相同效果**。

### A. 旧 TMP 字符串原样粘贴（选 `TMPro` 兼容解析器）

下表按 `Milestro.RichText.TMPro` 解析器源码的实际行为分类（完整单位说明见[模块 README](../../../apps/unity-plugins/Milestro.RichText.TMPro/README.md)）：

| 实际行为 | 涵盖的 TMP 标签 | 迁移前检查 |
| --- | --- | --- |
| **原样生效** | `<b>`、`<i>`、`<u>`、`<s>`、`<strikethrough>`、`<sup>`、`<sub>`、`<color>`、`#RGB`/`#RRGGBB`、`<alpha>`、`<size>`、`<font-weight>`、`<cspace>`、`<voffset>`、`<mark>`、`<uppercase>`、`<allcaps>`、`<lowercase>`、`<smallcaps>`、`<nobr>`、`<br>`、`<link>`、`<noparse>` | 大小写不敏感，未闭合标签在末尾自动闭合；`<link>` 仅触发 `TextBlock.onLinkClicked`，不自动跳转 |
| **近似 / 需核对排版** | `<font>`、`<line-height>`、`<align>`、`<indent>`、`<line-indent>`、`<margin>`、`<margin-left>`、`<margin-right>`、`<width>` | `<font>` 按**字体族名**而非 `TMP_FontAsset` 查找；`<line-height>` 按 Milestro 字号倍率计算；段落布局标签会创建段落块，迁移后需核对换行与间距 |
| **需应用侧提供资源** | `<sprite=0>`、`<sprite index=0>`、`<sprite name="coin">`、`<sprite="items" index=0>` | 通过 `SpriteResources.Provider` 查找并借用 Unity 资源（不依赖 TMP Sprite Asset）；不支持 `tint`/`color`/`anim` 等扩展属性（遇到会警告并按字面显示） |
| **按字面显示并打印警告（不支持）** | `<pos>`、`<space>`、`<rotate>`、`<gradient>`、`<mspace>`、`<page>`、`<style>`、`<flush>` | 标签本身原样显示，内部受支持子标签仍会解析；需要分页或命名样式时，请改用 **Milestro Rich Text** |

### B. 改用 Milestro Rich Text（Milestro Markup）时的对等写法

下表对照 [TMP 4.0 富文本文档](https://docs.unity3d.com/Packages/com.unity.textmeshpro@4.0/manual/RichText.html)及其[支持标签列表](https://docs.unity3d.com/Packages/com.unity.textmeshpro@4.0/manual/RichTextSupportedTags.html)，说明**改写为 Milestro Markup 后**能否表达对应效果（不是原样粘贴兼容性）：

| 能力 | 改写后效果 | TMP 4.0 写法 | Milestro Markup 写法 |
| --- | --- | --- | --- |
| 标记语法 | 需改写为严格 XML | `<color=red>`，多数标签可省略结束标签 | XML 风格属性与闭合标签；未知标签报错，`&` 需写为 `&amp;` |
| 粗体、斜体、下划线、删除线 | 对等 | `<b>`、`<i>`、`<u>`、`<s>`、`<strikethrough>` | `<b>`、`<i>`、`<u>`、`<s>`，另有 `<strong>`、`<em>`、`<del>` |
| 颜色、字号、字重、字体 | 对等（字体按族名） | `<color>`、`<size>`、`<font-weight>`、`<font>`（选字体资产） | `<font color="…" size="…" weight="…" face="…">`（按字体族列表回退） |
| 上下标 | 对等 | `<sup>`、`<sub>` | `<sup>`、`<sub>` |
| 基线偏移 | 对等 | `<voffset>` | `<span voffset="…">` 或 `voffset-em` |
| 字距 | 对等 | `<cspace>` | `<span cspace="…">` |
| 水平排版位置 | 无对应标记 | `<pos>`、`<space>` | 无对应标记；字距用 `cspace`，段首缩进用 `text-indent` |
| 逐字任意角度旋转 | 无对应标记 | `<rotate>` | 无对应标记；竖排字形朝向改用 `text-orientation` |
| 链接 | 对等 | `<link>` | `<a href="…" id="…">`，提供点击、悬停及可选无障碍导航 |
| 内联图片 | 需接入 Provider | `<sprite>` 从精灵资产绘制 | `<img .../>` / `<sprite .../>` 通过 Provider 加载并叠加 uGUI 显示；`<placeholder>` 仅占位 |
| 对齐与缩进 | 按段落块对等 | `<align>`、`<indent>`、`<line-indent>` | `<p align="…" style="text-indent: …">` |
| 按字面显示标记 | 改用 XML 转义 | `<noparse>` | 使用 XML 实体转义，如 `&lt;b&gt;` 显示为 `<b>`、`&amp;` 显示为 `&` |
| 局部禁止换行 | 对等 | `<nobr>` | `<span style="white-space: nowrap">`；嵌套 `normal` 恢复软换行 |
| 大小写与模拟小型大写 | 对等 | `<lowercase>`、`<uppercase>`、`<allcaps>`、`<smallcaps>` | `text-transform: lowercase / uppercase / smallcaps`（smallcaps 为 80% 字号模拟） |
| 背景高亮 | 对等 | `<mark>` | `<mark>` 默认黄色，`background-color` 设置任意背景色 |
| 段落边距与文本区域宽度 | 按段落块对等 | `<margin>`、`<width>` | `<p style="margin: …">` 与四侧 longhand（竖排用上下边距控制列内可用高度） |
| 透明度 | 合并到颜色中 | `<alpha>` 独立设置透明度 | `<font color="#RRGGBBAA">` 同时设置颜色与透明度，无独立透明度标签 |
| 显式换行 | 对等 | `<br>` | `<br/>` 或换行字符 |
| 行高 | 按倍率模型 | `<line-height>` 相对字体资产默认行高 | `producer.textStyle.lineHeight` 或行内 `lheight` 倍率 |
| 局部渐变预设 | 无行内标记 | `<gradient>` | 组件级 `TextGradient` 支持渐变，无局部渐变标记 |
| 强制等宽字距 | 无行内标记 | `<mspace>` | 可选等宽字体，或用支持 `tnum` 的字体对数字局部对齐 |
| 分页 | 对等 | `<page>` | `<page/>` / `<pagebreak/>` 配合 `TextOverflow.Page` |
| 命名样式 | 对等 | `<style>` | 行内 `style="…"`、`class="…"`、`<style name="…">` 与 `MilestroStyleSheet` |

## Milestro 扩展能力

下表对照 TMP 4.0 官方富文本文档，列出 Milestro Markup 及对应布局 API 额外提供的排版与查询能力：

| 能力 | TMP 4.0 常见边界 | Milestro |
| --- | --- | --- |
| Ruby 注音 | 无内置 Ruby 标签 | `<ruby>`、`<rt>`（支持带样式 `<rt>` 与单/双侧注音），可调位置、对齐、外伸、字号与间距；见[Ruby 注音](ruby.md)与[语法规格](../reference/markup.md#ruby) |
| 原生竖排 | 无原生竖排模式 | `WritingMode.VerticalRl` 与 `WritingMode.VerticalLr` 按列由上向下、自右向左或自左向右排版，并提供换列、链接与滚动几何；见[竖排与纵中横](vertical-writing.md) |
| 竖排文字方向与纵中横 | 无对应标记 | `text-orientation`（`mixed` / `upright` / `sideways`）与 `text-combine-upright`（`all` / `digits`）将短日期或章节号横向嵌入竖列 |
| 逐片段 OpenType 特性控制 | TMP 4.0 富文本标签没有按任意四字母 OpenType 标签局部开关的通用入口（字偶距等个别能力依 TMP 版本与字体资产配置决定） | `font-feature-settings` 可按片段开关 `'chws'`（默认开启，字体无对应表时由引擎内置回退挤压），也可按片段开关 `'frac'`、`'tnum'`、`'liga'` 等 OpenType 特性（生效取决于字体支持）；对照图与示例见[文本与基础样式：OpenType 效果](text.md#opentype-comparison) |
| 元素 ID 与空锚点 | `<link>` 标记链接；无通用元素 ID 或空段落锚点标记 | `id` 与 `TryGetElementGeometryById` 查询文字、段落、占位符及空锚点，返回内容与 Canvas 坐标；见[元素几何](../reference/markup.md#element-geometry) |
| 四侧段落边距 | `<margin>` 控制水平边距 | `<p style="margin: …">` 支持四侧边距、简写和块间边距折叠，竖排沿对应屏幕方向应用；见[段落块](../reference/markup.md#paragraph-blocks) |

继续阅读：[文本与基础样式](text.md) · [字体注册与回退](fonts.md) · [富文本与解析器](rich-text.md) · [布局与尺寸](layout.md)。

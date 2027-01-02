# 排查空白、缺失与输入问题

[English](../../en/getting-started/troubleshoot.md) | [简体中文](troubleshoot.md)

按你实际看到的现象找到对应小节，先完成最小检查项，再调整样式或配置。

<a id="nothing-renders"></a>
## 画面完全没有文字

**常见原因：** 组件未启用、文本框尺寸为零、内容为空、文字颜色与背景色相同，或底层原生库尚未加载成功。

**依次检查：**

1. 确认对象上已添加并启用 `TextBlock`，且位于已启用的 Canvas 下。
2. 确认 `RectTransform` 的 **Width** 和 **Height** 均大于零，且没有被父级 `Mask` / `RectMask2D` 裁掉。
3. 确认 `TextBlockRenderTextureProducer` 的 **Content** 字段不为空（代码中对应 `producer.content`）。
4. 确认文字颜色与背景有对比度：默认文字颜色为白色，浅色背景可在 **Text Style → Text Color** 中改为深色（代码中对应 `producer.textStyle.textColor = Color.black`）。
5. 查看 Unity Console，先排除下方提到的 `DllNotFoundException` 或 ICU 启动报错。

**仍未解决：** 按[显示第一段文本](first-text.md)核对最小场景配置。

## Console 报错找不到原生库（`DllNotFoundException: libMilestro`）

**常见原因：** 托管 C# 代码已导入，但当前运行平台或 CPU 架构的原生插件库未加载。

**依次检查：**

1. 检查 `Assets/` 下是否存在当前平台对应的 `Milestro/Plugins/<platform>/<library>`（默认位于 `Assets/unity-plugins/Milestro/Plugins/`）。
2. 对照[支持平台清单](install.md#platforms)，确认当前目标平台与架构在预编译包内，并检查插件文件的 Unity Inspector 平台导入设置。
3. 确认托管 C# 代码与原生插件来自同一构建版本，不要混用不同版本的产物。
4. iOS 平台请确认导出的 Xcode 工程中包含 `FrameworkBinding.cpp` 与 `Milestro.framework`。

**仍未解决：** 查阅[安装指南](install.md)或[源码构建](../development/build.md)。

## 文本异常或 Console 报 ICU 初始化失败

**常见原因：** 缺少 ICU 数据文件，或 `Resources` 目录被改名导致运行时找不到资源。

**依次检查：**

1. 确认项目中存在 `Resources/Milestro/icudtl.dat.bytes`（默认位于 `Assets/unity-plugins/Resources/Milestro/icudtl.dat.bytes`；`Resources` 可位于 `Assets/` 下任意层级，但文件夹名不可改名）。
2. 确认文件保留 `.bytes` 后缀（Unity 借此将其导入为 `TextAsset`，运行时以键名 `Milestro/icudtl.dat` 加载）。
3. 如果缺失该文件，请重新解压预编译包；若直接从源码仓库开发，请按[源码构建](../development/build.md)生成 ICU 数据文件。
4. 只有在项目自行初始化 ICU 时，才应定义 `MILESTRO_NO_ICU_INIT`（见[运行时配置](../reference/configuration.md)）。

**仍未解决：** 查阅[安装指南](install.md)与[运行时配置](../reference/configuration.md)。

<a id="textinput-focus"></a>
## `TextInput` 无法聚焦或无法打字

**常见原因：** 场景中的输入模块不是新版 Input System，或 `com.unity.inputsystem` 版本不满足要求。

**依次检查：**

1. 确认场景中有且仅有一个启用的 `EventSystem`。
2. 确认 `EventSystem` 挂载的是 `InputSystemUIInputModule`（如果仍是旧版 `StandaloneInputModule`，在 Inspector 中点击 **Replace with InputSystemUIInputModule** 替换）。
3. 确认 `com.unity.inputsystem` 版本不低于 `1.16.0`，且 **Player Settings → Active Input Handling** 为 **Input System Package (New)** 或 **Both**。
4. 进阶诊断：查看 `HybridInputRuntime.Diagnostics` 中的 `SelectionStatus`、`ProviderId` 与 `LastDiagnostic`。

**仍未解决：** 查阅[创建第一个输入框](first-input.md)与[HybridInput 开发文档](../development/hybrid-input.md)。

## 可以聚焦打字，但输入法候选或切换焦点行为异常

**常见原因：** 焦点切换瞬间，平台输入法仍持有未提交的组合文本；Milestro 会作废旧会话并过滤其回调，系统候选窗的关闭时机由平台决定。

**依次检查：**

1. 在目标设备上复现一次：切出输入框后稍等，看系统候选窗是否自行关闭。
2. 切到另一个输入框继续打字，确认旧的组合文本不会被提交到新焦点。
3. 需要「切出即丢弃未提交文本」的严格取消时，对照下方已知限制确认当前平台的边界。

**仍未解决：** 查阅[已知限制：输入法组合与会话控制](../reference/limitations.md#hybridinput-ime-composition-and-session-control)。

<a id="rich-text-tags"></a>
## 富文本标签原样显示，或画面出现 `Render Error`

**常见原因：** 富文本解析器默认关闭（原样显示），或标记语法违反 XML 规则（显示错误）。

**依次检查：**

1. 如果 `<ruby>`、`<b>` 等标签按纯文本显示，在 `TextBlockRenderTextureProducer` 的 **Rich Text Parser** 下拉框选择 **Milestro Rich Text**（代码中对应 `producer.richTextParserId = Milestro.RichTextParser.XmlRichTextParser.Id`）。使用 Markdown 或 TMPro 语法时，分别选择 **Markdown**（`"markdown"`）或 **TMPro**（`Milestro.RichText.TMPro.TMProRichTextParser.Id`），并确认对应模块已导入。
2. 传入未注册的非空 `richTextParserId` 会直接报错，不会静默回退到纯文本。
3. 出现解析错误（Unity Editor 显示具体原因，Player 构建显示 `Render Error`）时，检查 Console 并核对常见语法问题：字面 `&` 未转义为 `&amp;`、使用了未知标签、嵌套 `<a>`、嵌套 `<ruby>`、单个 `<ruby>` 超过两个 `<rt>`（或两个 `<rt>` 在同一侧）、空属性值或 XML 闭合不匹配。

**仍未解决：** 查阅[富文本与解析器](../guides/rich-text.md)与[Milestro Markup 语法参考](../reference/markup.md#xml-parser-rules)。

## 文字被裁剪、字号异常变小或不换行

**常见原因：** 换行、单行模式、溢出模式、边距、自适应字号与布局组件之间相互影响。

**依次检查：**

1. 在 `TextBlockRenderTextureProducer` 上展开 **Paragraph Style**，确认 **Single Line**（`paragraphStyle.singleLine`）未误开（它会覆盖换行设置），并核对 **Wrap Mode**（`wrapMode`）与 **Text Overflow**（`textOverflow`）。
2. 检查 **Margin**（`margin`）和 `RectTransform` 尺寸是否过小导致内容被裁切。
3. 展开 **Auto Font Size**，检查 **Enabled**（`enableAutoFontSize`）、**Font Size Min**（`fontSizeMin`）和 **Font Size Max**（`fontSizeMax`）；如果挂载了 `TextBlockLayoutElement`，检查其宽高模式与 `ContentSizeFitter` 配置。

**仍未解决：** 查阅[布局与尺寸](../guides/layout.md)与[排版引擎参数](../reference/layout-engine.md)。

## 导入后编译报错缺少 ParaParty 程序集

**常见原因：** `Packages/manifest.json` 缺少必需的 Git 依赖，或 Package Manager 仍在拉取包。

**依次检查：**

1. 按[安装指南](install.md)确认 `party.para.util.colors` 和 `party.para.util.unitynative` 均已加入 `Packages/manifest.json`。
2. 确认本机已安装 Git 且网络可访问 GitHub，等待 Unity Package Manager 解析完成并重新编译。

**仍未解决：** 查阅[安装指南](install.md)。

## Editor 中显示正常，但打包 Player 后无法渲染

**常见原因：** 目标架构的原生插件未打进包、当前图形 API 与后端不匹配，或渲染目标格式不受支持。

**依次检查：**

1. 确认目标平台和 CPU 架构对应的原生插件已包含在构建产物中，且与托管代码来自同一修订。
2. 核对目标平台使用的图形 API 是否在支持范围内（桌面 OpenGL 与 Windows 包之外的桌面 Vulkan 为实验性后端）。
3. 确认渲染目标没有启用不支持的 MSAA，且 OpenGL ES 下未使用 `BGRA32`。

**仍未解决：** 查阅[渲染、合批与后端](../reference/rendering.md)与[已知限制](../reference/limitations.md)。

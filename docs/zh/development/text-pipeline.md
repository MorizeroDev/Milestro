# 文字管线实现

[English](../../en/development/text-pipeline.md) | [简体中文](text-pipeline.md)

本页记录文字准备、缓存和字形输出的实现。组件配置及回退条件见
[渲染参考](../reference/rendering.md#experimental-glyph-meshes)。

## 更新调度与布局

`TextPreparationScheduler` 收集 Canvas producer 的修改，并在 uGUI `PostLayout` 统一处理。
连续 setter 共享一次待处理工作；显式刷新会消费待处理更新，处理过程中产生的新修改则留待后续执行。
禁用或销毁 producer 时会取消其待处理工作。世界空间和独立 producer 保留同步更新路径。

TextLabel 保存原生字形位置和度量，让测量与纹理绘制复用同一布局。
供图集使用的紧凑视图带有所有者版本，必须同步消费；已发布的网格输出独立持有缓冲区。
Paragraph 则保存从实际绘制中导出的独立快照，导出不会额外触发 shaping 或 Layout。

动态 Paragraph 需要构建和布局；完整重排时，NoWrap 分别按探测宽度和最终宽度布局。
宽度查询使用 UTF-16 范围，原生 UTF-8 输入按与编辑一致的 SkUnicode 规则计数。

基础文字样式投影只复制富文本路径保留的字段；
随后仍按原顺序应用 block 和 payload 的覆盖，包括缩进、省略和竖排设置。

## 字体配置与缓存失效

托管同步每次读取实际字体配置。空配置清除用户映射；非空配置通过
`MilestroSkiaFontRegistryReplaceFontFamilyKeywordMappings` 传入完整表，
由原生代码与当前生效表比较后再决定是否替换。

归一化后的关键字插入顺序不影响等值判断，但 token 类型、值和排列顺序都参与比较。
空覆盖与缺少映射也不同。等值表保留缓存；实际变化、单个原生 setter、显式清缓存和成功注册字体
都会使缓存失效。对已经为空的表执行 reset 也会保留缓存。

生效表由原生集合持有，直接原生修改和集合重建会在下一次托管同步时被重新应用；
托管侧只需保存配置，无需维护镜像。传入的可变字典和返回列表只在同步调用期间读取，
修改请在同步之外进行。

缓存保留是 CPU 与内存的取舍。Paragraph 缓存按条目数限制；FontCollection 的 face、variation
缓存没有条目上限。估算原生缓存占用需单独测量，条目数上限也不能限定总字节数。

## 字形网格与纹理呈现

`TextGlyphAtlas` 为受支持的 TextLabel 和 TextBlock 输出共享 Alpha8 页面。
Paragraph 的 shaping、字体回退和断行仍由 SkParagraph 负责。
字形键包含字体身份、栅格设置、倍率和量化后的子像素相位；根据字体标志，
相位可采用四分之一像素步进，并保留 baseline snapping。
因此预热按字形与相位组合计：同一字符的其余相位组合会在首次出现时各自完成预热。

页面在被引用时保持 UV 稳定，并保留到最后一个输出引用释放；单个输出必须位于同一页。
网格缓冲区会尽量复用；动态布局和 Canvas 更新按需分配。

默认 Canvas 纹理呈现使用 `Resources/Milestro/TextPremultiplied.shader`，
避免边缘覆盖率被重复相乘；自定义材质仍按自身逻辑处理。
字形网格着色器为 `Resources/Milestro/TextGlyphMesh.shader`。字形网格目前默认关闭。

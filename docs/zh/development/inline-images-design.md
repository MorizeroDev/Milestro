# 内联图片与占位符

[English](../../en/development/inline-images-design.md) | [简体中文](inline-images-design.md)

`<img>` 通过资源 Provider 加载图片，由 TextBlock 的 uGUI Overlay 显示。
`<placeholder>` 只排版并提供几何，应用拥有其视觉对象。XML `<sprite>` 从 Provider 借用 Unity Sprite，
与 img 共享排版及 Overlay；不接收 GameObject 或 Prefab。
不带 src 的 img 应使用 placeholder。

## 资源入口

`ImageResources.Providers` 是全局 `ResourceProviderRouter<IImageResourceProvider>`。
Register 拒绝重复；Replace 要求已有注册；Unregister 返回是否移除；DefaultProvider 可替换。
scheme 使用 `[A-Za-z][A-Za-z0-9+.-]*`，不区分大小写。

仅字符串开头的 `scheme://` 选择显式 Provider，未知 scheme 抛出异常。
其余输入原样交给默认 Provider：路径按书写原样解释，空白与 URI 编码保留。
默认 Provider 记录错误并返回 null。图片入口额外识别标准 `data:` URI，
路由到注册的 data Provider；通用 Router 的规则保持不变。

内置 file Provider 使用 UnityWebRequestTexture，通过 `file://…` 加载。
Addressables 需要应用自行注册，不引入对应包依赖。

```csharp
public interface IImageResourceProvider
{
    Task<InlineResourceBorrow?> BorrowAsync(ImageRequest request, CancellationToken cancellationToken);
}
```

成功时返回 `InlineResourceBorrow.Create(new ImageResource(sprite), returnResource)`；null 表示没有资源，异常表示失败。
`ImageRequest.Source` 保留原始来源字符串，空白与 URI 编码原样传给 Provider。`ImageResources.BorrowAsync(source)`
仍是字符串便捷入口，路由之后创建 ImageRequest 交给 Provider。
图片与精灵 Provider 分别接收 ImageRequest 和 SpriteRequest，同一个类可自然重载两个接口方法。
Provider 自行清理获取失败前的部分资源。归还回调捕获 owner 的句柄，句柄始终由 Provider 持有和释放。
注册、获取和释放在 Unity 主线程调用；异步 I/O 不改变 Unity 对象的线程要求。
跨 TextBlock 缓存与底层资源的销毁都由 Provider 负责。

## 租约与生命周期

### Sprite Provider

应用设置 `SpriteResources.Provider`，实现以下接口；资产格式、名称与索引协议由项目自定：

```csharp
public interface ISpriteResourceProvider
{
    Task<InlineResourceBorrow?> BorrowAsync(SpriteRequest request, CancellationToken cancellationToken);
}
```

```xml
<sprite name="coin"/>
<sprite pack="items" style="height: 1.2em; vertical-align: middle">
  <item id="sword_001" rarity="rare"/>
</sprite>
```

`SpriteRequest.Attributes` 是全部属性的只读副本，属性实体已解码；包含 Milestro 消费的排版属性。
自定义属性原样透传给 Sprite Provider；即便带有 `src` 属性也按普通属性保留，仅 `<img>` 走图片 Provider 路由。
`Content` 是不含外层标签的 XML 片段，保留嵌套元素、文本、空白、注释和 CDATA。
XML reader 可能规范化引号、实体表示和换行，因此 `Content` 是等价表示，比较时请按解析后的含义。
内部片段仅交给 Sprite Provider；排版引擎把整个标签视作一个对象，不递归请求内部资源，也不把它用作失败替代文字。
空元素和显式空内容均可用，整个 sprite 占一个正文对象位置。

两个 Provider 保留不同的请求接口，共同返回 `InlineResourceBorrow`；应用可用一个类实现两个接口。
`InlineResourceBorrow` 是抽象基类，常规用法通过 `Create(resource, onReturn)` 创建默认实现。
需要封装状态时可继承它，通过 `base(resource)` 提供资源并重写 `ReturnCore()`。
`InlineResourceBorrow` 的 `Dispose` 由基类实现：归还前标记 `IsDisposed`，每次借用只执行一次归还回调。
借用对象的 `Resource` 是只读 `ImageResource`，包含 Sprite、固有尺寸和建议排版尺寸。
Sprite 在成功返回时必须可用；它是资源对象，不需要 Awake。
`SpriteResources.BorrowAsync` 返回 `InlineResourceBorrow`；每次成功借用必须创建独立的借用对象，
即使共享同一个 Sprite/handle，也分别归还。已归还或 Sprite 无效的借用被拒绝。
null 表示没有资源，异常表示获取失败；获取失败之前的部分资源由 Provider 清理。

Sprite 与 img 使用下述相同生命周期，`RefreshInlineImages()` 同时刷新两者。
TMPro 解析器也支持 `<sprite=0>`、`<sprite name="coin">`、`<sprite="items" index=0>`。
它们是单个内联对象，无需结束标签，Content 为空。主值为非负整数时映射为 index，
否则映射为 asset；属性名转小写，值保留。资源查找由同一个 Sprite Provider 负责。
name/index 必须且只能提供一个。TMP 模式只读取 name/index；自定义属性、CSS 尺寸与 color/tint/anim 会触发警告并保留原文，TMP_SpriteAsset 需由项目自己加载。
其他 parser 可通过 `ParagraphPayloadBuilder.AppendSprite(request, style)` 使用相同链路。

`ImageResources.BorrowAsync` 同样返回 `InlineResourceBorrow`。
两个入口共享取消、有效性检查及归还逻辑；已有借用的回调在替换或注销 Provider 后继续有效。
文件和 Data URI Provider 在自己的归还回调中销毁自己创建的
Sprite/Texture；Addressables Provider 应释放自己的句柄。

每个 producer 按内容中的出现位置建立绑定。重复图片分别获取租约；
自动字号、重复测量与布局复用绑定。共享解析器只负责解析；I/O 与资源状态由各 producer 的绑定管理。

- 内容或解析器变化、producer 禁用和销毁取消请求并释放资源。
- 取消后迟到的成功结果会直接释放，绑定保持失效。
- 只禁用 TextBlock 会隐藏 View，producer 保留资源供重新启用。
- 滚出视口、隐藏或透明时资源继续保留；回收 View 时才清空引用。
- `TextBlock.RefreshInlineImages()` 和 producer 同名方法释放旧绑定后重试。
  修改注册表后，已有内容需调用上述方法刷新。
- 失败只记录一次，后续帧沿用该结果。

Overlay 绘制使用 Sprite 自身的顶点、三角形及 UV，处理非中心 pivot、裁切网格及图集 UV；
裁剪时插值 UV，按图集区域的实际顶点几何处理。
Overlay 使用子级 MaskableGraphic，跟随滚动、缩放、横竖排和父级遮罩，
同时裁剪到内容框及文本视口，默认不拦截射线。Flow 模式下，Overlay 在当帧可见
范围更新之后定位，将已提交的输出坐标映射到文本网格使用的当前 Flow 范围，包括小数视口高度。
图片立即使用已接受渲染提交的几何，与同一帧内的文本切片保持一致；文字纹理可能先于完成回调抵达主线程。
链接命中仍使用已完成渲染的已发布几何。没有待完成提交时，图片使用已发布几何；短暂失效时保留相同内容版本的
上次显示。尚无公开 View 工厂和绑定事件；自定义交互 View 使用 placeholder。

## 标签与 CSS

```xml
<placeholder key="custom-view" width="24" height="24"/>
<img src="addressable://icons/coin" style="height: 1em; object-fit: contain"/>
<img src="icons/coin" width="24" height="24"/>
```

| 属性 | 支持 |
| --- | --- |
| width、height | 正数 px/em；img 还支持 CSS auto |
| margin 及四侧属性 | 非负 px/em，简写 1–4 个值 |
| vertical-align | middle（默认）、top、bottom、baseline |
| object-fit | contain（默认）、cover、fill、none、scale-down |
| object-position | 一或两个方向关键字/百分比，默认 center |
| opacity | 有限数值限制到 0–1 |
| visibility | visible、hidden，保留占位 |

object-fit、object-position、opacity 仅作用于图片显示。visibility 从祖先样式继承，
允许元素覆盖；此能力针对内联对象，不改变普通文字绘制。

CSS 尺寸覆盖标签属性。placeholder 必须有两个明确尺寸。img 和 sprite 指定一边时用固有比例
推导另一边，忽略 Provider 建议尺寸。两边 auto 时先使用 Provider 建议尺寸；建议仅一边时
另一边按固有比例推导。没有建议时高度 1em、宽度按比例。加载前比例暂用 1:1。
资源就绪会刷新测量和布局。em 使用有效字号，随自动字号改变。

`ImageResource.IntrinsicSize` 来自 `Sprite.rect.size`，描述纹理像素尺寸，只提供固有比例；
排版高度由样式或 `suggestedHeight` 决定，`pixelsPerUnit` 不参与换算。
img 和 sprite 的 Provider 都可返回可选 `suggestedWidth` / `suggestedHeight`：

```csharp
return InlineResourceBorrow.Create(
    new ImageResource(sprite, suggestedHeight: InlineResourceLength.Em(1.2f)),
    () => owner.Return(handle));
```

`InlineResourceLength.Pixels(24)` 表示固定排版 px，`Em(1.2f)` 表示随有效字号缩放。
数值必须有限且大于零；默认结构体值无效。两个建议尺寸都给出时允许不同于固有比例，
实际图像如何适配排版框仍由 object-fit 决定。

margin 包含在原生占位尺寸中，不合并。几何快照 Rect 是内容框，OuterRect 包含 margin；
Source 标识资源，key 用于业务，id 用于几何查询。Visible 同时反映样式和视口可见性。

横排 baseline 将框底边对齐字母基线；top/bottom 对齐行框边缘，middle 居中。
竖排 top 对齐列右边、bottom 对齐左边、middle 居中；baseline 将框左边放在列基线，
向右增长列厚。图片始终按直立方向绘制；Ruby 内的对象会被忽略并报错。

尺寸单位支持 px 与 em，margin 取非负 px/em。

## Data URI 与 SVG

DataUriImageResourceProvider 接受 `data:image/…`，支持 base64 和百分号编码二进制。
加号保持字面含义。PNG/JPEG 等由 Skia 解码，再读取 RGBA 生成 Unity 纹理，
保留上下方向及非预乘 Alpha。

`image/svg+xml` 按 MIME 单独走 SkSVGDOM，不能交给普通位图解码器。
SVG 优先使用根节点固有尺寸，缺少完整尺寸时使用 viewBox，否则使用 300×150。
SVG 只栅格化一次，放大时沿用已有光栅；SVG 内容需自包含，内部外部引用无额外加载器。
SVG 光栅每边最多 16384。XML 属性中的 SVG 先 URI 编码，再进行 XML 转义。

## 原生绑定

`MilestroImage.ReadRgbaPixels` 与 `Svg.Rasterize` 使用专用 C API，调用时原生库与托管插件需来自同一修订；绑定生成见[开发说明](README.md)。

# Inline images and placeholders

[English](inline-images-design.md) | [简体中文](../../zh/development/inline-images-design.md)

`<img>` loads through providers and displays through the TextBlock uGUI overlay.
`<placeholder>` only lays out geometry; the application owns its visual objects.
XML `<sprite>` borrows Unity Sprites from a provider and shares img layout and overlay rendering.
GameObjects and prefabs are not accepted. Use placeholder instead of img without src.

## Resource entry point

`ImageResources.Providers` is the global `ResourceProviderRouter<IImageResourceProvider>`.
Register rejects duplicates, Replace requires an existing registration, Unregister
reports removal, and DefaultProvider is replaceable. Schemes match
`[A-Za-z][A-Za-z0-9+.-]*`, case-insensitively.

Only an initial `scheme://` selects explicit routing. Unknown schemes throw.
Other input goes unchanged to the default provider: paths are interpreted as
written, with whitespace and URI encoding preserved. The default logs an error
and returns null.
The image entry point additionally recognizes standard `data:` URIs and selects
the registered data provider; the general router remains unchanged.

The built-in file provider uses UnityWebRequestTexture with `file://…`.
Applications supply Addressables providers; no Addressables dependency is added.

```csharp
public interface IImageResourceProvider
{
    Task<InlineResourceBorrow?> BorrowAsync(ImageRequest request, CancellationToken cancellationToken);
}
```

Return `InlineResourceBorrow.Create(new ImageResource(sprite), returnResource)` on success, null for no resource,
or throw on failure. Providers clean up partial allocations before throwing.
The return callback captures the owner's handles, which stay owned and released by the provider. Register, borrow, and dispose on the
Unity main thread; asynchronous I/O does not change Unity object threading rules.
Providers own cross-TextBlock caching and resource destruction.
`ImageRequest.Source` preserves the original source string, passing whitespace and URI encoding to the provider as written.
`ImageResources.BorrowAsync(source)` remains a string convenience entry point and creates the request
after routing. Image and sprite providers receive ImageRequest and SpriteRequest respectively,
so one class can naturally overload both interface methods.

## Leases and lifecycle

### Sprite provider

Set `SpriteResources.Provider` to an implementation of this interface. The project chooses
the asset format and name/index lookup protocol:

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

`SpriteRequest.Attributes` is a read-only copy of all attributes with entities decoded,
including layout attributes consumed by Milestro. Custom attributes pass through to the
Sprite provider; even `src` stays as an ordinary attribute here, and only `<img>` invokes
image-provider routing. `Content` is an XML fragment without the outer tag,
preserving nested elements, text, whitespace, comments, and CDATA. The XML reader may normalize
quotes, entity spelling, and line endings, so `Content` is an equivalent representation; compare it
by parsed meaning. Only the Sprite provider consumes the inner fragment; the
layout engine treats the whole tag as one object and neither requests nested
resources nor uses the content as failure fallback text. Both empty-element and
paired tags occupy one inline object position.

Both providers return `InlineResourceBorrow` while retaining distinct request interfaces.
`InlineResourceBorrow` is an abstract base class. Use `Create(resource, onReturn)` for the default
implementation, or derive a class, call `base(resource)`, and override `ReturnCore()` to encapsulate
state. Dispose is implemented by the base class: it marks `IsDisposed` before returning and invokes
the captured return callback once per borrow.
One application class can implement both. Its read-only `Resource` is an `ImageResource`
containing the Sprite, intrinsic dimensions, and suggested layout dimensions.
The Sprite must be usable on successful return; Sprite assets do not need Awake.
`SpriteResources.BorrowAsync` returns `InlineResourceBorrow`. Create a distinct borrow object for
every successful request, even when sharing a Sprite/handle. Already disposed borrows and invalid
Sprites are rejected.
Null means no resource; exceptions mean acquisition failure. Providers clean up partial resources
on failure.

Sprites share the lifecycle below with img; `RefreshInlineImages()` refreshes both.
The TMPro parser also supports `<sprite=0>`, `<sprite name="coin">`, and `<sprite="items" index=0>`.
These are single inline objects without closing tags and have empty Content. A nonnegative integer
primary value maps to index; otherwise it maps to asset. Attribute names are lowercased, values preserved.
The same Sprite provider handles lookup. Exactly one name/index selector is required. TMP mode reads
name/index only; custom attributes, CSS dimensions, and color/tint/anim trigger a warning and the tag
stays literal. TMP_SpriteAsset must be loaded by the project. Other parsers can use `ParagraphPayloadBuilder.AppendSprite(request, style)`.

`ImageResources.BorrowAsync` also returns `InlineResourceBorrow`.
Both entry points share cancellation, validity checks, and return handling.
Existing return callbacks remain bound after replacing or unregistering a provider.
File and Data URI providers destroy their sprites and
textures; Addressables providers release their own handles.

Each producer binds resources by content occurrence. Repeated images acquire
separate leases; auto sizing, measurement, and relayout reuse bindings.
Shared parsers only parse; I/O and resource state belong to each producer's bindings.

- Content/parser changes, producer disable, and destruction cancel and release.
- A late successful result after cancellation is released immediately and leaves the binding invalid.
- Disabling only TextBlock hides views while its producer retains resources.
- Resources stay loaded while offscreen, hidden, or transparent; references are cleared when the view is recycled.
- `TextBlock.RefreshInlineImages()` and its producer equivalent release and retry.
  After a registration change, call the method above to refresh existing content.
- A failure is logged once and the result is reused on later frames.

Child MaskableGraphics follow scrolling, scaling, writing mode, and ancestor masks.
Rendering uses Sprite vertices, triangles, and UVs, including off-center pivots, trimmed meshes,
and atlas UVs. Clipping interpolates UVs across the actual Sprite mesh geometry.
They clip to the content box and text viewport and do not intercept raycasts.
In flow mode the overlay is positioned after the visible range is applied for
the frame, so it stays aligned with the text slice within the same frame.
The overlay maps submitted output coordinates into the same current flow bounds
as the text mesh, including fractional viewport heights.
Image presentation uses the accepted render submission's geometry immediately:
the text texture can update before its completion callback reaches the main
thread.
Link hit testing still uses completed, published geometry. Without a pending
submission, images use published geometry; transient invalidation retains the
last presentation for the same content version.
Public view factories/binding events are not available; use placeholders for
custom interactive views.

## Tags and CSS

```xml
<placeholder key="custom-view" width="24" height="24"/>
<img src="addressable://icons/coin" style="height: 1em; object-fit: contain"/>
<img src="icons/coin" width="24" height="24"/>
```

| Property | Support |
| --- | --- |
| width, height | Positive px/em; images also support CSS auto |
| margin and physical longhands | Nonnegative px/em, 1–4-value shorthand |
| vertical-align | middle (default), top, bottom, baseline |
| object-fit | contain (default), cover, fill, none, scale-down |
| object-position | One or two directional keywords/percentages, center by default |
| opacity | Finite values clamped to 0–1 |
| visibility | visible/hidden, retaining layout space |

Fitting, positioning, and opacity affect image presentation only. Visibility
inherits from ancestor styles and supports overrides; it affects inline objects,
not ordinary text painting.

CSS dimensions override attributes. Placeholders require two explicit dimensions.
Images and sprites with one explicit dimension derive the other from intrinsic aspect ratio,
ignoring provider suggestions. With both auto, provider suggestions apply; if only one is suggested,
the other follows the intrinsic ratio. Without suggestions, height is 1em and width follows the ratio,
initially 1:1 until loaded.
Completion invalidates measurement/layout. Em follows effective font size.

`ImageResource.IntrinsicSize` comes from `Sprite.rect.size` and describes texture pixels.
It supplies the aspect ratio only; layout height comes from styles or `suggestedHeight`,
and `pixelsPerUnit` plays no part in the conversion.
Both image and sprite providers can supply optional `suggestedWidth` / `suggestedHeight`:

```csharp
return InlineResourceBorrow.Create(
    new ImageResource(sprite, suggestedHeight: InlineResourceLength.Em(1.2f)),
    () => owner.Return(handle));
```

`InlineResourceLength.Pixels(24)` expresses fixed layout pixels; `Em(1.2f)` scales with effective
font size. Values must be finite and positive; a default struct value is invalid.
Two suggestions can define a box with a different aspect ratio; object-fit still controls presentation.

Margins are part of native placeholder dimensions and do not collapse.
Geometry Rect is the content box, OuterRect includes margins, Source identifies
the resource, key identifies business content, and id identifies geometry.
Visible combines style and viewport visibility.

Horizontal baseline aligns the bottom edge to the alphabetic baseline, top/bottom
align to line edges, and middle centers. Vertically, top aligns right, bottom
aligns left, middle centers, and baseline places the left edge at the column
baseline, growing thickness to the right. Objects are always drawn upright;
objects inside Ruby are ignored with an error.

Dimensions accept px and em, and margins take nonnegative px/em.

## Data URIs and SVG

DataUriImageResourceProvider accepts `data:image/…`, with base64 or percent-encoded
binary bytes. Plus signs stay literal. PNG/JPEG and other raster formats use Skia
decoding and RGBA readback, preserving orientation and straight alpha.

MIME `image/svg+xml` selects SkSVGDOM instead of a bitmap codec. SVG uses root
intrinsic dimensions, then viewBox dimensions when incomplete, then 300×150.
SVG rasterization occurs once and enlarges from the cached raster; SVG content
must be self-contained, with no extra loader for external references inside SVG.
SVG raster dimensions are limited to 16384 per axis. URI-encode SVG before
XML-escaping attributes.

## Native pairing

`MilestroImage.ReadRgbaPixels` and `Svg.Rasterize` use dedicated C APIs; keep
the native library and managed plugin on the same revision. See the
[development README](README.md) for regenerating bindings.

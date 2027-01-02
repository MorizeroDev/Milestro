# 渲染、合批与后端

[English](../../en/reference/rendering.md) | [简体中文](rendering.md)

默认情况下，文本先绘制到 RenderTexture，再由 uGUI 或世界空间网格显示。
部分 Canvas 文字也可以使用下面介绍的字形网格。本页介绍渲染方式、合批和相关配置。

<a id="experimental-glyph-meshes"></a>
## 实验性字形网格（Mesh Glyph）

默认使用纹理渲染。如果要为 Canvas `TextBlock` 和使用字符串更新的 `TextLabel`
尝试共享字形网格，可以在创建文字前设置：

```csharp
Milestro.Configuration.MilestroConfiguration.Configuration.RenderSurface
    .EnableTextGlyphMesh = true;
```

当前仅支持 Gamma 色彩空间和白色源文字。可以用 Graphic 的 RGB tint 为输出着色；
如果直接把源文字设为其他颜色，组件仍会使用纹理渲染。

### 什么时候会回退？

未启用开关，或使用世界空间文字、`TextInput`、`TextLabel` 的 UTF-8 更新路径时，组件始终保持纹理渲染。

启用开关后，回退针对整个组件——即使只有一小段文字需要不支持的功能，整个文本框也会回退到纹理渲染：

- Linear 色彩空间、非白色源文字，或彩色字体（如彩色 emoji）。
- 竖排、内联占位符、背景、阴影、下划线或删除线。
- 顶点渐变或自定义显示材质。
- Graphic、CanvasRenderer 或父级 CanvasGroup 的透明度小于 1。
- 文字受祖先 `RectMask2D` 遮罩影响，且该遮罩启用了非零 softness。
- `TextLabel` 开启了 Raycast Target，或自身对象上有 `Mask`、`RectMask2D`。
- 超出字形数上限、单个输出放不进一页字形图集，或设备缺少所需 shader、Alpha8 支持。

祖先上的硬边 `RectMask2D` 可以正常使用。源文字透明度与整体透明度也不同：
白色源文字可以带 alpha，但通过 Graphic 或 CanvasGroup 淡出整个组件时会改用纹理。

单个输出必须放入一个图集页面。默认最多两个 2048 × 2048 页面，每组件最多 2048 个字形；
容量不足时同样使用纹理。参数见[配置参考](configuration.md#render-surface)。
该功能仍为实验选项，启用前应在目标平台检查画面和性能。
实现细节见[开发文档](../development/text-pipeline.md)。

### 回退后会变成独立纹理吗？

只要 `EnableAtlas` 开启且分配成功，兼容组件仍会共享渲染纹理图集；只有关闭这项配置、文字区域过大，
或图集分配被拒绝时，才会改用独立纹理。因此从字形网格回退到纹理渲染后，多个标签仍可共用同一张图集纹理与同一个 Canvas。

<a id="draw-call-batching"></a>
## 图集合批

TextBlock、TextInput 和普通 TextLabel 目标默认共享图集页。公开输出是纹理加 UV 矩形，
自定义呈现器必须同时使用二者，不能采样整页。显式 UnityAutoRenderTextureSurface /
UnitySkiaRenderTextureSurface 与 TextLabel 零分配提交路径仍使用独立目标。

```csharp
var surfaces = Milestro.Configuration.MilestroConfiguration.Configuration.RenderSurface;
surfaces.EnableAtlas = true;
surfaces.AtlasPageSize = 2048;
```

在创建文本前配置。RGBA 页约占边长平方乘 4 字节，2048 页约 16 MiB，1024 页约 4 MiB。
小页减少稀疏 UI 的最低分配，大页可容纳更多标签；页面还需要为边缘留白和碎片预留空间。
区域过大、页尺寸非法或分配被拒绝时，会按纹理预算和缩放策略改用独立纹理。

兼容 Graphic 可因共享纹理而合批；图集也会合并页面更新、跳过未变化的区域，从而减少绘制提交开销。
实际 draw call 数取决于 Canvas、材质、遮罩、裁剪和透明顺序。
世界空间合并网格不是 GPU instancing。

同一帧更新大量独立纹理时，部分更新可能延后到后续帧完成。

<a id="backends"></a>
## 后端与预编译原生插件路径

UnityAutoRenderTextureSurface 按 Unity 当前 graphics device 选择 Metal、D3D12、D3D11、Vulkan、
OpenGLES3、OpenGLCore，不改变 Unity API，也不在 Vulkan 后端缺失时自动切到 GLES。

预编译包 `milestro-unity-plugins.tar.gz` 中各平台的原生插件路径与启用后端：

| 平台 | 架构 | 包内原生插件路径 | 预编译后端配置 |
| --- | --- | --- | --- |
| Windows | x86-64 | `Milestro/Plugins/Win64/libMilestro.dll` | D3D12 / D3D11 与 Vulkan，随 Unity 图形设备选择（桌面 OpenGL 为实验性构建选项） |
| Linux | x86-64 | `Milestro/Plugins/Linux/x86_64/libMilestro.so` | 实验性桌面 OpenGL / Vulkan（Ubuntu 24.04 构建） |
| macOS | arm64 (Apple Silicon) | `Milestro/Plugins/MacOS/Aarch64/libMilestro.dylib` | Metal |
| Android | arm64-v8a | `Milestro/Plugins/Android/arm64-v8a/libMilestro.so` | GLES3；Vulkan 需 Android API 24+ |
| iOS | arm64 | `Milestro/Plugins/iOS/Milestro.framework` + `FrameworkBinding.cpp` | Metal（导出 Xcode 工程需同时包含这两个文件） |

### Direct3D 11

文字在 CPU 上光栅化，然后整张纹理上传到 GPU。

### Vulkan

Direct 默认通过 Skia Vulkan 直接绘制到 Unity 目标。
StagingCopy 则在 CPU 上光栅化，再将整张纹理复制上传到 GPU。

创建组件表面前设置 RenderSurface.VulkanBackend，或在显式 descriptor 上设置 VulkanBackend。
每个目标创建后固定，修改全局配置不热切换已有表面。
Android Vulkan 要求 API 24 或更新版本。
Windows 包同时内置 Direct3D 与 Vulkan；只有 Unity 使用 Vulkan 时才需要系统的 Vulkan loader。
其他平台的桌面 Vulkan 与桌面 OpenGL 是实验性构建选项，见[构建](../development/build.md)。

## 兼容性

- 不支持 MSAA 渲染纹理。
- GLES 拒绝 BGRA32，应使用 Auto/RGBA32。
- 托管代码与原生库必须来自同一修订，一起更新。源码构建见[开发文档](../development/build.md)。

## 预算与策略

RenderSurface 控制 raster scale、边长和单表面/总字节预算，默认值见 [配置](configuration.md#render-surface)。

| 情况 | 建议 |
| --- | --- |
| 大量相同材质 UI 标签 | 使用图集 |
| 静态文本 | 保持内容不变，跳过冗余提交 |
| 高频更新单行 | TextLabel |
| 大量世界空间段落 | WorldSpaceTextBlock + WorldSpaceTextBatch |
| 内存紧张 | 减小页或关闭图集 |
| 自定义渲染 | 使用低层 UnitySkia 表面并显式 Dispose |

<a id="scaling-and-sdf"></a>
## RenderTexture 与 TMP SDF：缩放、Canvas Scaler 与世界空间

TMP 常用 SDF 字形图集（像素着色器按距离场采样字形边缘），而 Milestro 默认把整段排版结果光栅化到共享 `RenderTexture` 图集页。对于熟悉 TMP 的开发者，缩放与清晰度可按源码机制分四种情况理解：

- **放大是否会糊 / `CanvasScaler` 如何生效**：Canvas 下的 `TextBlock` 与 `TextLabel` 会把 `RectTransform` 的四个角投影到屏幕像素空间来计算目标像素密度（`desiredScale`），**`CanvasScaler` 的缩放倍率与祖先 `Transform` 缩放都会计入该密度**。引擎按 `ScaleQuantum`（默认 `0.25`）量化倍率，并用 `ScaleHysteresis`（默认 `0.05`）防抖，上限受 `MaxScreenSpaceRasterScale`（默认 `2.0`）以及单表面像素/字节预算（默认 16M 像素 / 64 MiB）约束：
  - **在上限内**：增大 `CanvasScaler` 倍率或 UI 缩放并跨过量化步长时，Milestro 会重新评估所需表面，实际光栅分辨率变化时再按更高密度重绘；
  - **超过上限时**：光栅倍率会固定在 `MaxScreenSpaceRasterScale` 或预算上限，继续放大时纹理被拉伸、边缘可能变柔（此时优先增大字号，或在评估显存后调整 `MaxScreenSpaceRasterScale`，见[运行时配置：渲染表面](configuration.md#render-surface)）。
- **连续缩放动画何时触发重绘**：动画中的微小缩放波动若停留在 `ScaleHysteresis` 区间内不会重绘；量化倍率变化时会重新评估所需表面（匹配时可复用现有图集区域），实际分辨率变化时再重绘，具体的重分配与上传次数以目标设备实测为准。
- **World Space Canvas 与 `WorldSpaceTextBlock`**：
  - 放在 **`World Space Canvas`** 内的 `TextBlock` 仍按屏幕空间角点投影（使用 Canvas 的 `worldCamera` 或 `Camera.main`），镜头拉近或拉远导致量化倍率变化时会重新评估所需表面、实际分辨率变化时再重绘，并同样受 `MaxScreenSpaceRasterScale` 上限约束。
  - 脱离 Canvas 的 **`WorldSpaceTextBlock` / `WorldSpaceTextLabel`** 按固定的 `textureSizePixels` 与 `pixelsPerUnit` 精确光栅化，清晰度由这两项配置直接决定，不会随镜头距离动态重绘。

<a id="evaluation-checklist"></a>
## 在目标设备上评估性能与预算

决定替换哪些界面前，先确认三点预期，再按下方清单在目标设备上实测；[Windows x64 桌面实测基线](#desktop-baseline)仅作量级参考：

- **缩放与清晰度**：Canvas 文本会根据屏幕投影密度在 `MaxScreenSpaceRasterScale`（默认 `2.0`）与表面预算内量化评估并在实际分辨率变化时重绘；超过上限继续放大时边缘可能变柔，详见上方[RenderTexture 与 TMP SDF：缩放、Canvas Scaler 与世界空间](#scaling-and-sdf)。
- **内容更新代价**：文字不变时图集跳过重绘；每帧频繁改字会触发重新排版与纹理上传，高频单行计数器优先用 `TextLabel` 并对照实测。
- **显存与包体增量**：共享 RGBA 图集单页约 `AtlasPageSize² × 4` 字节（2048 约 16 MiB，1024 约 4 MiB）。评估包体时，请把**预编译原生库 + `icudtl.dat.bytes` 的固定增量**与**项目自带字体文件体积**分开核算。

**最小对照自测步骤（与现有 TMP 在同一设备、同分辨率、同字体与字号下比较）：**

1. **选三类代表界面**：静态菜单（冷启动与静止合批）、逐字揭示对白（`TextBlockTypewriter` 或中频更新）、每帧变动的高频计分板/计时器（对比 `TextLabel` 与 `TextBlock`）。
2. **区分两个阶段**：分别记录**冷启动首帧**（ICU 初始化、字体注册、首次光栅化）与**稳定更新阶段**。
3. **核对四项指标**：
   - **Unity Profiler**：主线程与渲染线程帧耗、托管 GC 分配；
   - **Memory Profiler**：`RenderTexture` 图集占用与字体常驻内存；
   - **Frame Debugger**：实际 draw call 批次，检查是否因 Canvas、材质、遮罩或透明层级被拆批；
   - **构建产物增量**：分别记录插件包本身与新增字体资产对目标平台安装包大小的影响。

<a id="desktop-baseline"></a>
## Windows x64 桌面实测基线（参考）

> 以下数据来自一台 Windows x64 桌面开发机上的 Standalone Development 构建，仅用于比较量级；
> Release、IL2CPP、移动端与其他图形后端请以目标设备的实测为准，具体测试环境见下文。

### 测试环境与采样口径

- **版本与后端**：Standalone Windows x86-64 Development 构建（`Mono2x`、`Linear` 色彩空间、`VSync = 0`），Unity `6000.3.27f2`、`com.unity.ugui 2.0.0`、Milestro `fa06a3a9`（Win64 `RelWithDebInfo`，`MILESTRO_ENABLE_CLI=OFF`、`MILESTRO_ENABLE_AVIF=OFF`）；分别测试 `Direct3D 11`（CPU 光栅化 + 整张纹理 `UpdateSubresource` 上传）与 `Direct3D 12`（Skia Ganesh GPU 直绘），其余后端未测。
- **字体与图集配置**：`LXGW WenKai Regular 1.530`（OFL 1.1）；Milestro 使用默认配置（`EnableAtlas = true`、`AtlasPageSize = 2048`、`EnableTextGlyphMesh = false`，光栅化缩放量子化为 `1.0×`）；TMP 对照用同一 TTF 生成 `1024×1024` `SDFAA` Multi-Atlas（`samplingPointSize = 90`、`padding = 9`）。
- **采样方法**：每场景独立进程冷启动（隔离 ICU 与图集初始化），预热 60 帧后采样 300 帧（单帧峰值操作重复 30 次），计时轮关闭内部诊断并另跑 60 帧诊断轮统计重建、排版与提交次数；CPU / Batches / GC / 内存取自 `ProfilerRecorder`，GPU 帧耗取自 `FrameTimingManager`。
- **数据口径与空场景基线**：下表 **CPU 帧耗为整帧数据**（含引擎与 Development 水印开销），**GC Alloc 为扣除空场景 `64 B` 中位数基线后的净增量**，Canvas Batches / Draw Calls 标注相对空场景的净增量。空场景基线：
  - `Direct3D 11`：整帧 CPU `0.181 ms`（P95 `0.249 ms`）、GPU P50 `0.042 ms`（均值 `0.154 ms`）、Batches / Draw Calls `3`、GC 中位数 `64 B`。
  - `Direct3D 12`：整帧 CPU `0.238 ms`（P95 `0.312 ms`）、GPU `0.050 ms`、Batches / Draw Calls `2`、GC 中位数 `64 B`。

### 场景一：静态文本与合批

1× 对白框：`880×180`、`28px`、74 字 / 3 行；100× 静态项：10×10 网格、每项 `172×48`、`16px`、共 1,481 字。

| 方案 | 后端 | 首次显示 / 含冷启动（ms） | 稳定态整帧 CPU 均值 / P95（ms） | 稳定态 GPU 均值 / P50（ms） | 图集与显存 | 净增 Batches / Draw Calls |
| --- | --- | --- | --- | --- | --- | --- |
| 1× `TextBlock` 对白框 | D3D11 | `82.95`（`124.67`） | `0.206 / 0.301` | `0.049 / 0.043` | 1 页 `2048×2048` RGBA，`16.00 MiB` | `+1 / +1` |
| 1× `TextBlock` 对白框 | D3D12 | `154.88`（`195.61`） | `0.236 / 0.332` | `0.056 / 0.055` | 1 页 `2048×2048` RGBA，`16.00 MiB` | `+1 / +1` |
| 100× 静态 `TextBlock` | D3D11 | `106.28`（`147.06`） | `0.348 / 0.440` | `0.050 / 0.047` | 1 页 `2048×2048` RGBA，`16.00 MiB` | `+1 / +1` |
| 100× 静态 `TextBlock` | D3D12 | `119.31`（`159.78`） | `0.332 / 0.414` | `0.060 / 0.059` | 1 页 `2048×2048` RGBA，`16.00 MiB` | `+1 / +1` |
| 100× 静态 `TextLabel` | D3D11 | `67.84`（`110.24`） | `0.325 / 0.407` | `0.128 / 0.048` | 1 页 `2048×2048` RGBA，`16.00 MiB` | `+1 / +1` |
| 100× 静态 `TextLabel` | D3D12 | `79.38`（`120.99`） | `0.301 / 0.380` | `0.060 / 0.060` | 1 页 `2048×2048` RGBA，`16.00 MiB` | `+1 / +1` |
| 100× 静态 TMP（Dynamic SDF）\* | D3D11 | `151.05`（`165.28`） | `0.214 / 0.282` | `0.047 / 0.046` | 2 页 `1024×1024` Alpha8，GPU `2.00 MiB`（含 CPU 副本 `4.00 MiB`） | `+2 / +2` |
| 100× 静态 TMP（Dynamic SDF）\* | D3D12 | `143.89`（`156.53`） | `0.252 / 0.503` | `0.082 / 0.082` | 2 页 `1024×1024` Alpha8，GPU `2.00 MiB`（含 CPU 副本 `4.00 MiB`） | `+2 / +2` |
| 100× 静态 TMP（Static SDF）\* | D3D11 | `98.82`（`105.81`） | `0.237 / 0.386` | `0.140 / 0.047` | 2 页 `1024×1024` Alpha8，GPU `2.00 MiB`（含 CPU 副本 `4.00 MiB`） | `+2 / +2` |
| 100× 静态 TMP（Static SDF）\* | D3D12 | `90.29`（`95.93`） | `0.230 / 0.282` | `0.085 / 0.084` | 2 页 `1024×1024` Alpha8，GPU `2.00 MiB`（含 CPU 副本 `4.00 MiB`） | `+2 / +2` |

- **首次显示列括号说明**：括号前为首次显示耗时，括号内为含冷启动耗时（Milestro 含 ICU 与字体注册，TMP 含字体资产加载）。
- **\*静态 TMP 截断条件**：100 项输入总计 `1,481` 字；在 `172×48` 单元尺寸下，TMP Dynamic 与 Static SDF 两组均截断了 20 个字符（实渲 `1,461 / 1,481` 字）。Dynamic SDF 冷态空图集起步动态写入 100 个唯一字符至 2 页，Static SDF 预烘焙 207 字至 2 页，因此均占 `+2` 个 Batch。
- Milestro 100 项全部合批至单页共享图集（`+1` Batch），首次 ICU + 字体注册约 `41 ms`，稳定态 0 次重建、0 次上传；D3D11 下 `100× TextLabel` 与 `TMP Static` 的 GPU 均值受各 1 帧单帧抖动（`1.80 ms` / `2.65 ms`）拉高，中位数分别为 `0.048 ms` 与 `0.047 ms`。

### 场景二：多行逐字对白（`TextBlockTypewriter`）

1× 对白框：`960×220`、`28px`、83 字形簇含 3 处 `<ruby>`，`30 字/秒`、`fadeGraphemes = 2`（关闭标点停顿以保证连续 300 帧每帧推进揭示；③a 与 ③b 单帧峰值各重复 30 次）。

| 采样阶段 | D3D11 整帧 CPU 均值 / P95（ms） | D3D12 整帧 CPU 均值 / P95（ms） | 段落重排 | 纹理更新（D3D11 vs. D3D12） | 每帧净增 GC（D3D11 / D3D12） |
| --- | --- | --- | --- | --- | --- |
| ① 整句已显示（稳定态） | `0.211 / 0.305` | `0.240 / 0.343` | 否（`0`） | 无（`0 次/帧`） | `0 B` / `0 B` |
| ② 逐字播放中（持续） | `1.083 / 1.633` | `0.534 / 0.704` | 否（`0`） | `1 次/帧`（D3D11 整页 `2048×2048` 上传；D3D12 GPU 直绘） | `3,576 B` / `3,472 B` |
| ③a 点击跳过 `SkipToEnd()`（单帧峰值） | `1.009 / 1.539` | `0.492 / 0.563` | 否（`0`） | 单次 1 帧提交（D3D11 整页上传；D3D12 GPU 直绘） | `3,576 B` / `3,472 B` |
| ③b 切下一句 `content` + `Play()`（单帧峰值） | `1.168 / 2.224` | `0.675 / 1.017` | 是（重建 `1` / 排版 `1`） | 单次 1 帧提交（含 XML 富文本解析） | `36,909 B` / `36,909 B`（约 `36 KiB`） |

### 场景三：每帧更新的计时器

同一计时器格式 `MM:SS.ff`（8 字符、`240×64`、`36px`），每帧更新，字符串路径使用预分配 `string[]`、UTF-8 路径使用预分配 `byte[8]` 以排除格式化分配干扰。

| 组件与更新路径 | D3D11 整帧 CPU 均值 / P95（ms） | D3D12 整帧 CPU 均值 / P95（ms） | 纹理分配与每帧更新机制 | 每帧净增 GC（D3D11 / D3D12） |
| --- | --- | --- | --- | --- |
| `TMP_Text`（Dynamic SDF，`SetCharArray` / 预分配 `string`） | `0.213 / 0.284`（`string` `0.216 / 0.276`） | `0.246 / 0.304`（`string` `0.247 / 0.330`） | `0 次 / 0 px`（预热后仅更新顶点网格） | `0 B` / `0 B` |
| `TextLabel` UTF-8（`SetTextUtf8NoAlloc`） | `0.234 / 0.314` | `0.511 / 0.706` | `1 次/帧`，**独立 `240×64` 纹理**（约 `60 KiB`；D3D11 上传整张独立纹理，D3D12 GPU 直绘） | `320 B` / `216 B` |
| `TextLabel` 常规字符串（`Text`） | `1.012 / 1.437` | `0.490 / 0.722` | `1 次/帧`，**共享 `2048×2048` 图集页**（D3D11 整页 `16 MiB` 上传；D3D12 GPU 直绘 `240×64` 区域） | `2,104 B` / `2,000 B` |
| `TextBlock` 字符串（`content`） | `1.062 / 1.329` | `0.559 / 0.759` | `1 次/帧`，共享 `2048×2048` 图集页，且每帧触发 `1` 次重建与 `2` 次排版 | `6,348 B` / `6,244 B` |

- **归因注意**：`TextLabel` 的 `SetTextUtf8NoAlloc`（配合 `PrepareTextUtf8NoAlloc`）与常规 `Text` 字符串路径**同时改变了纹理分配方式**（独立 `240×64` 纹理 vs. 共享 `2048×2048` 图集页）。D3D11 下 `0.234 ms` 与 `1.012 ms` 的差值主要源于整页 `16 MiB` 上传与 `60 KiB` 独立纹理上传之差，**不要将差值全部归因于 UTF-8 编码**（D3D12 GPU 直绘下两条路径耗时接近，分别为 `0.511 ms` 与 `0.490 ms`）。TMP Static SDF 对照结果与 Dynamic SDF 几乎一致（D3D11 `0.217 / 0.280 ms`、D3D12 `0.269 / 0.380 ms`，净 GC `0 B`）。

### 场景四：长文本与滚动列表

视口均为 `960×600`、开启 Elastic、连续滚动 300 帧。

| 场景 | D3D11 滚动整帧 CPU 均值 / P95（ms） | D3D12 滚动整帧 CPU 均值 / P95（ms） | RenderSurface 显存与内存峰值（D3D11 / D3D12） | 滚动更新范围与每帧净增 GC |
| --- | --- | --- | --- | --- |
| 单块长文本滚动（`TextBlock`，4,798 字 / 50 段，`22px`，内容高 `5,174 px`） | `1.233 / 1.886` | `0.564 / 0.838` | `16.00 MiB`（1 页 `2048×2048`；Unity 峰值 `80.72` / `81.32 MiB`，进程 Total Used `164.00` / `229.45 MiB`） | 0 重排；每帧重绘 `960×600` 视口并提交图集页（D3D11 整页上传，D3D12 GPU 直绘）；净 GC `3,472 B` |
| 50 项 `TextBlock` 滚动列表（共 2,250 字，每项 `920×84`、`20px`，内容高 `4,616 px`，`MilestroScrollRect` + `RectMask2D`） | `0.333 / 0.411` | `0.326 / 0.456` | `32.00 MiB`（2 页 `2048×2048`；Unity 峰值 `80.91` / `81.47 MiB`，进程 Total Used `181.01` / `230.41 MiB`） | 0 重排、0 重绘、0 纹理上传（仅移动 `content` 并由 `RectMask2D` 裁剪）；净 GC `0 B` |

### 从桌面基线得出的选型结论

- **静态批量 UI**：100 项 `TextBlock` / `TextLabel` 可合批进单页共享图集（`+1` Batch、稳定态 0 上传）；但默认 `2048×2048` RGBA 图集显存占 `16 MiB`，对照 TMP Alpha8 图集显存为 `2 MiB`（计入 CPU 副本共 `4 MiB`），内存敏感场景可调小 `AtlasPageSize`。
- **逐字对白（`TextBlockTypewriter`）**：逐字推进与 `SkipToEnd()` 均**不触发段落重排**；持续逐字播放阶段每帧仍会重绘，整帧 CPU 均值在 D3D12 下约 `0.53 ms`、在 D3D11 整页上传下约 `1.08 ms`，相对空场景的整帧托管分配每帧净增 `3,576 B`（D3D11）或 `3,472 B`（D3D12）；切换新句并重新解析富文本时单帧净增约 `36 KiB`。
- **高频计时器 / 计数器**：避免使用每帧重建排版的 `TextBlock`；纯数字计数器优先保留 TMP，若需在 Milestro 中实现且运行于 D3D11 等整页上传后端，应优先使用 `TextLabel` 独立表面的 `SetTextUtf8NoAlloc`。
- **长文本与滚动列表**：将长列表拆成多个独立 `TextBlock` 项配合 `MilestroScrollRect` + `RectMask2D` 可在滚动期间做到 **0 重绘、0 上传、0 净 GC**（代价是 50 项占 2 页 `32 MiB` 图集）；单块长文本只占 1 页显存，但滚动期间每帧重绘视口区域。

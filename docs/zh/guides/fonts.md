# 字体注册与回退

[English](../../en/guides/fonts.md) | [简体中文](fonts.md)

Milestro 通过 `FontRegistry` 在运行时注册字体文件（将原字体文件副本加上 `.bytes` 后缀导入为 `TextAsset`），并在组件上填写有序的**字体内部族名**列表，因此不需要把 Unity `Font` 或 `TMP_FontAsset` 直接拖到组件上。如果第一个字体缺少某个字符，Milestro 会依次尝试后面的字体，最后回退到操作系统字体。

- **系统字体回退 vs 自带字体**：系统回退适合在入门阶段快速看到文字，但 Windows、macOS、Android、iOS 的系统字体各不相同；需要跨平台一致外观（或保证生僻字、日文、彩色 Emoji 完整覆盖）时，仍需随项目携带并注册目标字体。
- **运行时图集与开销**：Milestro 不需要维护静态或动态 `TMP_FontAsset`，但运行时仍默认按段落光栅化到共享 `RenderTexture` 图集，因此仍有显存和更新开销（显存与更新策略见[渲染机制与评估方法](../reference/rendering.md)）。

## 一次走通：项目启动注册 + 多个文本框选用

把字体接入拆成两步最省心：**注册字体在项目启动时只做一次**，之后任意场景里的 `TextBlock` / `TextLabel` 直接填写族名即可，这套流程在桌面端和移动端通用：

### 第一步：准备字体并在启动时注册一次

以下以开源字体 [霞鹜文楷（LXGW WenKai）](https://github.com/lxgw/LxgwWenKai/releases) 为例（你也可以替换为项目自有 `.ttf`、`.otf`、`.ttc` 或 `.woff2` 字体；预编译插件包不附带第三方字体）：

1. **导入为 `.bytes` 副本**：把字体放进 `Assets/Fonts/` 并加上 `.bytes` 后缀（例如 `Assets/Fonts/LXGWWenKai-Regular.ttf.bytes`），让 Unity 将它导入为 `TextAsset`。
2. **挂一个启动注册脚本（只做一次）**：创建 `FontBootstrap.cs` 并挂到启动场景里一个处于激活状态的 GameObject 上，再将导入的 `.bytes` `TextAsset` 拖到它的 **Project Fonts** 列表。切场景后无需再次注册：

```csharp
using Milestro.Skia;
using UnityEngine;

public sealed class FontBootstrap : MonoBehaviour
{
    [SerializeField] private TextAsset[] projectFonts;

    private void Awake()
    {
        if (projectFonts == null)
        {
            return;
        }

        foreach (var fontAsset in projectFonts)
        {
            if (fontAsset != null)
            {
                // 同一注册键重复调用不会新增记录；相同字节使用不同 alias 会分别注册
                FontRegistry.RegisterFont(fontAsset);
            }
        }

        // 首次接入时从 Console 确认字体内部的真实族名（例如 "LXGW WenKai"）
        Debug.Log("Registered font families: " +
            string.Join(", ", FontRegistry.GetRegisteredFontFamilyNames()));
    }
}
```

### 第二步：在各个文本框里选择字体族

按下面顺序操作，避免把 Inspector 修改留在 Play Mode 里退出后丢失：

1. **进入 Play Mode 抄下真实族名**：查看 Console 输出（如 `Registered font families: LXGW WenKai`）或点击 Editor 菜单 **Milestro → Font Registry → List Registered Font Families**。
2. **先退出 Play Mode**：回到 Edit Mode 再修改组件配置（Play Mode 中对 Inspector 的修改会在退出时丢弃）。
3. **填写 Font Families**：选中 `TextBlock` 上的 `TextBlockRenderTextureProducer`，在 **Text Style → Font Families** 中按优先级填入族名——**Inspector 输入框里直接填名称，不要带引号**（例如第 1 项填 `LXGW WenKai`，第 2 项填 `sans-serif`）。
4. **保存场景或应用到 Prefab**（`Ctrl/Cmd + S` 或 **Overrides → Apply All**）。
5. **再次进入 Play Mode 验证**：`Awake()` / `Start()` 中的字体注册只在 Play Mode 与打包后的 Player 中执行，所以 Edit Mode 预览使用系统回退字体；进入 Play Mode 后才会执行注册。`Font Families` 按顺序回退：缺少字形时会落到后续字体或系统字体。

- **在 `TextBlock` 代码中设置**（C# 字符串数组写法需要引号）：

```csharp
using Milestro.Components;
using UnityEngine;

var producer = textBlock.GetComponent<TextBlockRenderTextureProducer>();
producer.textStyle.fontFamilies = new[] { "LXGW WenKai", "sans-serif" };
textBlock.Text = "自定义字体已生效。";
```

- **在 `TextLabel` 上设置**：单行 `TextLabel` 使用 `TextLabelRenderTextureProducer.fontFamily`（完整用法见 [TextLabel](text-label.md)）。

### 验证冷启动与确认未落回系统兜底

- **注意 Editor 跨次 Play 的状态保留**：Unity Editor 中原生插件在多次进入/退出 Play Mode 之间会常驻内存，上一次 Play 注册的字体可能仍留在单例中。验证冷启动初始化链路是否完整时，请在**独立 Player 构建**或**重启 Editor 后的首次 Play Mode** 下检查。
- **如何确认没有意外落回系统字体**：`FontRegistry` 目前不提供逐字查询「命中自定义字体还是系统兜底」的调试开关。请按三步核对：① 查看 `FontRegistry.GetRegisteredFontFamilyNames()`（或菜单 **Milestro → Font Registry → List Registered Font Families**）确认目标族名已在列表中；② 核对 `fontFamilies` 中的拼写（含空格与大小写）与注册列表完全一致，且排在 `sans-serif`/`system-ui` 等通用关键字之前（文件名 ≠ 内部族名，例如 `LXGWWenKai-Regular.ttf.bytes` 的族名是 `"LXGW WenKai"`）；③ 若画面字形仍与操作系统默认字体一致，请复查族名拼写、回退顺序以及启动脚本是否已执行。

## 注册时机、作用域与生命周期

- **进程级全局单例**：原生 C++ 侧的 `FontRegistry` 是进程级全局单例。任意位置调用 `RegisterFont*` 后，对整个应用内所有 `TextBlock`、`TextLabel`、`TextInput` 和世界空间文本生效。
- **注册时机与切换场景**：在项目启动或首个 UI 场景初始化时注册一次即可；**切换场景后无需重新注册**。注册成功后，底层会立即清理 `FontCollection` 缓存，后续布局与重绘会自动使用新字体。
- **重复注册与去重键**：以相同 `alias`（或未传 `alias` 时以相同字节哈希作为注册键）重复调用 `FontRegistry.RegisterFont` / `RegisterFontFromMemory` 时，同一注册键不会新增字体记录；相同字节使用不同 `alias` 会分别注册。

## 其他注册方式（按资源来源任选其一）

如果字体不是以 `TextAsset` 方式存放在项目中，改用下面任意一种方式即可（无需与上面的 `RegisterFont` 同时调用）：

- **从磁盘路径加载**（桌面端或已解压到本地的文件）：

  ```csharp
  FontRegistry.RegisterFontFromPath(fontPath);
  ```

- **从内存字节加载**（Android `StreamingAssets`、Addressables 或加密 AssetBundle，字节会被内部复制，调用返回后可立即释放原缓冲区）：

  ```csharp
  FontRegistry.RegisterFontFromMemory(fontBytes, "my-font"); // byte[] / ReadOnlySpan<byte>
  // 或传入已创建的 NativeArray<byte>：
  // FontRegistry.RegisterFontFromMemory(nativeArray);
  ```

## 字体族关键字与回退顺序

内置关键字为 `serif`、`sans-serif`、`monospace` 和 `system-ui`（默认 `system-ui`）。
你可以通过 `MilestroConfiguration.Configuration.FontFamily` 自定义 `heading`、`body`、`code` 等关键字映射。

- 关键字在构建段落时展开；如果列表中的第一个字体缺少某个字符，Milestro 会依次尝试后面的字体与系统回退字体。
- 富文本中用双引号包裹的名称（例如 `face="&quot;My Font&quot;, sans-serif"`）按字面字体族名精确匹配。

<a id="common-font-mistakes"></a>
## 常见字体问题

| 现象 | 常见原因 | 排查方式 |
| --- | --- | --- |
| Edit Mode 看不到自定义字体 | 只在 `Start()` 里注册了字体，尚未进入 Play Mode | 进入 Play Mode 验证；如需启动即就绪，在游戏入口或初始化器尽早调用 `RegisterFont` |
| 注册了字体但字形没有变化 | 填了文件名而不是字体内部的字体族名 | 调用 `FontRegistry.GetRegisteredFontFamilyNames()` 或在 Editor 菜单点击 **Milestro → Font Registry → List Registered Font Families** 核对真实名称 |
| 部分生僻字、带声调的拼音字母、日文或 Emoji 显示为方块 | 字体列表里的字体都不含这些字符，且目标平台缺少系统回退 | 在 `fontFamilies` 后追加包含对应字符的回退字体并先注册 |
| 移动端读不到字体文件 | 使用了桌面本地路径或直接读 Android 压缩包内路径 | 改用 `TextAsset`（`.bytes` 后缀）或将字节读入内存后调用 `FontRegistry.RegisterFontFromMemory` |

继续阅读：[文本与基础样式](text.md) · [富文本与解析器](rich-text.md) · [排查问题](../getting-started/troubleshoot.md)。

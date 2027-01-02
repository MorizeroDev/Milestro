# 安装到 Unity 项目

[English](../../en/getting-started/install.md) | [简体中文](install.md)

预编译 Unity 包已包含托管 C# 源码、原生插件和 ICU 数据，无需从源码编译。先按目标选路线，避免做多余步骤：

- **只想先体验示例** → 直接跳到[路线 A：打开独立 Demo](#try-demo)（无需修改 `manifest.json`，无需手动导入插件）。
- **接入已有 Unity 项目** → 按下方核对平台与版本后，执行[路线 B：安装到已有 Unity 项目](#install-existing)。

<a id="platforms"></a>
## 开始前先核对平台与版本

下表分别列出各平台的**预编译库覆盖**、**CI 构建与检查**与**真机验证状态**，方便在接入前核对目标平台是否仍需真机实测。完整的原生库路径、Xcode 绑定文件与渲染后端配置见[渲染、合批与后端](../reference/rendering.md#backends)，输入法、安全区与组件边界见[已知限制](../reference/limitations.md)。

| 平台 | 预编译库 | CI 构建与检查 | 真机验证 | 当前建议 |
| --- | --- | --- | --- | --- |
| Windows | `x86-64`（内置 D3D12 / D3D11 与 Vulkan；不含 arm64） | CI 预编译构建；CI 校验已编入 Vulkan 且不依赖 `vulkan-1.dll` | 需在目标机实测；Vulkan 待 Windows 真机验证 | 按[渲染与评估](../reference/rendering.md#evaluation-checklist)实测显存与帧耗 |
| Linux | `x86-64`（实验性桌面 OpenGL / Vulkan，Ubuntu 24.04 构建） | CI 预编译构建与运行时兼容检查 | 需在目标机实测 | 桌面 OpenGL / Vulkan 为实验性后端，启用前在目标机确认画面与性能 |
| macOS | **arm64（Apple Silicon）**（不含 Intel x86-64） | CI 预编译构建 | 需在目标机实测（IME 候选窗边界见[已知限制](../reference/limitations.md)） | 使用 `TextInput` 时实测系统 IME 焦点切换 |
| Android | **arm64-v8a**（不含 armeabi-v7a；Vulkan 需 API 24+） | CI 预编译构建 | 待真机验证 | 接入生产前在目标真机验证渲染、IME、触摸、安全区、包体与性能（见[已知限制](../reference/limitations.md)） |
| iOS | **arm64**（导出 Xcode 工程须含 `Milestro.framework` 与 `FrameworkBinding.cpp`） | CI 预编译构建 | 待真机验证（含 Xcode 导出） | 接入生产前在目标真机验证 Xcode 导出、IME、触摸、安全区、包体与性能（见[已知限制](../reference/limitations.md)） |

需要表中未包含的架构或自定义后端选项时，见[源码构建](../development/build.md)。

**Unity 版本与功能门槛：**

- **验证范围**：Unity `6000.3.27f2`（与 Demo 工程一致）。插件面向 Unity 6（需内置 `com.unity.ugui`）；使用其他 Unity 6 小版本时，升级后请先跑一遍自己的场景。
- **普通文本显示（`TextBlock` / `TextLabel`）**：只需 Unity 6 与下方两个 ParaParty 依赖，**不需要** Input System。
- **可编辑输入框（`TextInput`）**：额外需要 `com.unity.inputsystem >= 1.16.0` 与 `InputSystemUIInputModule`。
- **可选屏幕阅读器**：仅 `TextBlockAccessibility` / `TextInputAccessibility` 的屏幕阅读器能力需要 Unity `6000.3+` 与内置 `com.unity.modules.accessibility`。
- **可选 Markdown 模块**：仅在 **.NET Standard 2.1**（**API Compatibility Level**）下启用，其他配置会自动跳过编译；不需要 Markdown 时可移除 `Milestro.RichText.Markdown/` 及同级 `.meta`。

<a id="try-demo"></a>
## 路线 A：只想先体验（打开独立 Demo）

1. **确认环境**：本机已安装 Unity（推荐 `6000.3.27f2`）、Git，且可访问 GitHub（Demo 已内置插件与依赖声明，首次打开仍需 Git 和网络拉取两个 ParaParty 包）。
2. **下载 Demo**：从[下载渠道与版本核对](#download)获取 `milestro-unity-demo.zip`。
3. **解压工程**：解压直到能看到包含 `Assets/`、`Packages/`、`ProjectSettings/` 的 `milestro-unity-demo/` 目录（如果从 GitHub Actions 下载，需要连续解压两层 `.zip`）。
4. **运行场景**：在 Unity Hub 点击 **Add → Add project from disk** 选择该目录，打开 `Assets/Scenes/Demo.unity` 并点击 **Play**（展示页面会在进入 Play Mode 后生成）。

**进入 Play Mode 后推荐按顺序体验三页：**

1. **东亚竖排与注音**：点击顶部的**日语直排 / 繁体中文直排**与**竖排右起 / 竖排左起**按钮，再拖动右侧 **◧ 检视器**的**容器高度**滑块，观察自动换列与注音跟随正文排布（对应指南：[竖排与纵中横](../guides/vertical-writing.md) · [Ruby 注音](../guides/ruby.md)）。
2. **逐字打印与分页联排**：点击 **▶ 播放 / 重播**、**⏸ 暂停** 与 **⏭ 跳过** 体验不跳行的逐字对白，并在右侧调节**打印速度（字/秒）**、**渐显过渡字数**与**标点自动停顿**；下方还可切换**单框翻页**与**双栏连续续排**（对应指南：[制作视觉小说对话框（逐字打字机）](../guides/typewriter-dialogue.md)）。
3. **排版概览**：展开右侧 **◧ 检视器**，先看第一段 `中，「中文」、English` 中的 `，「` 和 `」、` 间距，再拨动**全角标点挤压**开关对比前后变化（效果对照见[文本与基础样式：OpenType 效果](../guides/text.md#opentype-comparison)）。也可拖动**字重 (100–1000)** 滑块（对应指南：[文本与基础样式](../guides/text.md)）。

**Demo 路线到此完成**：无需手动修改 `manifest.json`，也无需再导入插件包。Demo 适合体验效果和对照配置，不建议直接作为生产项目模板。可在 `milestro-unity-demo/build-info.json` 查看该 Demo 对应的构建修订。

**下一步——把刚才那句放进自己的 Canvas**：准备好在已有项目中试用时，按下方[路线 B：安装到已有 Unity 项目](#install-existing)导入插件，再直接运行[显示第一段文本：纯 Inspector 1 行小实验](first-text.md#mini-experiments)在自己的场景里复现注音与竖排。

<a id="install-existing"></a>
## 路线 B：安装到已有 Unity 项目

### 1. 添加必需的 ParaParty 依赖

`Milestro.asmdef` 直接引用两个 ParaParty Git 包。导入插件前，将以下两项合并到项目 `Packages/manifest.json` 的 `dependencies` 中（不要覆盖原有条目）：

```json
{
  "dependencies": {
    "party.para.util.colors": "https://github.com/ParaParty/ParaPartyUtil.git?path=Colors#v3.2.0",
    "party.para.util.unitynative": "https://github.com/ParaParty/ParaPartyUtil.git?path=UnityNative#v3.2.0"
  }
}
```

Unity Package Manager 解析 Git 依赖需要本机已安装 Git 且可访问 GitHub。建议等待 Unity 解析完成后再解压插件。

### 2. 下载插件包并解压到 `Assets/`

从[下载渠道与版本核对](#download)下载 `milestro-unity-plugins.tar.gz`（若从 Actions 下载，先解开外层 `.zip`），任选一种方式解压到项目 `Assets/` 目录：

- **图形界面**：
  - **Windows**：用 7-Zip 或 Windows 11 资源管理器解压（分两步的工具先解 `.gz` 再解 `.tar`），将得到的 `unity-plugins` 文件夹连同其中的 `.meta` 文件放入 `Assets/`。
  - **macOS**：在 Finder 中双击 `milestro-unity-plugins.tar.gz`，将解压出的 `unity-plugins/` 拖入 `Assets/`。
- **命令行**（Windows PowerShell、macOS 或 Linux，在 Unity 项目根目录执行）：

```sh
tar -xzf milestro-unity-plugins.tar.gz -C Assets
```

解压后的最终目录结构应如下所示（可以将 `unity-plugins/` 移到 `Assets/` 下其他子目录，但必须保持内部目录与 `.meta` 文件完整）：

```text
<unity-project>/
└── Assets/
    └── unity-plugins/
        ├── Milestro/                      # [必需] 核心 C# 源码与各平台原生插件（Plugins/）
        ├── Milestro.meta
        ├── Resources/                     # [必需，不可改名]
        │   └── Milestro/
        │       └── icudtl.dat.bytes       # ICU 数据文件（运行时加载键 Milestro/icudtl.dat）
        ├── Milestro.Editor/               # [推荐] 自定义 Inspector 与组件菜单
        ├── Milestro.Editor.meta
        ├── Milestro.InputSystem/          # [可选] TextInput 与按键提示的 Input System 集成
        ├── Milestro.InputSystem.meta
        ├── Milestro.RichText.TMPro/       # [可选] TMPro 富文本兼容解析器
        ├── Milestro.RichText.TMPro.meta
        ├── Milestro.RichText.Markdown/    # [可选] Markdown 富文本解析器（含 Markdig.dll）
        ├── Milestro.RichText.Markdown.meta
        ├── Milestro.Experimental/         # [可选] 实验性模块
        └── Milestro.Experimental.meta
```

**不要多套一层目录**：部分 Windows 解压工具（例如 7-Zip 的「解压到 `milestro-unity-plugins\`」）会额外建一层同名目录，变成 `Assets/milestro-unity-plugins/unity-plugins/Milestro/`。请把内层的 `unity-plugins/` 直接放入 `Assets/`，并确认项目中没有残留第二份插件副本。

**按需保留或跳过可选模块**（删除任意可选目录时，连同其同级 `.meta` 文件一起删除）：

| 目录 | 用途 | 依赖与取舍说明 |
| --- | --- | --- |
| `Milestro/` + `Resources/` | 核心渲染与 ICU 初始化 | **必须保留**；不要重命名 `Resources` 目录，也不要删除 `.meta` 文件 |
| `Milestro.Editor/` | Inspector 绘制器与菜单 | 建议保留，删除后仍可编译但会失去解析器下拉框等编辑体验 |
| `Milestro.RichText.Markdown/` | Markdown 富文本解析器（含 `Plugins/Markdig.dll` 与 `license.txt`） | 仅在 **.NET Standard 2.1**（**API Compatibility Level**）下启用，其他配置会自动跳过编译；不需要 Markdown 时可移除该目录及同级 `.meta` |
| `Milestro.RichText.TMPro/` | TMPro 富文本兼容层 | 不依赖 TextMesh Pro 包，仅依赖 `Milestro` 与 `party.para.util.colors`；不用可删除 |
| `Milestro.InputSystem/` | 可编辑 `TextInput` 与按键提示集成 | 仅在安装了 `com.unity.inputsystem >= 1.16.0` 时自动参与编译，未安装时无需手动删除 |
| `Milestro.Experimental/` | 实验性模块 | 不使用时可连同 `.meta` 删除 |

### 3. 确认安装成功

回到 Unity Editor 等待编译完成后检查三项：

1. **Console 无红错**：没有缺少 ParaParty 程序集、`DllNotFoundException` 或 ICU 初始化报错。
2. **菜单已出现**：选中 Canvas 下任意对象，**Add Component → Milestro** 中可以看到 **Text Block**。
3. **验证出字**：继续完成[显示第一段文本](first-text.md)。只显示文本的项目做到那里就已完成接入；需要可编辑输入框时，再看[创建第一个输入框](first-input.md)。

遇到编译失败、找不到原生库或 ICU 报错时，直接查阅[排查问题](troubleshoot.md)。

<a id="download"></a>
## 下载渠道与版本核对

- **推荐渠道（GitHub Releases，若已有发布版）**：前往 [GitHub Releases](https://github.com/MorizeroDev/Milestro/releases)，按目标下载：
  - 体验 Demo：`milestro-unity-demo.zip`
  - 接入已有项目：`milestro-unity-plugins.tar.gz`
- **备用渠道（尚无正式 Release 或需要最新 `master` 构建）**：登录 GitHub，打开 [Formal Build and Release 工作流](https://github.com/MorizeroDev/Milestro/actions/workflows/workflow-formal.yml) 中 `master` 分支最近一次成功的运行记录，在页面底部 **Artifacts** 下载：
  - `milestro-unity-demo`：Actions 打包为外层 `.zip` 套内层 `milestro-unity-demo.zip`，需解压两层。
  - `milestro-unity-plugins`：Actions 打包为外层 `.zip` 套内层 `milestro-unity-plugins.tar.gz`，先解外层 `.zip` 再解 `.tar.gz`。
- **如何核对构建修订**：Demo 工程根目录包含 `build-info.json`，记录了提交哈希与 Unity 版本；**`milestro-unity-plugins.tar.gz` 不包含 `build-info.json`**，插件用户请以所下载的 Release 标签或 Actions 运行记录为准。

## 常见安装方式、升级与卸载

- **Package Manager 与插件本体的区别**：Unity Package Manager 用于拉取 `party.para.util.colors` 和 `party.para.util.unitynative` 两个依赖；`apps/unity-plugins/` 目前不包含 `package.json`，因此**暂不能通过 UPM Git URL 直接安装 Milestro 本体**。
- **克隆仓库或只复制 C# 文件**：仅克隆仓库或复制 C# 文件无法完成安装。请下载预编译包或自行[从源码构建](../development/build.md)，以获得配套的原生库和 Unity 所需的 ICU 资源（`Resources/Milestro/icudtl.dat.bytes`）。
- **升级**：请始终将项目自己的字体、脚本、场景和 Prefab 放在 `Assets/unity-plugins/` 之外。升级时删除旧的插件目录（含对应 `.meta`）并整包解压新版 `milestro-unity-plugins.tar.gz`，保证托管代码与原生插件来自同一构建修订。
- **卸载**：确认插件目录内没有存放项目自有资源后，删除 `Assets/unity-plugins/` 及其 `.meta` 文件；如果项目其他地方不再使用 ParaParty，可同时从 `Packages/manifest.json` 移除两条 `party.para.util.*` 依赖。

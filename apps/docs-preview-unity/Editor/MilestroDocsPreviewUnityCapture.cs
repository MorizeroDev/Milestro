#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Milestro.Components;
using Milestro.Model;
using Milestro.RichTextParser;
using Milestro.Skia;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Canvas = UnityEngine.Canvas;
using Font = UnityEngine.Font;
using IOPath = System.IO.Path;
using Object = UnityEngine.Object;

/// <summary>
/// Unity 6 Editor batchmode capture entry point for Milestro's Unity Game-view
/// documentation screenshots.
///
/// Invoke via <c>apps/docs-preview-unity/capture_unity_previews.py</c> or directly
/// with Unity batchmode (without <c>-nographics</c> and without <c>-quit</c>):
/// <c>-batchmode -projectPath &lt;project&gt; -executeMethod MilestroDocsPreviewUnityCapture.Run</c>.
/// </summary>
public static class MilestroDocsPreviewUnityCapture
{
    private const int CaptureLayer = 30;
    private const string DefaultTempFontAssetPath = "Assets/__MilestroDocsPreviewCapture/LXGWWenKai-Regular.ttf";
    private const string RepoFontRelativePath = "tests/data/font/霞鹜文楷-Regular.ttf.bytes";
    private const string FontFamilyName = "LXGW WenKai";

    private const string EnvRepoRoot = "MILESTRO_DOCS_PREVIEW_REPO_ROOT";
    private const string EnvOutputDir = "MILESTRO_DOCS_PREVIEW_OUTPUT_DIR";
    private const string EnvTmpFontAsset = "MILESTRO_DOCS_PREVIEW_TMP_FONT_ASSET";
    private const string EnvMetadataPath = "MILESTRO_DOCS_PREVIEW_METADATA_PATH";
    private const string EnvOnly = "MILESTRO_DOCS_PREVIEW_ONLY";

    private const string Row1PlainText =
        "「真的？」他说。推荐阅读：《春日随笔》——中，「中文」、English 混排测试。";
    private const string Row2PlainText =
        "春日的阳光穿过窗棂，微风轻拂书页。在 Unity 6 中，Milestro 与 TextMesh Pro 在同一场景中并排对比默认换行与标点表现。";
    private const string Row3PlainText =
        "上海自来水来自海上 · HP 1/2 · MP 3/4";
    private const string Row3MilestroMarkup =
        "<p><ruby style=\"ruby-align: center\">上海<rt>shàng hǎi</rt></ruby>自来水来自海上 · <span style=\"font-feature-settings: 'frac' 1\">HP 1/2 · MP 3/4</span></p>";

    private const string FirstTextZhMarkup =
        "<p><font color=\"#38bdf8\"><b>高亮</b></font> · <span style=\"text-decoration: underline wavy #f43f5e\">波浪下划线</span> · <span style=\"-webkit-text-stroke: 2px #0284c7\">蓝色描边</span></p>\n" +
        "<p><span style=\"font-feature-settings: 'chws' 0\">「真的？」他说。</span> / <span style=\"font-feature-settings: 'chws' 1\">「真的？」他说。</span></p>";

    private const string FirstTextEnMarkup =
        "<p><font color=\"#38bdf8\"><b>Highlight</b></font> · <span style=\"text-decoration: underline wavy #f43f5e\">Wavy underline</span> · <span style=\"-webkit-text-stroke: 2px #0284c7\">Blue stroke</span></p>\n" +
        "<p><span style=\"font-feature-settings: 'chws' 0\">「真的？」他说。</span> / <span style=\"font-feature-settings: 'chws' 1\">「真的？」他说。</span></p>";

    private static readonly Color BgColor = Hex("#0f172a");
    private static readonly Color PanelBgColor = Hex("#131d33");
    private static readonly Color PanelBorderColor = Hex("#26354d");
    private static readonly Color DividerStrongColor = Hex("#334155");
    private static readonly Color DividerSubtleColor = Hex("#1e293b");
    private static readonly Color PrimaryTextColor = Hex("#f1f5f9");
    private static readonly Color MutedTextColor = Hex("#94a3b8");

    private static readonly uint[] Crc32Table = BuildCrc32Table();

    private sealed class CaptureJob
    {
        public string Name = "";
        public string OutputPath = "";
        public int Width;
        public int Height;
        public Action<CaptureContext> Build = null!;
    }

    private sealed class CaptureContext : IDisposable
    {
        public RenderTexture Target = null!;
        public GameObject CameraObject = null!;
        public Camera Camera = null!;
        public GameObject CanvasObject = null!;
        public Canvas Canvas = null!;
        public RectTransform CanvasRect = null!;
        public readonly List<TextBlockRenderTextureProducer> Producers = new List<TextBlockRenderTextureProducer>();
        public readonly List<TextMeshProUGUI> TmpTexts = new List<TextMeshProUGUI>();
        public readonly List<(string Label, TextBlockRenderTextureProducer Producer)> NamedProducers =
            new List<(string, TextBlockRenderTextureProducer)>();
        public readonly List<(string Label, TextMeshProUGUI Tmp)> NamedTmps =
            new List<(string, TextMeshProUGUI)>();

        public void Dispose()
        {
            if (CanvasObject != null) Object.DestroyImmediate(CanvasObject);
            if (CameraObject != null) Object.DestroyImmediate(CameraObject);
            if (Target != null)
            {
                Target.Release();
                Object.DestroyImmediate(Target);
            }
        }
    }

    private static readonly List<CaptureJob> Jobs = new List<CaptureJob>();
    private static int currentJobIndex;
    private static CaptureContext? activeContext;
    private static int framesInJob;
    private static int readySettleFrames;
    private static TMP_FontAsset? sharedTmpFont;
    private static string metadataOutputPath = "";
    private static readonly StringBuilder Report = new StringBuilder();
    private static bool finished;

    public static void Run()
    {
        try
        {
            Debug.Log("[MilestroDocsPreviewUnityCapture] Starting Unity Game-view screenshot capture.");

            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                throw new InvalidOperationException(
                    "SystemInfo.graphicsDeviceType is Null. Do not pass -nographics when capturing screenshots.");
            }

            var repoRoot = ResolveRepoRoot();
            var milestroFontSourcePath = IOPath.Combine(repoRoot, RepoFontRelativePath.Replace('/', IOPath.DirectorySeparatorChar));
            if (!File.Exists(milestroFontSourcePath))
            {
                throw new FileNotFoundException(
                    "Bundled OFL test font not found under repository root. Set " + EnvRepoRoot + " or -milestroRepoRoot.",
                    milestroFontSourcePath);
            }

            var outputDir = ResolveOption("-milestroOutputDir", EnvOutputDir)
                ?? IOPath.Combine(repoRoot, "build", "docs-preview-unity-out");
            Directory.CreateDirectory(outputDir);

            metadataOutputPath = ResolveOption("-milestroMetadataPath", EnvMetadataPath)
                ?? IOPath.Combine(outputDir, "capture-metadata.txt");

            var tmpFontAssetPath = ResolveOption("-milestroTmpFontAsset", EnvTmpFontAsset)
                ?? DefaultTempFontAssetPath;

            var only = (ResolveOption("-milestroOnly", EnvOnly) ?? "all").Trim().ToLowerInvariant();
            if (only != "all" && only != "compare" && only != "first-text")
            {
                throw new ArgumentException($"Unsupported capture target '{only}'. Expected: all | compare | first-text.");
            }

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            FontRegistry.RegisterFontFromPath(milestroFontSourcePath);
            var registeredFamilies = FontRegistry.GetRegisteredFontFamilyNames();
            if (!registeredFamilies.Contains(FontFamilyName))
            {
                throw new InvalidOperationException(
                    $"Expected font family '{FontFamilyName}' not registered. Registered: {string.Join(", ", registeredFamilies)}");
            }

            var needCompare = only == "all" || only == "compare";
            var needFirstText = only == "all" || only == "first-text";

            Report.Clear();
            Report.AppendLine($"UnityVersion={Application.unityVersion}");
            Report.AppendLine($"GraphicsDeviceType={SystemInfo.graphicsDeviceType}");
            Report.AppendLine($"ActiveColorSpace={QualitySettings.activeColorSpace}");
            Report.AppendLine($"MilestroRegisteredFamilies={string.Join(", ", registeredFamilies)}");

            if (needCompare)
            {
                var tmpShader = Shader.Find("TextMeshPro/Mobile/Distance Field");
                if (tmpShader == null)
                {
                    throw new InvalidOperationException(
                        "TextMeshPro/Mobile/Distance Field shader not found. Import TMP Essential Resources before capturing TMP comparisons.");
                }

                var importer = AssetImporter.GetAtPath(tmpFontAssetPath) as TrueTypeFontImporter;
                if (importer != null && !importer.includeFontData)
                {
                    importer.includeFontData = true;
                    importer.SaveAndReimport();
                }

                var unityFont = AssetDatabase.LoadAssetAtPath<Font>(tmpFontAssetPath);
                if (unityFont == null)
                {
                    throw new InvalidOperationException(
                        $"Failed to load staged Unity Font at '{tmpFontAssetPath}'. Copy {RepoFontRelativePath} with a .ttf extension into Assets first.");
                }

                sharedTmpFont = TMP_FontAsset.CreateFontAsset(
                    unityFont,
                    samplingPointSize: 90,
                    atlasPadding: 9,
                    renderMode: GlyphRenderMode.SDFAA,
                    atlasWidth: 1024,
                    atlasHeight: 1024,
                    atlasPopulationMode: AtlasPopulationMode.Dynamic,
                    enableMultiAtlasSupport: true);

                if (sharedTmpFont == null || sharedTmpFont.material == null || sharedTmpFont.material.shader == null)
                {
                    throw new InvalidOperationException("Failed to create Dynamic TMP_FontAsset or SDF material.");
                }

                Report.AppendLine($"TmpFont.FamilyName={sharedTmpFont.faceInfo.familyName}");
                Report.AppendLine($"TmpFont.StyleName={sharedTmpFont.faceInfo.styleName}");
                Report.AppendLine($"TmpFont.AtlasPopulationMode={sharedTmpFont.atlasPopulationMode}");
                Report.AppendLine($"TmpFont.IsMultiAtlasTexturesEnabled={sharedTmpFont.isMultiAtlasTexturesEnabled}");
                Report.AppendLine($"TmpFont.AtlasResolution={sharedTmpFont.atlasWidth}x{sharedTmpFont.atlasHeight}");
                Report.AppendLine($"TmpFont.SamplingPointSize={sharedTmpFont.faceInfo.pointSize}");
                Report.AppendLine($"TmpFont.AtlasPadding={sharedTmpFont.atlasPadding}");
                Report.AppendLine($"TmpFont.AtlasRenderMode={sharedTmpFont.atlasRenderMode}");
                Report.AppendLine($"TmpFont.GetFontFeatures={sharedTmpFont.getFontFeatures}");
                Report.AppendLine($"TmpFont.Shader={sharedTmpFont.material.shader.name}");
                Report.AppendLine($"TMP_Settings.GetFontFeaturesAtRuntime={TMP_Settings.getFontFeaturesAtRuntime}");
                Report.AppendLine($"TMP_Settings.FontFeatures={string.Join(", ", TMP_Settings.fontFeatures.Select(f => f.ToString()))}");
                Report.AppendLine($"TMP_Settings.HasLineBreakingRules={TMP_Settings.linebreakingRules != null}");
            }

            Jobs.Clear();
            if (needCompare)
            {
                Jobs.Add(new CaptureJob
                {
                    Name = "compare-tmp-vs-milestro-zh",
                    OutputPath = IOPath.Combine(outputDir, "compare-tmp-vs-milestro-zh.png"),
                    Width = 1200,
                    Height = 620,
                    Build = ctx => BuildCompareScene(ctx, isZh: true)
                });
                Jobs.Add(new CaptureJob
                {
                    Name = "compare-tmp-vs-milestro",
                    OutputPath = IOPath.Combine(outputDir, "compare-tmp-vs-milestro.png"),
                    Width = 1200,
                    Height = 620,
                    Build = ctx => BuildCompareScene(ctx, isZh: false)
                });
            }

            if (needFirstText)
            {
                Jobs.Add(new CaptureJob
                {
                    Name = "preview-unity-game-first-text-zh",
                    OutputPath = IOPath.Combine(outputDir, "preview-unity-game-first-text-zh.png"),
                    Width = 1000,
                    Height = 380,
                    Build = ctx => BuildFirstTextScene(ctx, isZh: true)
                });
                Jobs.Add(new CaptureJob
                {
                    Name = "preview-unity-game-first-text",
                    OutputPath = IOPath.Combine(outputDir, "preview-unity-game-first-text.png"),
                    Width = 1000,
                    Height = 380,
                    Build = ctx => BuildFirstTextScene(ctx, isZh: false)
                });
            }

            currentJobIndex = 0;
            finished = false;
            StartCurrentJob();
            EditorApplication.update += Tick;
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            CleanupAndExit(1);
        }
    }

    private static string ResolveRepoRoot()
    {
        var configured = ResolveOption("-milestroRepoRoot", EnvRepoRoot);
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return IOPath.GetFullPath(configured);
        }

        foreach (var start in new[] { Environment.CurrentDirectory, Application.dataPath })
        {
            if (string.IsNullOrWhiteSpace(start)) continue;
            var cur = new DirectoryInfo(IOPath.GetFullPath(start));
            while (cur != null)
            {
                var probe = IOPath.Combine(cur.FullName, RepoFontRelativePath.Replace('/', IOPath.DirectorySeparatorChar));
                if (File.Exists(probe))
                {
                    return cur.FullName;
                }
                cur = cur.Parent;
            }
        }

        throw new InvalidOperationException(
            $"Could not auto-detect Milestro repository root containing '{RepoFontRelativePath}'. " +
            $"Pass -milestroRepoRoot <path> or set {EnvRepoRoot}.");
    }

    private static string? ResolveOption(string cliFlag, string envName)
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; ++i)
        {
            if (string.Equals(args[i], cliFlag, StringComparison.OrdinalIgnoreCase))
            {
                var value = args[i + 1];
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }
            }
        }

        var env = Environment.GetEnvironmentVariable(envName);
        return string.IsNullOrWhiteSpace(env) ? null : env;
    }

    private static void StartCurrentJob()
    {
        if (activeContext != null)
        {
            activeContext.Dispose();
            activeContext = null;
        }

        if (currentJobIndex >= Jobs.Count)
        {
            FinishAll();
            return;
        }

        var job = Jobs[currentJobIndex];
        Debug.Log($"[MilestroDocsPreviewUnityCapture] Building job {currentJobIndex + 1}/{Jobs.Count}: {job.Name} ({job.Width}x{job.Height})");

        activeContext = CreateCaptureContext(job.Width, job.Height);
        job.Build(activeContext);

        Canvas.ForceUpdateCanvases();
        foreach (var tmp in activeContext.TmpTexts)
        {
            tmp.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: true);
        }
        foreach (var producer in activeContext.Producers)
        {
            producer.RebuildOutput(forceText: true);
        }

        framesInJob = 0;
        readySettleFrames = 0;
    }

    private static void Tick()
    {
        if (finished)
        {
            EditorApplication.update -= Tick;
            return;
        }

        try
        {
            if (activeContext == null)
            {
                StartCurrentJob();
                return;
            }

            var job = Jobs[currentJobIndex];
            ++framesInJob;

            Canvas.ForceUpdateCanvases();
            foreach (var tmp in activeContext.TmpTexts)
            {
                tmp.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: false);
            }

            var allReady = true;
            foreach (var producer in activeContext.Producers)
            {
                if (!producer.HasOutput || producer.OutputTexture == null)
                {
                    producer.RebuildOutput(forceText: false);
                    allReady = false;
                }
            }

            activeContext.Camera.Render();

            if (allReady)
            {
                ++readySettleFrames;
                if (readySettleFrames >= 8)
                {
                    CaptureAndSave(job, activeContext);
                    ++currentJobIndex;
                    StartCurrentJob();
                }
            }
            else if (framesInJob > 240)
            {
                var notReady = activeContext.NamedProducers
                    .Where(p => !p.Producer.HasOutput || p.Producer.OutputTexture == null)
                    .Select(p => $"{p.Label}(hasOutput={p.Producer.HasOutput}, tex={p.Producer.OutputTexture != null})");
                throw new TimeoutException(
                    $"Timed out waiting for Milestro producers in job '{job.Name}': {string.Join(", ", notReady)}");
            }
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            CleanupAndExit(1);
        }
    }

    private static void CaptureAndSave(CaptureJob job, CaptureContext ctx)
    {
        Canvas.ForceUpdateCanvases();
        foreach (var tmp in ctx.TmpTexts)
        {
            tmp.ForceMeshUpdate(ignoreActiveState: true, forceTextReparsing: false);
        }
        ctx.Camera.Render();

        var previous = RenderTexture.active;
        var tex = new Texture2D(job.Width, job.Height, TextureFormat.RGBA32, mipChain: false, linear: false);
        try
        {
            RenderTexture.active = ctx.Target;
            tex.ReadPixels(new Rect(0, 0, job.Width, job.Height), 0, 0);
            tex.Apply();

            var pixels = tex.GetPixels32();
            var corner = pixels[0];
            int nonBgCount = 0;
            byte maxR = 0, maxG = 0, maxB = 0;
            for (int i = 0; i < pixels.Length; ++i)
            {
                var p = pixels[i];
                if (Math.Abs(p.r - corner.r) > 3 || Math.Abs(p.g - corner.g) > 3 || Math.Abs(p.b - corner.b) > 3)
                {
                    ++nonBgCount;
                }
                if (p.r > maxR) maxR = p.r;
                if (p.g > maxG) maxG = p.g;
                if (p.b > maxB) maxB = p.b;
            }

            if (nonBgCount < 500)
            {
                throw new InvalidOperationException(
                    $"Captured image '{job.Name}' appears blank (nonBgCount={nonBgCount}, corner={corner}).");
            }

            var pngBytes = StripPngMetadata(tex.EncodeToPNG());
            File.WriteAllBytes(job.OutputPath, pngBytes);

            Report.AppendLine($"--- Job: {job.Name} ({job.Width}x{job.Height}) ---");
            Report.AppendLine($"  CanvasRect={ctx.CanvasRect.rect}, CameraPixelRect={ctx.Camera.pixelRect}, Frames={framesInJob}");
            Report.AppendLine($"  CornerPixelRGBA=({corner.r},{corner.g},{corner.b},{corner.a}), NonBgPixels={nonBgCount}, MaxRGB=({maxR},{maxG},{maxB})");
            foreach (var (label, tmp) in ctx.NamedTmps)
            {
                var rendered = tmp.GetRenderedValues(onlyVisibleCharacters: false);
                var features = string.Join(",", tmp.fontFeatures.Select(f => f.ToString()));
                Report.AppendLine(
                    $"  TMP[{label}]: lines={tmp.textInfo.lineCount}, chars={tmp.textInfo.characterCount}, " +
                    $"rendered={rendered.x:F1}x{rendered.y:F1}, rect={tmp.rectTransform.rect.width:F1}x{tmp.rectTransform.rect.height:F1}, " +
                    $"fontSize={tmp.fontSize}, wrap={tmp.textWrappingMode}, richText={tmp.richText}, " +
                    $"autoSize={tmp.enableAutoSizing}, paraSpacing={tmp.paragraphSpacing}, features=[{features}], " +
                    $"atlasCount={tmp.font.atlasTextures.Length}");
            }
            foreach (var (label, prod) in ctx.NamedProducers)
            {
                Report.AppendLine(
                    $"  Milestro[{label}]: output={prod.OutputWidth}x{prod.OutputHeight}, " +
                    $"content={prod.contentWidth:F1}x{prod.contentHeight:F1}, " +
                    $"viewport={prod.viewportWidth:F1}x{prod.viewportHeight:F1}, " +
                    $"fontSize={prod.textStyle.size}, wrap={prod.wrapMode}, richText='{prod.richTextParserId ?? ""}', " +
                    $"autoSize={prod.enableAutoFontSize}, paraSpacing={prod.paragraphStyle.paragraphSpacing}, " +
                    $"locale='{prod.textStyle.locale}'");
            }

            Debug.Log($"[MilestroDocsPreviewUnityCapture] Saved '{job.Name}.png' ({pngBytes.Length} bytes, nonBg={nonBgCount}).");
        }
        finally
        {
            RenderTexture.active = previous;
            Object.DestroyImmediate(tex);
        }
    }

    private static void FinishAll()
    {
        if (!string.IsNullOrWhiteSpace(metadataOutputPath))
        {
            var dir = IOPath.GetDirectoryName(metadataOutputPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllText(metadataOutputPath, Report.ToString(), new UTF8Encoding(false));
        }

        Debug.Log("[MilestroDocsPreviewUnityCapture] All captures completed.");
        CleanupAndExit(0);
    }

    private static void CleanupAndExit(int exitCode)
    {
        finished = true;
        EditorApplication.update -= Tick;
        if (activeContext != null)
        {
            activeContext.Dispose();
            activeContext = null;
        }
        if (sharedTmpFont != null)
        {
            Object.DestroyImmediate(sharedTmpFont);
            sharedTmpFont = null;
        }
        EditorApplication.Exit(exitCode);
    }

    private static CaptureContext CreateCaptureContext(int width, int height)
    {
        var readWrite = QualitySettings.activeColorSpace == ColorSpace.Linear
            ? RenderTextureReadWrite.sRGB
            : RenderTextureReadWrite.Default;
        var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, readWrite)
        {
            antiAliasing = 1,
            filterMode = FilterMode.Bilinear
        };
        rt.Create();

        var camGo = new GameObject("Capture Camera", typeof(Camera));
        var cam = camGo.GetComponent<Camera>();
        cam.enabled = false;
        cam.orthographic = true;
        cam.orthographicSize = height / 2f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = BgColor;
        cam.cullingMask = 1 << CaptureLayer;
        cam.targetTexture = rt;
        cam.allowHDR = false;
        cam.allowMSAA = false;
        camGo.transform.position = new Vector3(0f, 0f, -10f);

        var canvasGo = new GameObject("Capture Canvas", typeof(RectTransform), typeof(Canvas));
        canvasGo.layer = CaptureLayer;
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 10f;
        canvas.scaleFactor = 1f;
        canvas.pixelPerfect = false;

        return new CaptureContext
        {
            Target = rt,
            CameraObject = camGo,
            Camera = cam,
            CanvasObject = canvasGo,
            Canvas = canvas,
            CanvasRect = (RectTransform)canvasGo.transform
        };
    }

    private static void BuildCompareScene(CaptureContext ctx, bool isZh)
    {
        // Horizontal layout math: 60 + 520 + 40 + 520 + 60 = 1200 px; Height = 620 px
        const float leftX = 60f;
        const float rightX = 620f;
        const float colW = 520f;

        AddRectImage(ctx.CanvasRect, "CenterDivider", 600f, 22f, 1f, 576f, DividerSubtleColor);

        var leftHeader = isZh ? "TextMesh Pro（动态字体）" : "TextMesh Pro (Dynamic)";
        var rightHeader = isZh ? "Milestro（TextBlock）" : "Milestro (TextBlock)";
        AddMilestroLabel(ctx, "HeaderLeft", leftX, 22f, colW, 32f, leftHeader, 22f, PrimaryTextColor, isZh ? "zh-Hans" : "en-US");
        AddMilestroLabel(ctx, "HeaderRight", rightX, 22f, colW, 32f, rightHeader, 22f, PrimaryTextColor, isZh ? "zh-Hans" : "en-US");

        AddRectImage(ctx.CanvasRect, "HeaderRuleLeft", leftX, 58f, colW, 1f, DividerStrongColor);
        AddRectImage(ctx.CanvasRect, "HeaderRuleRight", rightX, 58f, colW, 1f, DividerStrongColor);

        var row1Label = isZh ? "纯文本 · 相邻全角标点" : "Plain text · Adjacent full-width punctuation";
        AddMilestroLabel(ctx, "Row1LabelLeft", leftX, 68f, colW, 20f, row1Label, 14f, MutedTextColor, isZh ? "zh-Hans" : "en-US");
        AddMilestroLabel(ctx, "Row1LabelRight", rightX, 68f, colW, 20f, row1Label, 14f, MutedTextColor, isZh ? "zh-Hans" : "en-US");

        AddTmpSpecimen(ctx, "Row1Tmp", leftX, 92f, colW, 132f, Row1PlainText, richText: false);
        AddMilestroSpecimen(ctx, "Row1Milestro", rightX, 92f, colW, 132f, Row1PlainText, richTextParserId: "");

        AddRectImage(ctx.CanvasRect, "Row12RuleLeft", leftX, 226f, colW, 1f, DividerSubtleColor);
        AddRectImage(ctx.CanvasRect, "Row12RuleRight", rightX, 226f, colW, 1f, DividerSubtleColor);

        var row2Label = isZh ? "纯文本 · 同宽（520 px）多行混排换行" : "Plain text · Multi-line CJK/Latin wrap (520 px)";
        AddMilestroLabel(ctx, "Row2LabelLeft", leftX, 236f, colW, 20f, row2Label, 14f, MutedTextColor, isZh ? "zh-Hans" : "en-US");
        AddMilestroLabel(ctx, "Row2LabelRight", rightX, 236f, colW, 20f, row2Label, 14f, MutedTextColor, isZh ? "zh-Hans" : "en-US");

        AddTmpSpecimen(ctx, "Row2Tmp", leftX, 260f, colW, 172f, Row2PlainText, richText: false);
        AddMilestroSpecimen(ctx, "Row2Milestro", rightX, 260f, colW, 172f, Row2PlainText, richTextParserId: "");

        AddRectImage(ctx.CanvasRect, "Row23RuleLeft", leftX, 436f, colW, 1f, DividerSubtleColor);
        AddRectImage(ctx.CanvasRect, "Row23RuleRight", rightX, 436f, colW, 1f, DividerSubtleColor);

        var row3LeftLabel = isZh
            ? "纯文本基线（不含 Ruby / frac 标签）"
            : "Plain text baseline (no Ruby / frac markup)";
        var row3RightLabel = isZh
            ? "仅 Milestro 富文本特性（原生 Ruby + 局部 frac）"
            : "Milestro Rich Text only (native Ruby + per-span frac)";
        AddMilestroLabel(ctx, "Row3LabelLeft", leftX, 446f, colW, 20f, row3LeftLabel, 14f, MutedTextColor, isZh ? "zh-Hans" : "en-US");
        AddMilestroLabel(ctx, "Row3LabelRight", rightX, 446f, colW, 20f, row3RightLabel, 14f, MutedTextColor, isZh ? "zh-Hans" : "en-US");

        AddTmpSpecimen(ctx, "Row3Tmp", leftX, 472f, colW, 128f, Row3PlainText, richText: false);
        AddMilestroSpecimen(ctx, "Row3Milestro", rightX, 472f, colW, 128f, Row3MilestroMarkup, richTextParserId: XmlRichTextParser.Id);
    }

    private static void BuildFirstTextScene(CaptureContext ctx, bool isZh)
    {
        // Output 1000 x 380 (#0f172a) framing centered 920 x 300 panel containing
        // Hello Text (RectTransform 800 x 200) with TextBlock + TextBlockRenderTextureProducer.
        var panelBorder = CreateTopLeftRect(ctx.CanvasRect, "PanelBorder", 40f, 40f, 920f, 300f);
        var borderImg = panelBorder.gameObject.AddComponent<Image>();
        borderImg.color = PanelBorderColor;
        borderImg.raycastTarget = false;

        var panelInner = CreateTopLeftRect(panelBorder, "Panel", 1f, 1f, 918f, 298f);
        var innerImg = panelInner.gameObject.AddComponent<Image>();
        innerImg.color = PanelBgColor;
        innerImg.raycastTarget = false;

        var helloGo = new GameObject("Hello Text", typeof(RectTransform));
        helloGo.layer = CaptureLayer;
        var helloRect = (RectTransform)helloGo.transform;
        helloRect.SetParent(panelBorder, false);
        helloRect.anchorMin = new Vector2(0.5f, 0.5f);
        helloRect.anchorMax = new Vector2(0.5f, 0.5f);
        helloRect.pivot = new Vector2(0.5f, 0.5f);
        helloRect.sizeDelta = new Vector2(800f, 200f);
        helloRect.anchoredPosition = new Vector2(0f, -46f);

        var textBlock = helloGo.AddComponent<TextBlock>();
        textBlock.raycastTarget = false;
        var producer = helloGo.GetComponent<TextBlockRenderTextureProducer>();
        producer.textStyle.fontFamilies = new[] { FontFamilyName };
        producer.textStyle.size = 36f;
        producer.textStyle.textColor = PrimaryTextColor;
        producer.textStyle.locale = isZh ? "zh-Hans" : "en-US";
        producer.enableAutoFontSize = false;
        producer.wrapMode = TextBlockWrapMode.Wrap;
        producer.paragraphStyle.writingMode = WritingMode.HorizontalTb;
        producer.paragraphStyle.paragraphSpacing = 12f;
        producer.richTextParserId = XmlRichTextParser.Id;
        producer.content = isZh ? FirstTextZhMarkup : FirstTextEnMarkup;

        ctx.Producers.Add(producer);
        ctx.NamedProducers.Add(("HelloText", producer));
    }

    private static void AddTmpSpecimen(CaptureContext ctx, string name, float x, float y, float w, float h, string text, bool richText)
    {
        var rect = CreateTopLeftRect(ctx.CanvasRect, name, x, y, w, h);
        var tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.raycastTarget = false;
        tmp.font = sharedTmpFont;
        tmp.fontSize = 34f;
        tmp.color = PrimaryTextColor;
        tmp.enableAutoSizing = false;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.alignment = TextAlignmentOptions.TopLeft;
        tmp.paragraphSpacing = 12f;
        tmp.richText = richText;
        tmp.margin = Vector4.zero;
        tmp.text = text;

        ctx.TmpTexts.Add(tmp);
        ctx.NamedTmps.Add((name, tmp));
    }

    private static void AddMilestroSpecimen(CaptureContext ctx, string name, float x, float y, float w, float h, string text, string richTextParserId)
    {
        var rect = CreateTopLeftRect(ctx.CanvasRect, name, x, y, w, h);
        var textBlock = rect.gameObject.AddComponent<TextBlock>();
        textBlock.raycastTarget = false;
        var producer = rect.gameObject.GetComponent<TextBlockRenderTextureProducer>();
        producer.textStyle.fontFamilies = new[] { FontFamilyName };
        producer.textStyle.size = 34f;
        producer.textStyle.textColor = PrimaryTextColor;
        producer.textStyle.locale = "zh-Hans";
        producer.enableAutoFontSize = false;
        producer.wrapMode = TextBlockWrapMode.Wrap;
        producer.paragraphStyle.writingMode = WritingMode.HorizontalTb;
        producer.paragraphStyle.textAlign = TextAlign.Start;
        producer.paragraphStyle.paragraphSpacing = 12f;
        producer.richTextParserId = richTextParserId;
        producer.content = text;

        ctx.Producers.Add(producer);
        ctx.NamedProducers.Add((name, producer));
    }

    private static void AddMilestroLabel(CaptureContext ctx, string name, float x, float y, float w, float h, string text, float fontSize, Color color, string locale)
    {
        var rect = CreateTopLeftRect(ctx.CanvasRect, name, x, y, w, h);
        var textBlock = rect.gameObject.AddComponent<TextBlock>();
        textBlock.raycastTarget = false;
        var producer = rect.gameObject.GetComponent<TextBlockRenderTextureProducer>();
        producer.textStyle.fontFamilies = new[] { FontFamilyName };
        producer.textStyle.size = fontSize;
        producer.textStyle.textColor = color;
        producer.textStyle.locale = locale;
        producer.enableAutoFontSize = false;
        producer.wrapMode = TextBlockWrapMode.NoWrap;
        producer.paragraphStyle.writingMode = WritingMode.HorizontalTb;
        producer.paragraphStyle.textAlign = TextAlign.Start;
        producer.richTextParserId = "";
        producer.content = text;

        ctx.Producers.Add(producer);
        ctx.NamedProducers.Add((name, producer));
    }

    private static void AddRectImage(RectTransform parent, string name, float x, float y, float w, float h, Color color)
    {
        var rect = CreateTopLeftRect(parent, name, x, y, w, h);
        var img = rect.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
    }

    private static RectTransform CreateTopLeftRect(RectTransform parent, string name, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = CaptureLayer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, -y);
        return rect;
    }

    private static Color Hex(string hex)
    {
        if (!ColorUtility.TryParseHtmlString(hex, out var color))
        {
            throw new ArgumentException($"Invalid hex color: {hex}");
        }
        return color;
    }

    /// <summary>
    /// Strips all PNG chunks other than IHDR, IDAT, and IEND while validating CRC32 checksums.
    /// </summary>
    private static byte[] StripPngMetadata(byte[] png)
    {
        if (png.Length < 8 ||
            png[0] != 0x89 || png[1] != 0x50 || png[2] != 0x4E || png[3] != 0x47 ||
            png[4] != 0x0D || png[5] != 0x0A || png[6] != 0x1A || png[7] != 0x0A)
        {
            throw new InvalidDataException("Encoded buffer is not a valid PNG.");
        }

        using var output = new MemoryStream(png.Length);
        output.Write(png, 0, 8);

        int pos = 8;
        bool sawIhdr = false;
        bool sawIdat = false;
        bool sawIend = false;

        while (pos < png.Length)
        {
            if (pos + 12 > png.Length)
            {
                throw new InvalidDataException("Truncated PNG chunk header.");
            }

            uint length = ReadUInt32BigEndian(png, pos);
            int totalChunkLength = checked(12 + (int)length);
            if (pos + totalChunkLength > png.Length)
            {
                throw new InvalidDataException("Truncated PNG chunk payload.");
            }

            string chunkType = Encoding.ASCII.GetString(png, pos + 4, 4);
            uint storedCrc = ReadUInt32BigEndian(png, pos + 8 + (int)length);
            uint computedCrc = ComputeCrc32(png, pos + 4, checked(4 + (int)length));
            if (storedCrc != computedCrc)
            {
                throw new InvalidDataException($"CRC32 mismatch in PNG chunk '{chunkType}'.");
            }

            if (chunkType == "IHDR" || chunkType == "IDAT" || chunkType == "IEND")
            {
                if (chunkType == "IHDR") sawIhdr = true;
                else if (chunkType == "IDAT") sawIdat = true;
                else if (chunkType == "IEND") sawIend = true;
                output.Write(png, pos, totalChunkLength);
            }

            pos += totalChunkLength;
        }

        if (!sawIhdr || !sawIdat || !sawIend)
        {
            throw new InvalidDataException("PNG is missing one or more required chunks (IHDR/IDAT/IEND).");
        }

        return output.ToArray();
    }

    private static uint ReadUInt32BigEndian(byte[] data, int offset)
    {
        return ((uint)data[offset] << 24) |
               ((uint)data[offset + 1] << 16) |
               ((uint)data[offset + 2] << 8) |
               data[offset + 3];
    }

    private static uint[] BuildCrc32Table()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; ++n)
        {
            uint c = n;
            for (int k = 0; k < 8; ++k)
            {
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : (c >> 1);
            }
            table[n] = c;
        }
        return table;
    }

    private static uint ComputeCrc32(byte[] data, int offset, int count)
    {
        uint crc = 0xFFFFFFFFu;
        for (int i = 0; i < count; ++i)
        {
            crc = Crc32Table[(crc ^ data[offset + i]) & 0xFF] ^ (crc >> 8);
        }
        return crc ^ 0xFFFFFFFFu;
    }
}

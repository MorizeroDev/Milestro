using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Configuration;
using Milestro.Skia;
using Unity.Profiling;
using UnityEngine;
using Canvas = UnityEngine.Canvas;
using Path = System.IO.Path;

namespace Milestro.Tests
{
    public sealed class RenderAtlasBenchmarkRunner : MonoBehaviour
    {
        private const int SampleFrames = 120;
        private readonly List<Result> results = new List<Result>();
        private readonly FrameTiming[] timings = new FrameTiming[1];
        private int errorCount;

        private void Awake()
        {
            Application.logMessageReceived += OnLog;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Application.runInBackground = true;
        }

        private void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
            {
                ++errorCount;
            }
        }

        private void LateUpdate()
        {
            Debug.developerConsoleVisible = false;
        }

        private IEnumerator Start()
        {
            var cameraObject = new GameObject("Benchmark Camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            camera.backgroundColor = Color.black;
            camera.clearFlags = CameraClearFlags.SolidColor;
            using var drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            using var batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            using var setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            using var mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread");
            using var renderThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Render Thread");
            using var textBlockUpdate = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.Update");
            using var textBlockRebuild = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.Rebuild");
            using var textBlockApply = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.ApplyOutput");
            using var textBlockRaster = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.RasterMeasure");
            using var textBlockSettings = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.Settings");
            using var textBlockViewport = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.Viewport");
            using var textBlockTargetRebuild = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.TargetRebuild");
            using var textBlockSize = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.Size");
            using var textBlockBuildParagraphs = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.BuildParagraphs");
            using var textBlockResizeParagraphs = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.ResizeParagraphs");
            using var textBlockBuildCommands = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.BuildCommands");
            using var textBlockSubmit = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.Submit");
            using var textBlockParseRichText = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.ParseRichText");
            using var textBlockConvertRichText = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.ConvertRichText");
            using var textBlockCreateNativeParagraphs = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.CreateNativeParagraphs");
            using var textBlockPlainText = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.PlainText");
            using var textBlockBlockMetadata = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.BlockMetadata");
            using var textBlockContentSnapshot = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.ContentSnapshot");
            using var textBlockRetireParagraphs = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.RetireParagraphs");
            using var textBlockCreateBaseStyles = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.CreateBaseStyles");
            using var textBlockNoWrapProbeLayout = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.NoWrapProbeLayout");
            using var textBlockNoWrapMeasure = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.NoWrapMeasure");
            using var textBlockNoWrapFinalLayout = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.NoWrapFinalLayout");
            using var textBlockNoWrapHeight = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Milestro.TextBlock.NoWrapHeight");
            var smoke = Array.IndexOf(Environment.GetCommandLineArgs(), "-atlas-smoke") >= 0;
            var updateOnly = Array.IndexOf(Environment.GetCommandLineArgs(), "-atlas-update-only") >= 0;
            TextBlockPipelineProfiler.Enabled =
                Array.IndexOf(Environment.GetCommandLineArgs(), "-atlas-profile") >= 0;
            foreach (var count in updateOnly ? new[] { 100 } : smoke ? new[] { 100 } : new[] { 100, 500, 1000 })
            {
                foreach (var atlas in new[] { false, true })
                {
                    MilestroConfiguration.Configuration.RenderSurface = new RenderSurfaceConfiguration
                    {
                        EnableAtlas = atlas,
                        AtlasPageSize = 1024
                    };
                    var root = new GameObject("Benchmark Canvas", typeof(Canvas));
                    root.SetActive(false);
                    var canvas = root.GetComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    var labels = new TextBlockRenderTextureProducer[count];
                    for (var index = 0; index < count; ++index)
                    {
                        var label = new GameObject("Label " + index, typeof(RectTransform));
                        label.transform.SetParent(root.transform, false);
                        var rect = label.GetComponent<RectTransform>();
                        rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
                        rect.pivot = new Vector2(0, 1);
                        rect.anchoredPosition = new Vector2(index % 32 * 40, -(index / 32) * 22);
                        rect.sizeDelta = new Vector2(38, 20);
                        var producer = label.AddComponent<TextBlockRenderTextureProducer>();
                        producer.textStyle.size = 12;
                        producer.paragraphStyle.singleLine = true;
                        producer.content = "T" + index;
                        labels[index] = producer;
                        label.AddComponent<TextBlock>();
                    }
                    root.SetActive(true);
                    for (var frame = 0; frame < 600 && !AllReady(labels); ++frame)
                    {
                        yield return null;
                    }
                    if (!AllReady(labels))
                    {
                        Debug.LogError("Atlas benchmark failed to produce all labels.");
                        Application.Quit(1);
                        yield break;
                    }
                    foreach (var updatePercent in updateOnly ? new[] { 0, 10, 100 } :
                                 smoke ? new[] { 0 } : new[] { 0, 10, 100 })
                    {
                        var result = new Result { labels = count, atlas = atlas, updatePercent = updatePercent };
                        var beforeErrors = errorCount;
                        var updates = count * updatePercent / 100;
                        ulong beforeSubmissions = 0;
                        long beforeAtlasSubmissions = 0;
                        for (var frame = 0; frame < SampleFrames + 30; ++frame)
                        {
                            for (var index = 0; index < updates; ++index)
                            {
                                labels[index].content = "T" + (frame + index);
                            }
                            if (frame == 30)
                            {
                                beforeSubmissions = UnitySkiaRenderTextureSurface.ReadNativeDiagnostics().AcceptedSubmissionCount;
                                beforeAtlasSubmissions = RenderTextureAtlas.SubmissionCount;
                            }
                            FrameTimingManager.CaptureFrameTimings();
                            yield return null;
                            if (frame < 30)
                            {
                                continue;
                            }
                            result.drawCalls += drawCalls.LastValue;
                            result.batches += batches.LastValue;
                            result.setPass += setPass.LastValue;
                            result.mainThreadMs += mainThread.LastValue / 1000000d;
                            result.renderThreadMs += renderThread.LastValue / 1000000d;
                            result.textBlockUpdateMs += textBlockUpdate.LastValue / 1000000d;
                            result.textBlockRebuildMs += textBlockRebuild.LastValue / 1000000d;
                            result.textBlockApplyMs += textBlockApply.LastValue / 1000000d;
                            result.textBlockRasterMs += textBlockRaster.LastValue / 1000000d;
                            result.textBlockSettingsMs += textBlockSettings.LastValue / 1000000d;
                            result.textBlockViewportMs += textBlockViewport.LastValue / 1000000d;
                            result.textBlockTargetRebuildMs += textBlockTargetRebuild.LastValue / 1000000d;
                            result.textBlockSizeMs += textBlockSize.LastValue / 1000000d;
                            result.textBlockBuildParagraphsMs += textBlockBuildParagraphs.LastValue / 1000000d;
                            result.textBlockResizeParagraphsMs += textBlockResizeParagraphs.LastValue / 1000000d;
                            result.textBlockBuildCommandsMs += textBlockBuildCommands.LastValue / 1000000d;
                            result.textBlockSubmitMs += textBlockSubmit.LastValue / 1000000d;
                            result.textBlockParseRichTextMs += textBlockParseRichText.LastValue / 1000000d;
                            result.textBlockConvertRichTextMs += textBlockConvertRichText.LastValue / 1000000d;
                            result.textBlockCreateNativeParagraphsMs += textBlockCreateNativeParagraphs.LastValue / 1000000d;
                            result.textBlockPlainTextMs += textBlockPlainText.LastValue / 1000000d;
                            result.textBlockBlockMetadataMs += textBlockBlockMetadata.LastValue / 1000000d;
                            result.textBlockContentSnapshotMs += textBlockContentSnapshot.LastValue / 1000000d;
                            result.textBlockRetireParagraphsMs += textBlockRetireParagraphs.LastValue / 1000000d;
                            result.textBlockCreateBaseStylesMs += textBlockCreateBaseStyles.LastValue / 1000000d;
                            result.textBlockNoWrapProbeLayoutMs += textBlockNoWrapProbeLayout.LastValue / 1000000d;
                            result.textBlockNoWrapMeasureMs += textBlockNoWrapMeasure.LastValue / 1000000d;
                            result.textBlockNoWrapFinalLayoutMs += textBlockNoWrapFinalLayout.LastValue / 1000000d;
                            result.textBlockNoWrapHeightMs += textBlockNoWrapHeight.LastValue / 1000000d;
                            result.frameMs += Time.unscaledDeltaTime * 1000d;
                            if (FrameTimingManager.GetLatestTimings(1, timings) > 0 && timings[0].gpuFrameTime > 0)
                            {
                                result.gpuMs += timings[0].gpuFrameTime;
                                ++result.gpuSamples;
                            }
                        }
                        result.drawCalls /= SampleFrames;
                        result.batches /= SampleFrames;
                        result.setPass /= SampleFrames;
                        result.mainThreadMs /= SampleFrames;
                        result.renderThreadMs /= SampleFrames;
                        result.textBlockUpdateMs /= SampleFrames;
                        result.textBlockRebuildMs /= SampleFrames;
                        result.textBlockApplyMs /= SampleFrames;
                        result.textBlockRasterMs /= SampleFrames;
                        result.textBlockSettingsMs /= SampleFrames;
                        result.textBlockViewportMs /= SampleFrames;
                        result.textBlockTargetRebuildMs /= SampleFrames;
                        result.textBlockSizeMs /= SampleFrames;
                        result.textBlockBuildParagraphsMs /= SampleFrames;
                        result.textBlockResizeParagraphsMs /= SampleFrames;
                        result.textBlockBuildCommandsMs /= SampleFrames;
                        result.textBlockSubmitMs /= SampleFrames;
                        result.textBlockParseRichTextMs /= SampleFrames;
                        result.textBlockConvertRichTextMs /= SampleFrames;
                        result.textBlockCreateNativeParagraphsMs /= SampleFrames;
                        result.textBlockPlainTextMs /= SampleFrames;
                        result.textBlockBlockMetadataMs /= SampleFrames;
                        result.textBlockContentSnapshotMs /= SampleFrames;
                        result.textBlockRetireParagraphsMs /= SampleFrames;
                        result.textBlockCreateBaseStylesMs /= SampleFrames;
                        result.textBlockNoWrapProbeLayoutMs /= SampleFrames;
                        result.textBlockNoWrapMeasureMs /= SampleFrames;
                        result.textBlockNoWrapFinalLayoutMs /= SampleFrames;
                        result.textBlockNoWrapHeightMs /= SampleFrames;
                        result.frameMs /= SampleFrames;
                        result.gpuMs /= Math.Max(1, result.gpuSamples);
                        result.nativeSubmissionsPerFrame =
                            (UnitySkiaRenderTextureSurface.ReadNativeDiagnostics().AcceptedSubmissionCount - beforeSubmissions) / (double)SampleFrames;
                        result.atlasSubmissionsPerFrame = (RenderTextureAtlas.SubmissionCount - beforeAtlasSubmissions) / (double)SampleFrames;
                        result.committedTextureBytes = UnitySkiaRenderTextureSurface.BudgetLedger.Snapshot().CommittedBytes;
                        result.atlasPages = RenderTextureAtlas.PageCount;
                        var textures = new HashSet<Texture>();
                        foreach (var label in labels)
                        {
                            textures.Add(label.OutputTexture);
                        }
                        result.outputTextures = textures.Count;
                        result.errors = errorCount - beforeErrors;
                        results.Add(result);
                        Debug.Log("ATLAS_BENCHMARK " + JsonUtility.ToJson(result));
                    }
                    Destroy(root);
                    for (var frame = 0; frame < 10; ++frame)
                    {
                        yield return null;
                    }
                }
            }
            var report = new Report
            {
                unityVersion = Application.unityVersion,
                graphicsDevice = SystemInfo.graphicsDeviceName,
                graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
                drawCallRecorderValid = drawCalls.Valid,
                mainThreadRecorderValid = mainThread.Valid,
                renderThreadRecorderValid = renderThread.Valid,
                failed = !drawCalls.Valid || results.Exists(result => result.drawCalls <= 0) ||
                         results.Exists(result => result.atlas && result.errors > 0),
                totalErrors = errorCount,
                results = results.ToArray()
            };
            TextBlockPipelineProfiler.Enabled = false;
            var output = Environment.GetEnvironmentVariable("MILESTRO_ATLAS_REPORT");
            if (string.IsNullOrEmpty(output))
            {
                output = Path.Combine(Application.persistentDataPath, "atlas-benchmark.json");
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
            File.WriteAllText(output, JsonUtility.ToJson(report, true));
            Application.Quit(report.failed ? 1 : 0);
        }

        private static bool AllReady(TextBlockRenderTextureProducer[] labels)
        {
            foreach (var label in labels)
            {
                if (!label.HasOutput)
                {
                    return false;
                }
            }
            return true;
        }

        [Serializable]
        private sealed class Report
        {
            public string unityVersion;
            public string graphicsDevice;
            public string graphicsApi;
            public bool drawCallRecorderValid;
            public bool mainThreadRecorderValid;
            public bool renderThreadRecorderValid;
            public bool failed;
            public int totalErrors;
            public Result[] results;
        }

        [Serializable]
        private sealed class Result
        {
            public int labels;
            public bool atlas;
            public int updatePercent;
            public int outputTextures;
            public int atlasPages;
            public int errors;
            public double drawCalls;
            public double batches;
            public double setPass;
            public double mainThreadMs;
            public double renderThreadMs;
            public double textBlockUpdateMs;
            public double textBlockRebuildMs;
            public double textBlockApplyMs;
            public double textBlockRasterMs;
            public double textBlockSettingsMs;
            public double textBlockViewportMs;
            public double textBlockTargetRebuildMs;
            public double textBlockSizeMs;
            public double textBlockBuildParagraphsMs;
            public double textBlockResizeParagraphsMs;
            public double textBlockBuildCommandsMs;
            public double textBlockSubmitMs;
            public double textBlockParseRichTextMs;
            public double textBlockConvertRichTextMs;
            public double textBlockCreateNativeParagraphsMs;
            public double textBlockPlainTextMs;
            public double textBlockBlockMetadataMs;
            public double textBlockContentSnapshotMs;
            public double textBlockRetireParagraphsMs;
            public double textBlockCreateBaseStylesMs;
            public double textBlockNoWrapProbeLayoutMs;
            public double textBlockNoWrapMeasureMs;
            public double textBlockNoWrapFinalLayoutMs;
            public double textBlockNoWrapHeightMs;
            public double frameMs;
            public double gpuMs;
            public int gpuSamples;
            public double nativeSubmissionsPerFrame;
            public double atlasSubmissionsPerFrame;
            public long committedTextureBytes;
        }
    }
}

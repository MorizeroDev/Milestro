using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using Milestro.Binding;
using Milestro.Util;
using UnityEngine;
using Paragraph = Milestro.Skia.TextLayout.Paragraph;
using SkFont = Milestro.Skia.Font;

namespace Milestro.Skia
{
    public sealed class UnitySkiaRenderCommandList
    {
        internal enum CommandKind
        {
            Paragraph = 1,
            Image = 2,
            EditableTextSnapshot = 3,
            TextLine = 4,
            BeginRegion = 5,
            EndRegion = 6,
            Picture = 7
        }

        internal enum ResourceOwnership
        {
            None = 0,
            Paragraph = 1,
            EditableTextSnapshot = 2,
            Picture = 3
        }

        internal struct Command
        {
            public CommandKind Kind;
            public IntPtr Resource;
            public float X;
            public float Y;
            public float Width;
            public float Height;
            public float ClipX;
            public float ClipY;
            public float ClipWidth;
            public float ClipHeight;
            public float VisualOffsetX;
            public float VisualOffsetY;
            public object? KeepAlive;
            public bool SnapshotEditableText;
            public ResourceOwnership Ownership;
            public bool SnapshotTextLine;
            public string Text;
            public Color32 Color;
            public float ContentScale;
            public float RevealedGraphemes;
            public float FadeGraphemes;
            public float FadeOffsetY;
            public float SettledGraphemes;
            public int RevealPauseCount;
            public UnitySkiaRenderTextureSurface.RevealPauseBuffer RevealPauses;
        }

        private const int MaxStackAllocRecordedCommands = 32;
        private readonly List<Command> commands = new List<Command>();

        internal IReadOnlyList<Command> Commands => commands;

        public int Count => commands.Count;

        public void DrawParagraph(Paragraph paragraph, Vector2 position)
        {
            if (paragraph == null)
            {
                return;
            }

            commands.Add(new Command
            {
                Kind = CommandKind.Paragraph,
                Resource = paragraph.NativePtr,
                X = position.x,
                Y = position.y,
                RevealedGraphemes = -1f,
                KeepAlive = paragraph
            });
        }

        public void DrawParagraph(Paragraph paragraph, Vector2 position, Rect clipRect)
        {
            DrawParagraph(paragraph, position, clipRect, 1f);
        }

        internal void DrawParagraph(Paragraph paragraph, Vector2 position, Rect clipRect, float contentScale)
        {
            if (paragraph == null)
            {
                return;
            }

            commands.Add(new Command
            {
                Kind = CommandKind.Paragraph,
                Resource = paragraph.NativePtr,
                X = position.x,
                Y = position.y,
                ClipX = clipRect.x,
                ClipY = clipRect.y,
                ClipWidth = clipRect.width,
                ClipHeight = clipRect.height,
                ContentScale = FloatUtil.IsFinite(contentScale) && contentScale > 0f ? contentScale : 1f,
                RevealedGraphemes = -1f,
                KeepAlive = paragraph
            });
        }

        internal void DrawParagraphRevealed(Paragraph paragraph,
            Vector2 position,
            Rect clipRect,
            float contentScale,
            float revealedGraphemes,
            float fadeGraphemes = 0f,
            float fadeOffsetY = 0f,
            float settledGraphemes = 0f,
            UnitySkiaRenderTextureSurface.RevealPauseBuffer revealPauses = default,
            int revealPauseCount = 0)
        {
            if (paragraph == null)
            {
                return;
            }

            commands.Add(new Command
            {
                Kind = CommandKind.Paragraph,
                Resource = paragraph.NativePtr,
                X = position.x,
                Y = position.y,
                ClipX = clipRect.x,
                ClipY = clipRect.y,
                ClipWidth = clipRect.width,
                ClipHeight = clipRect.height,
                ContentScale = FloatUtil.IsFinite(contentScale) && contentScale > 0f ? contentScale : 1f,
                RevealedGraphemes = FloatUtil.IsFinite(revealedGraphemes) ? revealedGraphemes : -1f,
                FadeGraphemes = FloatUtil.IsFinite(fadeGraphemes) && fadeGraphemes > 0f ? fadeGraphemes : 0f,
                FadeOffsetY = FloatUtil.IsFinite(fadeOffsetY) ? fadeOffsetY : 0f,
                SettledGraphemes = FloatUtil.IsFinite(settledGraphemes) ? settledGraphemes : 0f,
                RevealPauseCount = Mathf.Clamp(revealPauseCount, 0, UnitySkiaRenderTextureSurface.RevealPauseBuffer.MaxCount),
                RevealPauses = revealPauses,
                KeepAlive = paragraph
            });
        }

        public void DrawImage(MilestroImage image, Rect rect)
        {
            if (image == null)
            {
                return;
            }

            commands.Add(new Command
            {
                Kind = CommandKind.Image,
                Resource = image.NativePtr,
                X = rect.x,
                Y = rect.y,
                Width = rect.width,
                Height = rect.height,
                KeepAlive = image
            });
        }

        public void DrawImage(MilestroImage image, Vector2 position)
        {
            if (image == null)
            {
                return;
            }

            commands.Add(new Command
            {
                Kind = CommandKind.Image,
                Resource = image.NativePtr,
                X = position.x,
                Y = position.y,
                KeepAlive = image
            });
        }

        public void DrawEditableText(TextLayout.EditableText editableText, Rect viewport, Vector2 visualOffset)
        {
            if (editableText == null)
            {
                return;
            }

            commands.Add(new Command
            {
                Kind = CommandKind.EditableTextSnapshot,
                X = viewport.x,
                Y = viewport.y,
                Width = viewport.width,
                Height = viewport.height,
                VisualOffsetX = visualOffset.x,
                VisualOffsetY = visualOffset.y,
                KeepAlive = editableText,
                SnapshotEditableText = true
            });
        }

        public void DrawEditableText(TextLayout.EditableText editableText, Rect viewport)
        {
            DrawEditableText(editableText, viewport, Vector2.zero);
        }

        public void DrawString(string text, SkFont font, Vector2 baselinePosition, Color32 color)
        {
            if (font == null)
            {
                return;
            }

            commands.Add(new Command
            {
                Kind = CommandKind.TextLine,
                Resource = font.NativePtr,
                X = baselinePosition.x,
                Y = baselinePosition.y,
                KeepAlive = font,
                SnapshotTextLine = true,
                Text = text ?? "",
                Color = color
            });
        }

        public void Clear()
        {
            commands.Clear();
        }

        internal CapturedCommands Capture()
        {
            var captured = new CapturedCommands();
            try
            {
                CaptureInto(captured);
                return captured;
            }
            catch
            {
                captured.Dispose();
                throw;
            }
        }

        internal void CaptureInto(CapturedCommands captured)
        {
            for (var i = 0; i < commands.Count;)
            {
                if (commands[i].Kind == CommandKind.Paragraph)
                {
                    var end = FindParagraphRunEnd(commands, i);
                    var picturePtr = RecordParagraphRangeAsPicture(commands, i, end);
                    i = end;
                    if (picturePtr != IntPtr.Zero)
                    {
                        var ownedPicture = new RetainedPictureSnapshot(picturePtr);
                        AddOwnedResource(captured, ownedPicture);
                        captured.Commands.Add(new Command
                        {
                            Kind = CommandKind.Picture,
                            Resource = picturePtr,
                            ContentScale = 1f,
                            RevealedGraphemes = -1f,
                            KeepAlive = ownedPicture
                        });
                    }
                    continue;
                }

                var command = commands[i];
                ++i;
                if (command.Kind == CommandKind.Picture && command.Resource != IntPtr.Zero)
                {
                    ExitCodeUtil.ThrowIfFailed(BindingC.SkiaPictureDrawSnapshotRetain(command.Resource));
                    var retainedPicture = new RetainedPictureSnapshot(command.Resource);
                    AddOwnedResource(captured, retainedPicture);
                    command.Ownership = ResourceOwnership.None;
                    command.KeepAlive = retainedPicture;
                }
                else if (command.SnapshotEditableText)
                {
                    if (command.KeepAlive is not TextLayout.EditableText editableText)
                    {
                        throw new InvalidOperationException("Milestro EditableText draw command is missing its editor model.");
                    }
                    var snapshot = editableText.CreateDrawSnapshot();
                    AddOwnedResource(captured, snapshot);
                    command.Resource = snapshot.NativePtr;
                    command.KeepAlive = snapshot;
                }
                else if (command.SnapshotTextLine)
                {
                    if (command.KeepAlive is not SkFont font)
                    {
                        throw new InvalidOperationException("Milestro text line draw command is missing its font.");
                    }
                    var snapshot = new TextDrawSnapshot(font, command.Text, command.Color);
                    AddOwnedResource(captured, snapshot);
                    command.Resource = snapshot.NativePtr;
                    command.KeepAlive = snapshot;
                }
                else if (command.Kind == CommandKind.Image && command.KeepAlive is MilestroImage image)
                {
                    command.Resource = image.NativePtr;
                }
                command.SnapshotEditableText = false;
                command.SnapshotTextLine = false;
                captured.Commands.Add(command);
            }
        }

        internal static int FindParagraphRunEnd(IReadOnlyList<Command> sourceCommands, int startIndex)
        {
            var end = startIndex + 1;
            while (end < sourceCommands.Count && sourceCommands[end].Kind == CommandKind.Paragraph)
            {
                ++end;
            }

            return end;
        }

        private static IntPtr ResolveParagraphNativePtr(in Command command)
        {
            return command.KeepAlive is Paragraph paragraph ? paragraph.NativePtr : command.Resource;
        }

        internal static bool HasNonEmptyParagraphInRange(IReadOnlyList<Command> sourceCommands,
            int startIndex,
            int endExclusive)
        {
            for (var i = startIndex; i < endExclusive; ++i)
            {
                if (ResolveParagraphNativePtr(sourceCommands[i]) != IntPtr.Zero)
                {
                    return true;
                }
            }

            return false;
        }

        internal static unsafe IntPtr RecordParagraphRangeAsPicture(IReadOnlyList<Command> sourceCommands,
            int startIndex,
            int endExclusive)
        {
            var validCount = 0;
            for (var i = startIndex; i < endExclusive; ++i)
            {
                if (ResolveParagraphNativePtr(sourceCommands[i]) != IntPtr.Zero)
                {
                    ++validCount;
                }
            }

            if (validCount == 0)
            {
                return IntPtr.Zero;
            }

            IntPtr picturePtr;
            if (validCount <= MaxStackAllocRecordedCommands)
            {
                var buffer = stackalloc UnitySkiaRenderTextureSurface.DrawCommandPayload[validCount];
                FillParagraphPayloads(sourceCommands, startIndex, endExclusive, buffer);
                ExitCodeUtil.ThrowIfFailed(BindingC.UnityRenderRecordDrawCommands(out picturePtr,
                    (IntPtr)buffer,
                    validCount));
            }
            else
            {
                var buffer = new UnitySkiaRenderTextureSurface.DrawCommandPayload[validCount];
                fixed (UnitySkiaRenderTextureSurface.DrawCommandPayload* pinned = buffer)
                {
                    FillParagraphPayloads(sourceCommands, startIndex, endExclusive, pinned);
                    ExitCodeUtil.ThrowIfFailed(BindingC.UnityRenderRecordDrawCommands(out picturePtr,
                        (IntPtr)pinned,
                        validCount));
                }
            }

            for (var i = startIndex; i < endExclusive; ++i)
            {
                var keepAlive = sourceCommands[i].KeepAlive;
                if (keepAlive != null)
                {
                    GC.KeepAlive(keepAlive);
                }
            }

            return picturePtr;
        }

        private static unsafe void FillParagraphPayloads(IReadOnlyList<Command> sourceCommands,
            int startIndex,
            int endExclusive,
            UnitySkiaRenderTextureSurface.DrawCommandPayload* destination)
        {
            var writeIndex = 0;
            for (var i = startIndex; i < endExclusive; ++i)
            {
                var command = sourceCommands[i];
                var resource = ResolveParagraphNativePtr(command);
                if (resource == IntPtr.Zero)
                {
                    continue;
                }

                destination[writeIndex++] = new UnitySkiaRenderTextureSurface.DrawCommandPayload
                {
                    Kind = (int)CommandKind.Paragraph,
                    Resource = resource,
                    X = command.X,
                    Y = command.Y,
                    Width = command.Width,
                    Height = command.Height,
                    ClipX = command.ClipX,
                    ClipY = command.ClipY,
                    ClipWidth = command.ClipWidth,
                    ClipHeight = command.ClipHeight,
                    VisualOffsetX = command.VisualOffsetX,
                    VisualOffsetY = command.VisualOffsetY,
                    ResourceOwnership = (int)ResourceOwnership.None,
                    ContentScale = FloatUtil.IsFinite(command.ContentScale) && command.ContentScale > 0f
                        ? command.ContentScale
                        : 1f,
                    RevealedGraphemes = FloatUtil.IsFinite(command.RevealedGraphemes)
                        ? command.RevealedGraphemes
                        : -1f,
                    FadeGraphemes = FloatUtil.IsFinite(command.FadeGraphemes) && command.FadeGraphemes > 0f
                        ? command.FadeGraphemes
                        : 0f,
                    FadeOffsetY = FloatUtil.IsFinite(command.FadeOffsetY) ? command.FadeOffsetY : 0f,
                    SettledGraphemes = FloatUtil.IsFinite(command.SettledGraphemes) ? command.SettledGraphemes : 0f,
                    RevealPauseCount = Mathf.Clamp(command.RevealPauseCount, 0, UnitySkiaRenderTextureSurface.RevealPauseBuffer.MaxCount),
                    RevealPauses = command.RevealPauses
                };
            }
        }

        private sealed class RetainedPictureSnapshot : IDisposable
        {
            private IntPtr ptr;

            internal RetainedPictureSnapshot(IntPtr ptr)
            {
                this.ptr = ptr;
            }

            public void Dispose()
            {
                var current = ptr;
                if (current == IntPtr.Zero)
                {
                    return;
                }

                ptr = IntPtr.Zero;
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaPictureDrawSnapshotDestroy(ref current));
            }
        }

        private static void AddOwnedResource(CapturedCommands captured, IDisposable resource)
        {
            try
            {
                captured.OwnedResources.Add(resource);
            }
            catch
            {
                resource.Dispose();
                throw;
            }
        }

        internal void AppendRegion(CapturedCommands captured, RectInt allocation, RectInt content, float scale)
        {
            commands.Add(new Command
            {
                Kind = CommandKind.BeginRegion,
                X = allocation.x,
                Y = allocation.y,
                Width = allocation.width,
                Height = allocation.height,
                ClipX = content.x,
                ClipY = content.y,
                ClipWidth = content.width,
                ClipHeight = content.height,
                VisualOffsetX = scale
            });
            commands.AddRange(captured.Commands);
            commands.Add(new Command { Kind = CommandKind.EndRegion });
        }

        internal sealed class CapturedCommands : IDisposable
        {
            internal readonly List<Command> Commands = new List<Command>();
            internal readonly List<IDisposable> OwnedResources = new List<IDisposable>();

            public void Dispose()
            {
                Exception? firstException = null;
                foreach (var resource in OwnedResources)
                {
                    try
                    {
                        resource?.Dispose();
                    }
                    catch (Exception exception)
                    {
                        firstException ??= exception;
                    }
                }

                OwnedResources.Clear();
                Commands.Clear();
                if (firstException != null)
                {
                    ExceptionDispatchInfo.Capture(firstException).Throw();
                }
            }
        }
    }
}

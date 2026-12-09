using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using Milestro.Components.Internal;
using Milestro.Configuration;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif
using SubmissionStatus = Milestro.Skia.UnitySkiaRenderTextureSurface.RenderSubmissionStatus;

namespace Milestro.Skia
{
    internal static class RenderTextureAtlas
    {
        private static readonly List<Page> Pages = new List<Page>();
        private static readonly List<Page> FlushPages = new List<Page>();
        private static readonly List<Page> HealthPages = new List<Page>();
        private static bool registered;
        private static bool flushing;
        private static bool checkingHealth;
        internal static long SubmissionCount { get; private set; }
        internal static int PageCount => Pages.Count;

        internal static bool TryAllocate(RenderSurfaceCandidate candidate,
            ColorSpace colorSpace,
            RenderSurfaceConfiguration configuration,
            ulong epoch,
            out Lease? lease)
        {
            lease = null;
            var size = configuration.AtlasPageSize;
            if (!configuration.EnableAtlas || size < 4 || size > SystemInfo.maxTextureSize ||
                size > configuration.ConservativeMaxTextureEdge ||
                (long)size * size > configuration.MaxPixelsPerSurface ||
                (long)size * size * 4 > configuration.MaxBytesPerSurface ||
                candidate.RasterWidth > size - RenderAtlasAllocator.Padding * 2 ||
                candidate.RasterHeight > size - RenderAtlasAllocator.Padding * 2)
            {
                return false;
            }
            CheckPagesHealth();
            var fingerprint = RenderSurfaceConfigurationFingerprint.Compute(configuration);
            foreach (var page in Pages)
            {
                if (page.Matches(colorSpace, epoch, fingerprint) && page.TryAllocate(candidate, out lease))
                {
                    return true;
                }
            }
            var pixels = (long)size * size;
            var pageCandidate = new RenderSurfaceCandidate(size, size, size, size, 1f, pixels, pixels * 4);
            if (!UnityAutoRenderTextureSurface.TryCreate(pageCandidate, colorSpace, configuration,
                    out var surface, out _))
            {
                return false;
            }
            var created = new Page(surface!, size, fingerprint);
            Pages.Add(created);
            EnsureRegistered();
            return created.TryAllocate(candidate, out lease);
        }

        internal static void CheckHealth()
        {
            CheckPagesHealth();
            ManagedRenderTextureSurface.CheckActiveStandaloneSurfacesHealth();
        }

        private static void CheckPagesHealth()
        {
            if (checkingHealth || Pages.Count == 0)
            {
                return;
            }

            checkingHealth = true;
            HealthPages.AddRange(Pages);
            try
            {
                for (var i = 0; i < HealthPages.Count; ++i)
                {
                    var page = HealthPages[i];
                    if (!page.Disposed && !page.HasLiveTexture)
                    {
                        page.InvalidateForLostTexture();
                    }
                }
            }
            finally
            {
                HealthPages.Clear();
                checkingHealth = false;
            }
        }

        internal static void Flush()
        {
            CheckHealth();
            if (flushing || Pages.Count == 0)
            {
                return;
            }
            flushing = true;
            FlushPages.AddRange(Pages);
            try
            {
                foreach (var page in FlushPages)
                {
                    page.Flush();
                }
            }
            finally
            {
                FlushPages.Clear();
                flushing = false;
            }
        }

        internal static void EnsureRegistered()
        {
            if (registered)
            {
                return;
            }
            registered = true;
            UnityEngine.Canvas.preWillRenderCanvases += PreWillRenderCanvases;
            UnityEngine.Canvas.willRenderCanvases += Flush;
            Camera.onPreCull += BeforeCamera;
            UnityEngine.Rendering.RenderPipelineManager.beginContextRendering += BeforeRenderPipeline;
#if UNITY_EDITOR
            EditorApplication.update += EditorUpdate;
            AssemblyReloadEvents.beforeAssemblyReload += Shutdown;
#endif
            Application.quitting += Shutdown;
        }

        private static void PreWillRenderCanvases() => CheckHealth();

        private static void BeforeCamera(Camera camera) => Flush();

        private static void BeforeRenderPipeline(UnityEngine.Rendering.ScriptableRenderContext context,
            List<Camera> cameras) => Flush();

#if UNITY_EDITOR
        private static void EditorUpdate()
        {
            if (!Application.isPlaying)
            {
                Flush();
            }
        }
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetForSubsystemRegistration()
        {
            Shutdown();
            FlushPages.Clear();
            HealthPages.Clear();
            flushing = false;
            checkingHealth = false;
            SubmissionCount = 0;
        }

        private static void Shutdown()
        {
            UnityEngine.Canvas.preWillRenderCanvases -= PreWillRenderCanvases;
            UnityEngine.Canvas.willRenderCanvases -= Flush;
            Camera.onPreCull -= BeforeCamera;
            UnityEngine.Rendering.RenderPipelineManager.beginContextRendering -= BeforeRenderPipeline;
#if UNITY_EDITOR
            EditorApplication.update -= EditorUpdate;
            AssemblyReloadEvents.beforeAssemblyReload -= Shutdown;
#endif
            Application.quitting -= Shutdown;
            registered = false;
            foreach (var page in Pages.ToArray())
            {
                page.Shutdown();
            }
        }

        internal sealed class Lease : IDisposable
        {
            private readonly struct DeferredResource
            {
                internal DeferredResource(long waitForSequence, IDisposable resource)
                {
                    WaitForSequence = waitForSequence;
                    Resource = resource;
                }

                internal long WaitForSequence { get; }
                internal IDisposable Resource { get; }
            }

            private readonly Page page;
            private readonly List<DeferredResource> deferredResources = new List<DeferredResource>();
            private Page.Update? pendingUpdate;
            private int inFlightCount;
            private long enqueuedSequence;
            private long completedSequence;
            private bool disposed;

            internal bool Pending => pendingUpdate != null || inFlightCount > 0;
            internal bool HasPendingUpdate => pendingUpdate != null;
            internal int InFlightCount => inFlightCount;
            internal bool IsDisposed => disposed;
            internal RectInt Allocation { get; }
            internal RectInt Content { get; }
            internal float Scale { get; }
            internal Texture? Texture => page.Surface.Texture;
            internal ColorSpace ColorSpace => page.Surface.ColorSpace;
            internal UnitySkiaGraphicsBackend Backend => page.Surface.Backend;
            internal ulong Epoch => page.Epoch;
            internal bool IsLive => !disposed && !page.Disposed && page.HasLiveTexture;
            internal event Action<SubmissionStatus>? Completed;
            internal event Action? SurfaceLost;
            internal event Action? PageClearReset;

            internal Rect DisplayUvRect => new Rect(
                (float)Content.x / page.Size,
                (float)Content.yMax / page.Size,
                (float)Content.width / page.Size,
                -(float)Content.height / page.Size);

            internal Lease(Page page, RectInt allocation, RenderSurfaceCandidate candidate)
            {
                this.page = page;
                Allocation = allocation;
                Content = new RectInt(allocation.x + RenderAtlasAllocator.Padding,
                    allocation.y + RenderAtlasAllocator.Padding, candidate.RasterWidth, candidate.RasterHeight);
                Scale = candidate.EffectiveScale;
            }

            internal bool Matches(RenderSurfaceCandidate candidate, ColorSpace colorSpace,
                ulong epoch, RenderSurfaceConfiguration configuration)
            {
                return IsLive && Content.width == candidate.RasterWidth && Content.height == candidate.RasterHeight &&
                       Scale == candidate.EffectiveScale &&
                       page.Matches(colorSpace, epoch, RenderSurfaceConfigurationFingerprint.Compute(configuration));
            }

            internal bool TrySubmit(UnitySkiaRenderCommandList commands)
            {
                return TrySubmit(commands, out _);
            }

            internal bool TrySubmit(UnitySkiaRenderCommandList commands, out bool replacedPending)
            {
                replacedPending = false;
                if (!TryBeginSubmit())
                {
                    return false;
                }
                var captured = page.RentCaptured();
                try
                {
                    commands.CaptureInto(captured);
                    EnqueueOrReplacePending(captured, out replacedPending);
                    return true;
                }
                catch
                {
                    page.DisposeCapturedAfterFailedSubmission(captured);
                    throw;
                }
            }

            internal bool TrySubmitTextLabel(ReusableTextDrawSnapshot snapshot, Vector2 baseline)
            {
                return TrySubmitTextLabel(snapshot, baseline, out _);
            }

            internal bool TrySubmitTextLabel(ReusableTextDrawSnapshot snapshot,
                Vector2 baseline,
                out bool replacedPending)
            {
                replacedPending = false;
                if (!TryBeginSubmit())
                {
                    return false;
                }
                var captured = page.RentCaptured();
                try
                {
                    captured.Commands.Add(new UnitySkiaRenderCommandList.Command
                    {
                        Kind = UnitySkiaRenderCommandList.CommandKind.TextLine,
                        Resource = snapshot.NativePtr,
                        X = baseline.x,
                        Y = baseline.y,
                        KeepAlive = snapshot
                    });
                    EnqueueOrReplacePending(captured, out replacedPending);
                    return true;
                }
                catch
                {
                    page.DisposeCapturedAfterFailedSubmission(captured);
                    throw;
                }
            }

            internal bool TrySubmitEmpty()
            {
                return TrySubmitEmpty(out _);
            }

            internal bool TrySubmitEmpty(out bool replacedPending)
            {
                replacedPending = false;
                if (!TryBeginSubmit())
                {
                    return false;
                }
                var captured = page.RentCaptured();
                try
                {
                    EnqueueOrReplacePending(captured, out replacedPending);
                    return true;
                }
                catch
                {
                    page.DisposeCapturedAfterFailedSubmission(captured);
                    throw;
                }
            }

            internal bool TryBeginSubmit()
            {
                if (inFlightCount > 0)
                {
                    UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();
                }
                return IsLive && Epoch == UnityAutoRenderTextureSurface.ReadCurrentDeviceEpoch();
            }

            internal void DisposeResourceAfterPendingDraws(IDisposable resource)
            {
                if (resource == null)
                {
                    return;
                }

                if (Pending)
                {
                    deferredResources.Add(new DeferredResource(enqueuedSequence, resource));
                }
                else
                {
                    page.Surface.DisposeResourceAfterPendingDraws(resource);
                }
            }

            internal void OnFlushedToBatch()
            {
                pendingUpdate = null;
                ++inFlightCount;
            }

            internal void OnPendingAborted(long sequence, SubmissionStatus status, bool notifyCompleted)
            {
                pendingUpdate = null;
                CompleteWave(sequence, status, notifyCompleted);
            }

            internal void OnInFlightCompleted(long sequence, SubmissionStatus status, bool notifyCompleted)
            {
                if (inFlightCount > 0)
                {
                    --inFlightCount;
                }
                CompleteWave(sequence, status, notifyCompleted);
            }

            internal void NotifySurfaceLost()
            {
                if (!disposed)
                {
                    SurfaceLost?.Invoke();
                }
            }

            internal void NotifyPageClearReset()
            {
                if (!disposed)
                {
                    PageClearReset?.Invoke();
                }
            }

            public void Dispose()
            {
                if (disposed)
                {
                    return;
                }
                disposed = true;
                if (!Pending)
                {
                    Exception? firstException = null;
                    DisposeEligibleDeferredResources(long.MaxValue, ref firstException);
                    page.Release(this);
                    if (firstException != null)
                    {
                        ExceptionDispatchInfo.Capture(firstException).Throw();
                    }
                }
            }

            private void EnqueueOrReplacePending(UnitySkiaRenderCommandList.CapturedCommands captured,
                out bool replacedPending)
            {
                if (pendingUpdate != null)
                {
                    var superseded = pendingUpdate.Commands;
                    pendingUpdate.Commands = captured;
                    replacedPending = true;
                    page.DisposeCapturedAfterFailedSubmission(superseded);
                    return;
                }

                var nextSequence = ++enqueuedSequence;
                pendingUpdate = page.EnqueueNewPending(this, captured, nextSequence);
                replacedPending = false;
            }

            private void CompleteWave(long sequence, SubmissionStatus status, bool notifyCompleted)
            {
                if (sequence > completedSequence)
                {
                    completedSequence = sequence;
                }

                Exception? firstException = null;
                var targetSequence = !Pending ? long.MaxValue : completedSequence;
                DisposeEligibleDeferredResources(targetSequence, ref firstException);

                try
                {
                    if (disposed)
                    {
                        if (!Pending)
                        {
                            page.Release(this);
                        }
                    }
                    else if (notifyCompleted)
                    {
                        Completed?.Invoke(status);
                    }
                }
                catch (Exception exception)
                {
                    firstException ??= exception;
                }

                if (firstException != null)
                {
                    ExceptionDispatchInfo.Capture(firstException).Throw();
                }
            }

            private void DisposeEligibleDeferredResources(long upToSequence, ref Exception? firstException)
            {
                if (deferredResources.Count == 0)
                {
                    return;
                }

                var writeIndex = 0;
                for (var i = 0; i < deferredResources.Count; ++i)
                {
                    var item = deferredResources[i];
                    if (item.WaitForSequence <= upToSequence)
                    {
                        try
                        {
                            item.Resource.Dispose();
                        }
                        catch (Exception exception)
                        {
                            firstException ??= exception;
                        }
                    }
                    else
                    {
                        deferredResources[writeIndex++] = item;
                    }
                }

                if (writeIndex < deferredResources.Count)
                {
                    deferredResources.RemoveRange(writeIndex, deferredResources.Count - writeIndex);
                }
            }
        }

        internal sealed class Page
        {
            private readonly RenderAtlasAllocator allocator;
            private readonly ulong fingerprint;
            private readonly List<Lease> activeLeases = new List<Lease>();
            private readonly List<Update> pending = new List<Update>();
            private readonly Queue<InFlightBatch> inFlightBatches = new Queue<InFlightBatch>();
            private readonly Stack<UnitySkiaRenderCommandList.CapturedCommands> capturedPool =
                new Stack<UnitySkiaRenderCommandList.CapturedCommands>();
            private readonly Stack<Update> updatePool = new Stack<Update>();
            private readonly Stack<InFlightBatch> batchPool = new Stack<InFlightBatch>();
            private readonly HashSet<Lease> clearFailureNotifiedLeases = new HashSet<Lease>();
            private int leases;
            private bool clearSubmitted;

            internal UnityAutoRenderTextureSurface Surface { get; }
            internal int Size { get; }
            internal ulong Epoch { get; }
            internal bool Disposed { get; private set; }
            internal bool HasLiveTexture => ManagedRenderTextureSurface.IsTextureLive(Surface.Texture);

            internal Page(UnityAutoRenderTextureSurface surface, int size, ulong fingerprint)
            {
                Surface = surface;
                Size = size;
                Epoch = surface.DeviceEpoch;
                this.fingerprint = fingerprint;
                allocator = new RenderAtlasAllocator(size);
                surface.RenderEventCompleted += Complete;
            }

            internal bool Matches(ColorSpace colorSpace, ulong epoch, ulong configurationFingerprint)
            {
                return !Disposed && HasLiveTexture && Surface.ColorSpace == colorSpace && Epoch == epoch &&
                       fingerprint == configurationFingerprint;
            }

            internal bool TryAllocate(RenderSurfaceCandidate candidate, out Lease? lease)
            {
                lease = null;
                if (!allocator.TryAllocate(candidate.RasterWidth, candidate.RasterHeight, out var allocation))
                {
                    return false;
                }
                ++leases;
                lease = new Lease(this, allocation, candidate);
                activeLeases.Add(lease);
                return true;
            }

            internal Update EnqueueNewPending(Lease lease,
                UnitySkiaRenderCommandList.CapturedCommands captured,
                long sequence)
            {
                var update = RentUpdate(lease, captured, sequence);
                try
                {
                    pending.Add(update);
                    return update;
                }
                catch
                {
                    ReturnUpdate(update);
                    throw;
                }
            }

            internal void DisposeCapturedAfterFailedSubmission(
                UnitySkiaRenderCommandList.CapturedCommands captured)
            {
                try
                {
                    captured.Dispose();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
                finally
                {
                    ReturnCaptured(captured);
                }
            }

            internal UnitySkiaRenderCommandList.CapturedCommands RentCaptured()
            {
                return capturedPool.Count > 0 ? capturedPool.Pop() : new UnitySkiaRenderCommandList.CapturedCommands();
            }

            internal void ReturnCaptured(UnitySkiaRenderCommandList.CapturedCommands captured)
            {
                capturedPool.Push(captured);
            }

            private Update RentUpdate(Lease lease,
                UnitySkiaRenderCommandList.CapturedCommands captured,
                long sequence)
            {
                if (updatePool.Count > 0)
                {
                    var rented = updatePool.Pop();
                    rented.Lease = lease;
                    rented.Commands = captured;
                    rented.Sequence = sequence;
                    return rented;
                }
                return new Update(lease, captured, sequence);
            }

            private void ReturnUpdate(Update update)
            {
                update.Lease = null!;
                update.Commands = null!;
                update.Sequence = 0;
                updatePool.Push(update);
            }

            private InFlightBatch RentBatch(bool wasClearBatch)
            {
                if (batchPool.Count > 0)
                {
                    var rented = batchPool.Pop();
                    rented.WasClearBatch = wasClearBatch;
                    return rented;
                }
                return new InFlightBatch(wasClearBatch);
            }

            private void ReturnBatch(InFlightBatch batch)
            {
                batch.Updates.Clear();
                batch.WasClearBatch = false;
                batchPool.Push(batch);
            }

            internal void Flush()
            {
                if (Disposed || pending.Count == 0)
                {
                    return;
                }
                if (!HasLiveTexture)
                {
                    InvalidateForLostTexture();
                    return;
                }

                using var measurement = TextPipelineDiagnostics.Measure(TextPipelineStage.TexturePageSubmission);
                var clearBeforeDraw = !clearSubmitted;
                var batch = RentBatch(clearBeforeDraw);
                batch.Updates.AddRange(pending);
                pending.Clear();
                var regionCount = batch.Updates.Count;
                for (var i = 0; i < batch.Updates.Count; ++i)
                {
                    var update = batch.Updates[i];
                    update.Lease.OnFlushedToBatch();
                    AdjustReusableSnapshotsInFlight(update.Commands, 1);
                }

                var commands = new UnitySkiaRenderCommandList();
                var submitted = false;
                try
                {
                    foreach (var update in batch.Updates)
                    {
                        commands.AppendRegion(update.Commands, update.Lease.Allocation,
                            update.Lease.Content, update.Lease.Scale);
                    }
                    if (Epoch != UnityAutoRenderTextureSurface.ReadCurrentDeviceEpoch() ||
                        !Surface.TrySubmit(commands, clearBeforeDraw))
                    {
                        FinishBatch(batch, SubmissionStatus.Failed, notifyCompleted: true);
                        return;
                    }

                    submitted = true;
                    if (clearBeforeDraw)
                    {
                        clearSubmitted = true;
                    }
                    inFlightBatches.Enqueue(batch);
                    ++SubmissionCount;
                    TextPipelineDiagnostics.Record(TextPipelineCounter.TexturePageSubmissions);
                    TextPipelineDiagnostics.Record(TextPipelineCounter.TextureRegionsSubmitted, regionCount);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                    if (!submitted)
                    {
                        FinishBatch(batch, SubmissionStatus.Failed, notifyCompleted: true);
                    }
                }
            }

            private void Complete(SubmissionStatus status)
            {
                if (inFlightBatches.Count == 0)
                {
                    return;
                }

                var batch = inFlightBatches.Dequeue();
                var clearBatchFailed = batch.WasClearBatch && status != SubmissionStatus.Drawn;
                if (clearBatchFailed)
                {
                    clearSubmitted = false;
                    clearFailureNotifiedLeases.Clear();
                    for (var i = 0; i < batch.Updates.Count; ++i)
                    {
                        clearFailureNotifiedLeases.Add(batch.Updates[i].Lease);
                    }

                    FinishBatch(batch, status, notifyCompleted: true);
                    var snapshot = activeLeases.ToArray();
                    for (var i = 0; i < snapshot.Length; ++i)
                    {
                        var otherLease = snapshot[i];
                        if (!otherLease.IsDisposed &&
                            !otherLease.HasPendingUpdate &&
                            !clearFailureNotifiedLeases.Contains(otherLease))
                        {
                            try
                            {
                                otherLease.NotifyPageClearReset();
                            }
                            catch (Exception exception)
                            {
                                Debug.LogException(exception);
                            }
                        }
                    }
                    clearFailureNotifiedLeases.Clear();
                    return;
                }

                FinishBatch(batch, status, notifyCompleted: true);
            }

            private void FinishBatch(InFlightBatch batch, SubmissionStatus status, bool notifyCompleted)
            {
                try
                {
                    FinishUpdates(batch.Updates, status, wasFlushed: true, notifyCompleted: notifyCompleted);
                }
                finally
                {
                    ReturnBatch(batch);
                }
            }

            private void FinishUpdates(List<Update> completed,
                SubmissionStatus status,
                bool wasFlushed,
                bool notifyCompleted)
            {
                for (var i = 0; i < completed.Count; ++i)
                {
                    var update = completed[i];
                    var lease = update.Lease;
                    var commands = update.Commands;
                    var sequence = update.Sequence;

                    ReturnUpdate(update);
                    if (wasFlushed)
                    {
                        AdjustReusableSnapshotsInFlight(commands, -1);
                    }
                    try
                    {
                        commands.Dispose();
                    }
                    catch (Exception exception)
                    {
                        Debug.LogException(exception);
                    }
                    finally
                    {
                        ReturnCaptured(commands);
                    }

                    try
                    {
                        if (wasFlushed)
                        {
                            lease.OnInFlightCompleted(sequence, status, notifyCompleted);
                        }
                        else
                        {
                            lease.OnPendingAborted(sequence, status, notifyCompleted);
                        }
                    }
                    catch (Exception exception)
                    {
                        Debug.LogException(exception);
                    }
                }
            }

            private static void AdjustReusableSnapshotsInFlight(
                UnitySkiaRenderCommandList.CapturedCommands captured,
                int delta)
            {
                var commandList = captured.Commands;
                for (var i = 0; i < commandList.Count; ++i)
                {
                    if (commandList[i].KeepAlive is ReusableTextDrawSnapshot reusable)
                    {
                        reusable.AtlasInFlightCount = Math.Max(0, reusable.AtlasInFlightCount + delta);
                    }
                }
            }

            internal void Release(Lease lease)
            {
                activeLeases.Remove(lease);
                allocator.Release(lease.Allocation);
                if (--leases == 0 && !Disposed)
                {
                    Disposed = true;
                    Pages.Remove(this);
                    Surface.RenderEventCompleted -= Complete;
                    Surface.Dispose();
                }
            }

            internal void InvalidateForLostTexture()
            {
                if (Disposed)
                {
                    return;
                }

                Disposed = true;
                Pages.Remove(this);
                Surface.RenderEventCompleted -= Complete;
                var leasesSnapshot = activeLeases.ToArray();
                if (pending.Count > 0)
                {
                    var pendingSnapshot = new List<Update>(pending);
                    pending.Clear();
                    FinishUpdates(pendingSnapshot, SubmissionStatus.Failed, wasFlushed: false, notifyCompleted: false);
                }
                DeferInFlightCompletion(notifyCompleted: false);
                Surface.Dispose();

                for (var i = 0; i < leasesSnapshot.Length; ++i)
                {
                    var lease = leasesSnapshot[i];
                    if (!lease.IsDisposed)
                    {
                        try
                        {
                            lease.NotifySurfaceLost();
                        }
                        catch (Exception exception)
                        {
                            Debug.LogException(exception);
                        }
                    }
                }
            }

            internal void Shutdown()
            {
                if (Disposed)
                {
                    return;
                }

                Disposed = true;
                Pages.Remove(this);
                Surface.RenderEventCompleted -= Complete;
                if (pending.Count > 0)
                {
                    var pendingSnapshot = new List<Update>(pending);
                    pending.Clear();
                    FinishUpdates(pendingSnapshot, SubmissionStatus.Failed, wasFlushed: false, notifyCompleted: true);
                }
                DeferInFlightCompletion(notifyCompleted: true);
                Surface.Dispose();
            }

            private void DeferInFlightCompletion(bool notifyCompleted)
            {
                if (inFlightBatches.Count == 0)
                {
                    return;
                }

                var retiringBatches = new List<InFlightBatch>(inFlightBatches.Count);
                while (inFlightBatches.Count > 0)
                {
                    retiringBatches.Add(inFlightBatches.Dequeue());
                }

                try
                {
                    Surface.DisposeResourceAfterPendingDraws(
                        new PendingBatchFailure(this, retiringBatches, notifyCompleted));
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                    for (var i = 0; i < retiringBatches.Count; ++i)
                    {
                        FinishBatch(retiringBatches[i], SubmissionStatus.Failed, notifyCompleted);
                    }
                }
            }

            private sealed class PendingBatchFailure : IDisposable
            {
                private readonly Page page;
                private readonly List<InFlightBatch> batches;
                private readonly bool notifyCompleted;
                private bool disposed;

                internal PendingBatchFailure(Page page, List<InFlightBatch> batches, bool notifyCompleted)
                {
                    this.page = page;
                    this.batches = batches;
                    this.notifyCompleted = notifyCompleted;
                }

                public void Dispose()
                {
                    if (disposed)
                    {
                        return;
                    }
                    disposed = true;
                    for (var i = 0; i < batches.Count; ++i)
                    {
                        page.FinishBatch(batches[i], SubmissionStatus.Failed, notifyCompleted);
                    }
                }
            }

            internal sealed class Update
            {
                internal Lease Lease;
                internal UnitySkiaRenderCommandList.CapturedCommands Commands;
                internal long Sequence;

                internal Update(Lease lease,
                    UnitySkiaRenderCommandList.CapturedCommands commands,
                    long sequence)
                {
                    Lease = lease;
                    Commands = commands;
                    Sequence = sequence;
                }
            }

            private sealed class InFlightBatch
            {
                internal readonly List<Update> Updates = new List<Update>();
                internal bool WasClearBatch;

                internal InFlightBatch(bool wasClearBatch)
                {
                    WasClearBatch = wasClearBatch;
                }
            }
        }
    }
}

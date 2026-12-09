using System;
using System.Collections.Generic;
using Milestro.Components.Internal;
using UnityEngine;
using UnityEngine.UI;

namespace Milestro.Components
{
    /// <summary>
    /// Optional lifecycle callback implemented by components on inline prefabs spawned by <see cref="TextBlockPrefabHost"/>.
    /// </summary>
    public interface ITextBlockInlinePrefab
    {
        void OnBindPlaceholder(TextBlock textBlock, TextBlockPlaceholderGeometry geometry);
        void OnReleasePlaceholder();
    }

    /// <summary>
    /// Maps a rich-text <c>&lt;placeholder key="..."/&gt;</c> key to a pooled UI prefab.
    /// </summary>
    [Serializable]
    public sealed class PrefabBindingEntry
    {
        public string key = "";
        public RectTransform? prefab;
        public bool scaleWithTextFit = true;
        [Min(0)] public int maxPoolSize = 16;

        public PrefabBindingEntry()
        {
        }

        public PrefabBindingEntry(string key,
            RectTransform? prefab,
            bool scaleWithTextFit = true,
            int maxPoolSize = 16)
        {
            this.key = key ?? "";
            this.prefab = prefab;
            this.scaleWithTextFit = scaleWithTextFit;
            this.maxPoolSize = Mathf.Max(0, maxPoolSize);
        }
    }

    /// <summary>
    /// Hosts, positions, clips, and pools interactive UI prefabs over <see cref="TextBlock"/> inline placeholders.
    /// </summary>
    [DefaultExecutionOrder(1100)]
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TextBlock))]
    [AddComponentMenu("Milestro/Text Block Prefab Host")]
    public sealed class TextBlockPrefabHost : MonoBehaviour
    {
        private const string ContainerObjectName = "Milestro Inline Prefabs";

        [SerializeField]
        private List<PrefabBindingEntry> m_prefabs = new List<PrefabBindingEntry>();

        [SerializeField]
        private bool m_clipToViewport = true;

        [NonSerialized] private TextBlock? textBlockCache;
        [NonSerialized] private TextBlockRenderTextureProducer? producerCache;
        [NonSerialized] private RectTransform? containerRect;
        [NonSerialized] private RectMask2D? containerMask;

        [NonSerialized]
        private readonly Dictionary<string, PrefabBindingEntry> runtimeEntries =
            new Dictionary<string, PrefabBindingEntry>(StringComparer.Ordinal);

        [NonSerialized]
        private readonly Dictionary<string, KeyPoolBucket> poolsByKey =
            new Dictionary<string, KeyPoolBucket>(StringComparer.Ordinal);

        [NonSerialized] private bool hasSyncedSnapshot;
        [NonSerialized] private long syncedContentVersion;
        [NonSerialized] private long syncedGeneration;
        [NonSerialized] private Vector2 syncedPaintPosition;
        [NonSerialized] private Rect syncedClipRect;
        [NonSerialized] private float syncedFitScale;
        [NonSerialized] private Vector2Int syncedVisibleOutputSize;
        [NonSerialized] private float syncedFlowStartY = float.NaN;
        [NonSerialized] private Rect syncedPixelAdjustedRect;
        [NonSerialized] private Vector2 syncedPivot;

        public List<PrefabBindingEntry> prefabs => m_prefabs ??= new List<PrefabBindingEntry>();

        public bool clipToViewport
        {
            get => m_clipToViewport;
            set
            {
                if (m_clipToViewport == value)
                {
                    return;
                }

                m_clipToViewport = value;
                InvalidateSyncState();
            }
        }

        public RectTransform? ContainerRectTransform => containerRect;

        public void RegisterPrefab(string key, RectTransform prefab)
        {
            RegisterPrefab(key, prefab, scaleWithTextFit: true, maxPoolSize: 16);
        }

        public void RegisterPrefab(string key,
            RectTransform prefab,
            bool scaleWithTextFit,
            int maxPoolSize = 16)
        {
            if (string.IsNullOrEmpty(key))
            {
                throw new ArgumentException("Placeholder key must not be null or empty.", nameof(key));
            }

            if (prefab == null)
            {
                throw new ArgumentNullException(nameof(prefab));
            }

            if (poolsByKey.TryGetValue(key, out var existingBucket) && existingBucket.SourcePrefab != prefab)
            {
                DestroyBucket(existingBucket);
                poolsByKey.Remove(key);
            }

            runtimeEntries[key] = new PrefabBindingEntry(key, prefab, scaleWithTextFit, Mathf.Max(0, maxPoolSize));
            InvalidateSyncState();
        }

        public bool UnregisterPrefab(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return false;
            }

            var removed = runtimeEntries.Remove(key);
            if (m_prefabs != null)
            {
                for (var index = m_prefabs.Count - 1; index >= 0; --index)
                {
                    var entry = m_prefabs[index];
                    if (entry != null && string.Equals(entry.key, key, StringComparison.Ordinal))
                    {
                        m_prefabs.RemoveAt(index);
                        removed = true;
                    }
                }
            }

            if (poolsByKey.TryGetValue(key, out var bucket))
            {
                DestroyBucket(bucket);
                poolsByKey.Remove(key);
                removed = true;
            }

            if (removed)
            {
                InvalidateSyncState();
            }

            return removed;
        }

        public bool TryGetActiveInstances(string key, List<RectTransform> results)
        {
            if (results == null)
            {
                throw new ArgumentNullException(nameof(results));
            }

            results.Clear();
            if (string.IsNullOrEmpty(key) || !poolsByKey.TryGetValue(key, out var bucket))
            {
                return false;
            }

            for (var index = 0; index < bucket.Active.Count; ++index)
            {
                var transformInstance = bucket.Active[index].Transform;
                if (transformInstance != null)
                {
                    results.Add(transformInstance);
                }
            }

            return results.Count > 0;
        }

        private void OnEnable()
        {
            InvalidateSyncState();
        }

        private void OnDisable()
        {
            ReleaseAllActiveToPools();
            InvalidateSyncState();
        }

        private void OnDestroy()
        {
            DestroyAllPools();
            if (containerRect != null)
            {
                DestroyUnityObject(containerRect.gameObject);
                containerRect = null;
                containerMask = null;
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (m_prefabs != null)
            {
                for (var index = 0; index < m_prefabs.Count; ++index)
                {
                    var entry = m_prefabs[index];
                    if (entry != null && entry.maxPoolSize < 0)
                    {
                        entry.maxPoolSize = 0;
                    }
                }
            }

            InvalidateSyncState();
        }
#endif

        private void LateUpdate()
        {
            RefreshBindings(force: false);
        }

        public void RefreshBindings(bool force = false)
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            var block = TextBlockComponent();
            if (block == null || !block.isActiveAndEnabled)
            {
                ReleaseAllActiveToPools();
                InvalidateSyncState();
                return;
            }

            if (!TryResolvePlaceholderSnapshot(block, out var snapshot, out var visibleOutputSize, out var flowStartY))
            {
                ReleaseAllActiveToPools();
                InvalidateSyncState();
                return;
            }

            var pixelAdjustedRect = block.GetPixelAdjustedRect();
            var blockPivot = block.rectTransform.pivot;
            if (!force &&
                hasSyncedSnapshot &&
                syncedContentVersion == snapshot.ContentVersion &&
                syncedGeneration == snapshot.Generation &&
                syncedPaintPosition == snapshot.PaintPosition &&
                syncedClipRect == snapshot.ClipRect &&
                Mathf.Approximately(syncedFitScale, snapshot.FitScale) &&
                syncedVisibleOutputSize == visibleOutputSize &&
                syncedFlowStartY.Equals(flowStartY) &&
                syncedPixelAdjustedRect == pixelAdjustedRect &&
                syncedPivot == blockPivot)
            {
                return;
            }

            SyncSnapshot(block, snapshot, visibleOutputSize, flowStartY, pixelAdjustedRect, blockPivot);

            hasSyncedSnapshot = true;
            syncedContentVersion = snapshot.ContentVersion;
            syncedGeneration = snapshot.Generation;
            syncedPaintPosition = snapshot.PaintPosition;
            syncedClipRect = snapshot.ClipRect;
            syncedFitScale = snapshot.FitScale;
            syncedVisibleOutputSize = visibleOutputSize;
            syncedFlowStartY = flowStartY;
            syncedPixelAdjustedRect = pixelAdjustedRect;
            syncedPivot = blockPivot;
        }

        private void SyncSnapshot(TextBlock block,
            TextBlockPlaceholderGeometrySnapshot snapshot,
            Vector2Int visibleOutputSize,
            float flowStartY,
            Rect pixelAdjustedRect,
            Vector2 blockPivot)
        {
            foreach (var pair in poolsByKey)
            {
                pair.Value.UsedThisPass = 0;
            }

            var placeholders = snapshot.Geometry;
            if (placeholders == null || placeholders.Count == 0)
            {
                ReleaseUnusedInstances();
                SyncContainerMask(block, pixelAdjustedRect, blockPivot, snapshot.ClipRect, visibleOutputSize, flowStartY);
                return;
            }

            var fitScale = snapshot.FitScale > 0f && float.IsFinite(snapshot.FitScale)
                ? snapshot.FitScale
                : 1f;

            RectTransform? container = null;
            TextBlockPlaceholderGeometryList.GetIterationWindow(placeholders, out var startIndex, out var endIndex);
            for (var index = startIndex; index < endIndex; ++index)
            {
                var geometry = placeholders[index];
                if (!geometry.Visible || string.IsNullOrEmpty(geometry.Key))
                {
                    continue;
                }

                if (!TryResolveEntry(geometry.Key, out var entry) || entry.prefab == null)
                {
                    continue;
                }

                var outputRect = OffsetRect(ScaleRect(geometry.Rect, fitScale), snapshot.PaintPosition);
                if (!TryIntersectRect(outputRect, snapshot.ClipRect, out _))
                {
                    continue;
                }

                if (container == null)
                {
                    container = EnsureContainer(block, blockPivot);
                }

                var tracked = AcquireInstance(geometry.Key, entry.prefab, container, block.gameObject.layer);
                var localBox = OutputRectToLocal(pixelAdjustedRect, outputRect, visibleOutputSize, flowStartY);
                var targetSize = entry.scaleWithTextFit
                    ? localBox.size
                    : new Vector2(localBox.width / fitScale, localBox.height / fitScale);
                var targetMin = localBox.center - 0.5f * targetSize;

                var instanceRect = tracked.Transform;
                var parentPivot = container.pivot;
                instanceRect.anchorMin = parentPivot;
                instanceRect.anchorMax = parentPivot;
                instanceRect.localRotation = Quaternion.identity;
                instanceRect.localScale = Vector3.one;
                instanceRect.sizeDelta = targetSize;
                var anchoredPos = targetMin + Vector2.Scale(instanceRect.pivot, targetSize);
                instanceRect.anchoredPosition3D = new Vector3(anchoredPos.x, anchoredPos.y, 0f);

                tracked.NotifyBind(block, geometry);
            }

            ReleaseUnusedInstances();
            SyncContainerMask(block, pixelAdjustedRect, blockPivot, snapshot.ClipRect, visibleOutputSize, flowStartY);
        }

        private TrackedInstance AcquireInstance(string key,
            RectTransform prefab,
            RectTransform container,
            int layer)
        {
            if (!poolsByKey.TryGetValue(key, out var bucket))
            {
                bucket = new KeyPoolBucket(key, prefab);
                poolsByKey.Add(key, bucket);
            }
            else if (bucket.SourcePrefab != prefab)
            {
                DestroyBucket(bucket);
                bucket.ResetPrefab(prefab);
            }

            while (bucket.UsedThisPass < bucket.Active.Count)
            {
                var active = bucket.Active[bucket.UsedThisPass];
                if (active.Transform == null)
                {
                    bucket.Active.RemoveAt(bucket.UsedThisPass);
                    continue;
                }

                bucket.UsedThisPass++;
                if (active.Transform.parent != container)
                {
                    active.Transform.SetParent(container, false);
                }

                active.Transform.gameObject.layer = layer;
                if (!active.Transform.gameObject.activeSelf)
                {
                    active.Transform.gameObject.SetActive(true);
                }

                return active;
            }

            while (bucket.InactivePool.Count > 0)
            {
                var pooled = bucket.InactivePool.Pop();
                if (pooled.Transform == null)
                {
                    continue;
                }

                if (pooled.Transform.parent != container)
                {
                    pooled.Transform.SetParent(container, false);
                }

                pooled.Transform.gameObject.layer = layer;
                pooled.Transform.gameObject.SetActive(true);
                bucket.Active.Add(pooled);
                bucket.UsedThisPass++;
                return pooled;
            }

            var spawned = Instantiate(prefab, container, false);
            spawned.name = $"{prefab.name} ({key})";
            spawned.gameObject.hideFlags = HideFlags.HideAndDontSave;
            spawned.gameObject.layer = layer;
            if (!spawned.gameObject.activeSelf)
            {
                spawned.gameObject.SetActive(true);
            }

            var callbacks = spawned.GetComponentsInChildren<ITextBlockInlinePrefab>(includeInactive: true);
            var created = new TrackedInstance(spawned, callbacks);
            bucket.Active.Add(created);
            bucket.UsedThisPass++;
            return created;
        }

        private void ReleaseUnusedInstances()
        {
            foreach (var pair in poolsByKey)
            {
                var bucket = pair.Value;
                var maxPoolSize = TryResolveEntry(bucket.Key, out var entry)
                    ? Mathf.Max(0, entry.maxPoolSize)
                    : 0;

                while (bucket.Active.Count > bucket.UsedThisPass)
                {
                    var lastIndex = bucket.Active.Count - 1;
                    var instance = bucket.Active[lastIndex];
                    bucket.Active.RemoveAt(lastIndex);
                    instance.NotifyRelease();

                    if (instance.Transform == null)
                    {
                        continue;
                    }

                    if (bucket.InactivePool.Count < maxPoolSize)
                    {
                        instance.Transform.gameObject.SetActive(false);
                        bucket.InactivePool.Push(instance);
                    }
                    else
                    {
                        DestroyUnityObject(instance.Transform.gameObject);
                    }
                }

                while (bucket.InactivePool.Count > maxPoolSize)
                {
                    var excess = bucket.InactivePool.Pop();
                    if (excess.Transform != null)
                    {
                        DestroyUnityObject(excess.Transform.gameObject);
                    }
                }
            }
        }

        private void ReleaseAllActiveToPools()
        {
            foreach (var pair in poolsByKey)
            {
                pair.Value.UsedThisPass = 0;
            }

            ReleaseUnusedInstances();
        }

        private void DestroyAllPools()
        {
            foreach (var pair in poolsByKey)
            {
                DestroyBucket(pair.Value);
            }

            poolsByKey.Clear();
        }

        private static void DestroyBucket(KeyPoolBucket bucket)
        {
            for (var index = bucket.Active.Count - 1; index >= 0; --index)
            {
                var active = bucket.Active[index];
                active.NotifyRelease();
                if (active.Transform != null)
                {
                    DestroyUnityObject(active.Transform.gameObject);
                }
            }

            bucket.Active.Clear();
            bucket.UsedThisPass = 0;

            while (bucket.InactivePool.Count > 0)
            {
                var pooled = bucket.InactivePool.Pop();
                if (pooled.Transform != null)
                {
                    DestroyUnityObject(pooled.Transform.gameObject);
                }
            }
        }

        private RectTransform EnsureContainer(TextBlock block, Vector2 blockPivot)
        {
            if (containerRect == null)
            {
                var containerObject = new GameObject(ContainerObjectName, typeof(RectTransform));
                containerObject.hideFlags = HideFlags.HideAndDontSave;
                containerObject.layer = block.gameObject.layer;
                containerRect = containerObject.GetComponent<RectTransform>();
                containerRect.SetParent(block.rectTransform, false);
            }
            else if (containerRect.parent != block.rectTransform)
            {
                containerRect.SetParent(block.rectTransform, false);
            }

            containerRect.gameObject.layer = block.gameObject.layer;
            containerRect.anchorMin = Vector2.zero;
            containerRect.anchorMax = Vector2.one;
            containerRect.offsetMin = Vector2.zero;
            containerRect.offsetMax = Vector2.zero;
            containerRect.pivot = blockPivot;
            containerRect.localRotation = Quaternion.identity;
            containerRect.localScale = Vector3.one;
            return containerRect;
        }

        private void SyncContainerMask(TextBlock block,
            Rect pixelAdjustedRect,
            Vector2 blockPivot,
            Rect clipOutputRect,
            Vector2Int visibleOutputSize,
            float flowStartY)
        {
            if (containerRect == null)
            {
                return;
            }

            containerRect.pivot = blockPivot;
            if (!m_clipToViewport)
            {
                if (containerMask != null)
                {
                    containerMask.enabled = false;
                }

                return;
            }

            if (containerMask == null)
            {
                containerMask = containerRect.GetComponent<RectMask2D>();
                if (containerMask == null)
                {
                    containerMask = containerRect.gameObject.AddComponent<RectMask2D>();
                }
            }

            containerMask.enabled = true;
            var clipLocal = OutputRectToLocal(pixelAdjustedRect, clipOutputRect, visibleOutputSize, flowStartY);
            var left = Mathf.Max(0f, clipLocal.xMin - pixelAdjustedRect.xMin);
            var bottom = Mathf.Max(0f, clipLocal.yMin - pixelAdjustedRect.yMin);
            var right = Mathf.Max(0f, pixelAdjustedRect.xMax - clipLocal.xMax);
            var top = Mathf.Max(0f, pixelAdjustedRect.yMax - clipLocal.yMax);
            containerMask.padding = new Vector4(left, bottom, right, top);
        }

        private bool TryResolveEntry(string key, out PrefabBindingEntry entry)
        {
            if (runtimeEntries.TryGetValue(key, out var runtimeEntry) && runtimeEntry.prefab != null)
            {
                entry = runtimeEntry;
                return true;
            }

            if (m_prefabs != null)
            {
                for (var index = m_prefabs.Count - 1; index >= 0; --index)
                {
                    var candidate = m_prefabs[index];
                    if (candidate != null &&
                        candidate.prefab != null &&
                        string.Equals(candidate.key, key, StringComparison.Ordinal))
                    {
                        entry = candidate;
                        return true;
                    }
                }
            }

            entry = null!;
            return false;
        }

        private bool TryResolvePlaceholderSnapshot(TextBlock block,
            out TextBlockPlaceholderGeometrySnapshot snapshot,
            out Vector2Int visibleOutputSize,
            out float flowStartY)
        {
            snapshot = default;
            visibleOutputSize = default;
            flowStartY = float.NaN;

            var producer = ProducerComponent(block);
            if (!Application.isPlaying && producer != null)
            {
                if (block.canvas == null && !producer.TryGetContentSnapshot(out _))
                {
                    producer.screenSpaceRasterization = false;
                }

                producer.EnsureEditModePresentationPrepared();
                if (producer.TryGetContentSnapshot(out var editContent) &&
                    producer.TryGetInlineImageGeometrySnapshot(out var editPresentation) &&
                    editContent.ContentVersion == editPresentation.ContentVersion)
                {
                    snapshot = new TextBlockPlaceholderGeometrySnapshot(
                        editPresentation.ContentVersion,
                        generation: 0,
                        editPresentation.Placeholders,
                        editPresentation.PaintPosition,
                        editPresentation.ClipRect,
                        editPresentation.FitScale,
                        editPresentation.VisibleOutputSize,
                        editPresentation.FlowStartY);
                    visibleOutputSize = editPresentation.VisibleOutputSize.x > 0 && editPresentation.VisibleOutputSize.y > 0
                        ? editPresentation.VisibleOutputSize
                        : FallbackVisibleOutputSize(block);
                    flowStartY = editPresentation.FlowStartY;
                    return true;
                }
            }

            if (block.TryGetPlaceholderGeometrySnapshot(out snapshot))
            {
                visibleOutputSize = snapshot.VisibleOutputSize.x > 0 && snapshot.VisibleOutputSize.y > 0
                    ? snapshot.VisibleOutputSize
                    : FallbackVisibleOutputSize(block);
                flowStartY = snapshot.FlowStartY;
                return true;
            }

            if (producer == null)
            {
                return false;
            }

            if (producer.InlineImages.Changed)
            {
                producer.InlineImages.Changed = false;
                producer.RebuildOutput(forceText: true);
            }

            if (producer.TryGetContentSnapshot(out var content) &&
                producer.TryGetInlineImageGeometrySnapshot(out var presentation) &&
                content.ContentVersion == presentation.ContentVersion)
            {
                snapshot = new TextBlockPlaceholderGeometrySnapshot(
                    presentation.ContentVersion,
                    generation: 0,
                    presentation.Placeholders,
                    presentation.PaintPosition,
                    presentation.ClipRect,
                    presentation.FitScale,
                    presentation.VisibleOutputSize,
                    presentation.FlowStartY);
                visibleOutputSize = presentation.VisibleOutputSize.x > 0 && presentation.VisibleOutputSize.y > 0
                    ? presentation.VisibleOutputSize
                    : FallbackVisibleOutputSize(block);
                flowStartY = presentation.FlowStartY;
                return true;
            }

            return false;
        }

        private static Vector2Int FallbackVisibleOutputSize(TextBlock block)
        {
            var rect = block.rectTransform.rect;
            return new Vector2Int(
                Mathf.Max(1, Mathf.CeilToInt(rect.width)),
                Mathf.Max(1, Mathf.CeilToInt(rect.height)));
        }

        internal static Rect OutputRectToLocal(Rect pixelAdjustedRect,
            Rect outputRect,
            Vector2Int visibleOutputSize,
            float flowStartY = float.NaN)
        {
            var top = pixelAdjustedRect.yMax;
            var bottom = pixelAdjustedRect.yMin;
            if (float.IsFinite(flowStartY))
            {
                var rangeHeight = Mathf.Max(0.0001f, visibleOutputSize.y);
                top = Mathf.Clamp(pixelAdjustedRect.yMax - flowStartY, pixelAdjustedRect.yMin, pixelAdjustedRect.yMax);
                bottom = Mathf.Clamp(top - rangeHeight, pixelAdjustedRect.yMin, pixelAdjustedRect.yMax);
            }

            var width = Mathf.Max(1f, visibleOutputSize.x);
            var height = Mathf.Max(1f, visibleOutputSize.y);
            var visibleHeight = Mathf.Max(0.0001f, top - bottom);
            return Rect.MinMaxRect(
                pixelAdjustedRect.xMin + outputRect.xMin / width * pixelAdjustedRect.width,
                top - outputRect.yMax / height * visibleHeight,
                pixelAdjustedRect.xMin + outputRect.xMax / width * pixelAdjustedRect.width,
                top - outputRect.yMin / height * visibleHeight);
        }

        private static Rect OffsetRect(Rect rect, Vector2 offset)
        {
            return new Rect(rect.x + offset.x, rect.y + offset.y, rect.width, rect.height);
        }

        private static Rect ScaleRect(Rect rect, float scale)
        {
            if (Mathf.Approximately(scale, 1f))
            {
                return rect;
            }

            return new Rect(rect.x * scale, rect.y * scale, rect.width * scale, rect.height * scale);
        }

        private static bool TryIntersectRect(Rect left, Rect right, out Rect intersection)
        {
            var xMin = Mathf.Max(left.xMin, right.xMin);
            var yMin = Mathf.Max(left.yMin, right.yMin);
            var xMax = Mathf.Min(left.xMax, right.xMax);
            var yMax = Mathf.Min(left.yMax, right.yMax);
            if (xMax <= xMin || yMax <= yMin)
            {
                intersection = default;
                return false;
            }

            intersection = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            return true;
        }

        private TextBlock? TextBlockComponent()
        {
            if (textBlockCache == null)
            {
                textBlockCache = GetComponent<TextBlock>();
            }

            return textBlockCache;
        }

        private TextBlockRenderTextureProducer? ProducerComponent(TextBlock block)
        {
            if (producerCache == null || producerCache.gameObject != block.gameObject)
            {
                producerCache = block.GetComponent<TextBlockRenderTextureProducer>();
            }

            return producerCache;
        }

        private void InvalidateSyncState()
        {
            hasSyncedSnapshot = false;
        }

        private static void DestroyUnityObject(UnityEngine.Object? target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }

        private readonly struct TrackedInstance
        {
            internal TrackedInstance(RectTransform transform, ITextBlockInlinePrefab[] callbacks)
            {
                Transform = transform;
                Callbacks = callbacks ?? Array.Empty<ITextBlockInlinePrefab>();
            }

            internal RectTransform Transform { get; }
            internal ITextBlockInlinePrefab[] Callbacks { get; }

            internal void NotifyBind(TextBlock textBlock, TextBlockPlaceholderGeometry geometry)
            {
                for (var index = 0; index < Callbacks.Length; ++index)
                {
                    var callback = Callbacks[index];
                    if (callback is UnityEngine.Object unityObj && unityObj == null)
                    {
                        continue;
                    }

                    callback?.OnBindPlaceholder(textBlock, geometry);
                }
            }

            internal void NotifyRelease()
            {
                for (var index = 0; index < Callbacks.Length; ++index)
                {
                    var callback = Callbacks[index];
                    if (callback is UnityEngine.Object unityObj && unityObj == null)
                    {
                        continue;
                    }

                    callback?.OnReleasePlaceholder();
                }
            }
        }

        private sealed class KeyPoolBucket
        {
            internal KeyPoolBucket(string key, RectTransform sourcePrefab)
            {
                Key = key;
                SourcePrefab = sourcePrefab;
            }

            internal string Key { get; }
            internal RectTransform SourcePrefab { get; private set; }
            internal List<TrackedInstance> Active { get; } = new List<TrackedInstance>();
            internal Stack<TrackedInstance> InactivePool { get; } = new Stack<TrackedInstance>();
            internal int UsedThisPass { get; set; }

            internal void ResetPrefab(RectTransform nextPrefab)
            {
                SourcePrefab = nextPrefab;
                UsedThisPass = 0;
            }
        }
    }
}

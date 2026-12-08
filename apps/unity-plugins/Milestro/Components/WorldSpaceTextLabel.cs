using System;
using Milestro.Components.Internal;
using Milestro.Configuration;
using Milestro.Model;
using Milestro.Skia;
using Milestro.Util;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditorInternal;
#endif
using UnityEngine;

namespace Milestro.Components
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    [AddComponentMenu("Milestro/World Space Text Label")]
    public class WorldSpaceTextLabel : MonoBehaviour
    {
        private const string DefaultFontFamily = TextLabelRenderTextureProducer.DefaultFontFamily;
        private const string DefaultTexturePropertyName = "_MainTex";

        [SerializeField] private string m_text = "";
        [SerializeField] private string m_fontFamily = DefaultFontFamily;
        [SerializeField, Range(0, 1000)] private int m_fontWeight = FontWeight.Normal;
        [SerializeField] private float m_fontSize = 24f;
        [SerializeField] private Color m_color = Color.white;
        [SerializeField] private Vector2Int m_textureSizePixels = new Vector2Int(128, 32);
        [SerializeField] private float m_pixelsPerUnit = 100f;
        [SerializeField] private RectOffset m_rectOffset = new RectOffset();
        [SerializeField] private TextLabelHorizontalAlign m_horizontalAlign = TextLabelHorizontalAlign.Left;
        [SerializeField] private TextLabelVerticalAlign m_verticalAlign = TextLabelVerticalAlign.Top;
        [Tooltip("Fixed uses the configured width. TextLabel is always single-line, so MaxContent and FitContent both use " +
                 "the natural text width including margins. Auto Font Size can shrink the text against fixed bounds or a FitContent parent constraint.")]
        [SerializeField] private TextWidthMode m_widthMode;
        [Tooltip("Fixed uses the configured height. Auto uses the complete line height including margins.")]
        [SerializeField] private TextHeightMode m_heightMode;
        [SerializeField] private bool m_fallbackToSystemFont = true;
        [SerializeField] private TextAutoFontSizeSettings m_autoFontSize = TextAutoFontSizeSettings.Default;
        [SerializeField] private Material? m_material;
        [SerializeField] private string m_texturePropertyName = DefaultTexturePropertyName;
        [SerializeField] private bool m_disableRendererWhenNoOutput;
        [SerializeField, HideInInspector] private TextLabelRenderTextureProducer? m_ownedProducer;
        [SerializeField, HideInInspector] private RenderTextureMeshPresenter? m_ownedPresenter;
        [SerializeField, HideInInspector] private MeshFilter? m_ownedMeshFilter;
        [SerializeField, HideInInspector] private MeshRenderer? m_ownedMeshRenderer;

        [NonSerialized] private TextLabelRenderTextureProducer? producerCache;
        [NonSerialized] private RenderTextureMeshPresenter? presenterCache;
        [NonSerialized] private RectTransform? rectTransformCache;
        [NonSerialized] private MeshFilter? meshFilterCache;
        [NonSerialized] private MeshRenderer? meshRendererCache;
        [NonSerialized] private Mesh? generatedMesh;
        [NonSerialized] private Material? generatedMaterial;
        [NonSerialized] private Vector2Int appliedTextureSizePixels;
        [NonSerialized] private float appliedPixelsPerUnit;

        public string Text
        {
            get => text;
            set => text = value;
        }

        public string text
        {
            get => m_text;
            set
            {
                m_text = value ?? "";
                ApplyManagedStringText();
            }
        }

        public string fontFamily
        {
            get => m_fontFamily;
            set
            {
                m_fontFamily = value ?? "";
                ApplyConfiguration();
            }
        }

        public float fontSize
        {
            get => m_fontSize;
            set
            {
                m_fontSize = NormalizeFontSize(value);
                ApplyConfiguration();
            }
        }

        public int fontWeight
        {
            get => m_fontWeight;
            set
            {
                m_fontWeight = NormalizeFontWeight(value);
                ApplyConfiguration();
            }
        }

        public Color color
        {
            get => m_color;
            set
            {
                m_color = value;
                ApplyConfiguration();
            }
        }

        public bool enableAutoFontSize
        {
            get => m_autoFontSize.enabled;
            set
            {
                if (m_autoFontSize.enabled == value)
                {
                    return;
                }

                m_autoFontSize.enabled = value;
                ApplyConfiguration();
            }
        }

        public float fontSizeMin
        {
            get => m_autoFontSize.fontSizeMin;
            set
            {
                m_autoFontSize.fontSizeMin = TextAutoFontSizeSettings.NormalizeBound(value);
                m_autoFontSize.Normalize();
                ApplyConfiguration();
            }
        }

        public float fontSizeMax
        {
            get => m_autoFontSize.fontSizeMax;
            set
            {
                m_autoFontSize.fontSizeMax = TextAutoFontSizeSettings.NormalizeBound(value);
                m_autoFontSize.Normalize();
                ApplyConfiguration();
            }
        }

        public Vector2Int textureSizePixels
        {
            get => m_textureSizePixels;
            set
            {
                m_textureSizePixels = NormalizeTextureSize(value);
                ApplyConfiguration();
            }
        }

        public float pixelsPerUnit
        {
            get => m_pixelsPerUnit;
            set
            {
                m_pixelsPerUnit = NormalizePixelsPerUnit(value);
                ApplyConfiguration();
            }
        }

        public RectOffset rectOffset
        {
            get
            {
                EnsureRectOffset();
                return m_rectOffset;
            }
            set
            {
                m_rectOffset = CloneNormalizedRectOffset(value);
                ApplyConfiguration();
            }
        }

        public TextLabelHorizontalAlign horizontalAlign
        {
            get => m_horizontalAlign;
            set
            {
                m_horizontalAlign = value;
                ApplyConfiguration();
            }
        }

        public TextLabelVerticalAlign verticalAlign
        {
            get => m_verticalAlign;
            set
            {
                m_verticalAlign = value;
                ApplyConfiguration();
            }
        }

        public TextWidthMode widthMode
        {
            get => m_widthMode;
            set
            {
                var nextValue = Enum.IsDefined(typeof(TextWidthMode), value)
                    ? value
                    : TextWidthMode.Fixed;
                if (m_widthMode == nextValue)
                {
                    return;
                }

                m_widthMode = nextValue;
                ApplyConfiguration();
            }
        }

        public TextHeightMode heightMode
        {
            get => m_heightMode;
            set
            {
                var nextValue = Enum.IsDefined(typeof(TextHeightMode), value)
                    ? value
                    : TextHeightMode.Fixed;
                if (m_heightMode == nextValue)
                {
                    return;
                }

                m_heightMode = nextValue;
                ApplyConfiguration();
            }
        }

        public bool fallbackToSystemFont
        {
            get => m_fallbackToSystemFont;
            set
            {
                m_fallbackToSystemFont = value;
                ApplyConfiguration();
            }
        }

        public Material? material
        {
            get => m_material;
            set
            {
                m_material = value;
                ApplyConfiguration();
            }
        }

        public void PrepareTextUtf8NoAlloc(int capacity)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }

            NormalizeSerializedValues();
            var targetTextureSizePixels = NormalizeTextureSize(m_textureSizePixels);
            ApplyRectTransformSettings(RectTransformComponent(), targetTextureSizePixels);
            ProducerComponent().PrepareTextUtf8NoAlloc(capacity);
        }

        public void SetTextUtf8NoAlloc(byte[] buffer, int offset, int length)
        {
            if (buffer == null)
            {
                throw new ArgumentNullException(nameof(buffer));
            }

            if (offset < 0 || offset > buffer.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(offset));
            }

            if (length < 0 || length > buffer.Length - offset)
            {
                throw new ArgumentOutOfRangeException(nameof(length));
            }

            NormalizeSerializedValues();
            var targetTextureSizePixels = NormalizeTextureSize(m_textureSizePixels);
            ApplyRectTransformSettings(RectTransformComponent(), targetTextureSizePixels);
            ProducerComponent().SetTextUtf8NoAlloc(buffer, offset, length);
        }

        private void Reset()
        {
            NormalizeSerializedValues();
            EnsureConfigured();
        }

        private void OnEnable()
        {
            NormalizeSerializedValues();
            EnsureConfigured();
        }

        private void OnDisable()
        {
            if (m_ownedProducer != null)
            {
                m_ownedProducer.enabled = false;
            }
        }

        private void OnDestroy()
        {
            DestroyOwnedInternals();
            ReleaseGeneratedResources();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            NormalizeSerializedValues();
            if (this && gameObject != null)
            {
                EnsureConfigured();
            }
        }
#endif

        private void ApplyConfiguration(bool useManagedStringText = false)
        {
            NormalizeSerializedValues();
            if (!this || gameObject == null)
            {
                return;
            }

            EnsureConfigured(useManagedStringText);
        }

        private void ApplyManagedStringText()
        {
            if (!this || gameObject == null)
            {
                return;
            }

            var producer = producerCache;
            var rectTransform = rectTransformCache;
            var meshFilter = meshFilterCache;
            if (isActiveAndEnabled &&
                producer != null && producer.enabled &&
                presenterCache != null &&
                rectTransform != null &&
                meshFilter != null &&
                meshRendererCache != null)
            {
                producer.SetManagedStringText(m_text);
                if (m_widthMode != TextWidthMode.Fixed || m_heightMode != TextHeightMode.Fixed)
                {
                    var textureSizePixels = CurrentTextureSizePixels(producer);
                    ApplyRectTransformSettings(rectTransform, textureSizePixels);
                    ApplyMesh(meshFilter, textureSizePixels);
                }

                return;
            }

            EnsureConfigured(useManagedStringText: true);
        }

        private void EnsureConfigured(bool useManagedStringText = false)
        {
            var rectTransform = RectTransformComponent();
            var producer = ProducerComponent();
            var presenter = PresenterComponent();
            var meshFilter = MeshFilterComponent();
            var meshRenderer = MeshRendererComponent();
            ApplyProducerSettings(producer, useManagedStringText);
            var targetTextureSizePixels = CurrentTextureSizePixels(producer);

            ApplyRectTransformSettings(rectTransform, targetTextureSizePixels);
            ApplyPresenterSettings(presenter, producer);
            ApplyMesh(meshFilter, targetTextureSizePixels);
            ApplyMaterial(meshRenderer);
        }

        private void ApplyRectTransformSettings(RectTransform rectTransform, Vector2Int textureSizePixels)
        {
            var nextSize = new Vector2(textureSizePixels.x, textureSizePixels.y);
            if (rectTransform.sizeDelta != nextSize)
            {
                rectTransform.sizeDelta = nextSize;
            }
        }

        private void ApplyProducerSettings(TextLabelRenderTextureProducer producer, bool useManagedStringText)
        {
            producer.screenSpaceRasterization = false;
            if (useManagedStringText)
            {
                producer.SetManagedStringText(m_text);
            }
            else
            {
                producer.SyncTextWithoutModeSwitch(m_text);
            }
            producer.fontFamily = m_fontFamily;
            producer.fontWeight = m_fontWeight;
            producer.fontSize = m_fontSize;
            producer.color = m_color;
            producer.rectOffset = m_rectOffset;
            producer.horizontalAlign = m_horizontalAlign;
            producer.verticalAlign = m_verticalAlign;
            producer.fallbackToSystemFont = m_fallbackToSystemFont;
            producer.enableAutoFontSize = m_autoFontSize.enabled;
            producer.fontSizeMin = m_autoFontSize.fontSizeMin;
            producer.fontSizeMax = m_autoFontSize.fontSizeMax;
            producer.widthMode = m_widthMode;
            producer.heightMode = m_heightMode;
        }

        private void ApplyPresenterSettings(RenderTextureMeshPresenter presenter,
            TextLabelRenderTextureProducer producer)
        {
            presenter.Producer = producer;
            presenter.TexturePropertyName = string.IsNullOrEmpty(m_texturePropertyName)
                ? DefaultTexturePropertyName
                : m_texturePropertyName;
            presenter.DisableRendererWhenNoOutput = m_disableRendererWhenNoOutput;
        }

        private void ApplyMesh(MeshFilter meshFilter, Vector2Int textureSizePixels)
        {
            if (generatedMesh == null)
            {
                generatedMesh = new Mesh
                {
                    name = "Milestro World Text Label Quad"
                };
                generatedMesh.MarkDynamic();
            }

            if (meshFilter.sharedMesh != generatedMesh)
            {
                meshFilter.sharedMesh = generatedMesh;
            }

            if (appliedTextureSizePixels == textureSizePixels &&
                Mathf.Approximately(appliedPixelsPerUnit, m_pixelsPerUnit))
            {
                return;
            }

            RebuildQuadMesh(generatedMesh, textureSizePixels);
            appliedTextureSizePixels = textureSizePixels;
            appliedPixelsPerUnit = m_pixelsPerUnit;
        }

        private void RebuildQuadMesh(Mesh mesh, Vector2Int textureSizePixels)
        {
            var width = textureSizePixels.x / m_pixelsPerUnit;
            var height = textureSizePixels.y / m_pixelsPerUnit;
            var halfWidth = width * 0.5f;
            var halfHeight = height * 0.5f;

            mesh.Clear();
            mesh.vertices = new[]
            {
                new Vector3(-halfWidth, -halfHeight, 0f),
                new Vector3(-halfWidth, halfHeight, 0f),
                new Vector3(halfWidth, halfHeight, 0f),
                new Vector3(halfWidth, -halfHeight, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            };
            mesh.normals = new[]
            {
                Vector3.back,
                Vector3.back,
                Vector3.back,
                Vector3.back
            };
            mesh.triangles = new[] { 0, 1, 2, 2, 3, 0 };
            mesh.RecalculateBounds();
        }

        private void ApplyMaterial(MeshRenderer meshRenderer)
        {
            if (!meshRenderer.enabled)
            {
                meshRenderer.enabled = true;
            }

            var targetMaterial = m_material != null ? m_material : DefaultMaterial();
            if (meshRenderer.sharedMaterial != targetMaterial)
            {
                meshRenderer.sharedMaterial = targetMaterial;
            }
        }

        private Material DefaultMaterial()
        {
            if (generatedMaterial != null)
            {
                return generatedMaterial;
            }

            var resourceMaterial =
                Resources.Load<Material>(
                    MilestroConfiguration.Configuration.WorldSpaceTextBlock.DefaultMaterialResourcePath);
            if (resourceMaterial != null)
            {
                generatedMaterial = new Material(resourceMaterial)
                {
                    name = resourceMaterial.name + " (WorldSpaceTextLabel)"
                };
                EnsureVisibleMaterialTint(generatedMaterial);
                return generatedMaterial;
            }

            var shader = Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
            generatedMaterial = new Material(shader)
            {
                name = "Milestro World Text Label Material"
            };
            EnsureVisibleMaterialTint(generatedMaterial);
            return generatedMaterial;
        }

        private static void EnsureVisibleMaterialTint(Material targetMaterial)
        {
            if (targetMaterial.HasProperty("_Color"))
            {
                targetMaterial.color = Color.white;
            }
        }

        private TextLabelRenderTextureProducer ProducerComponent()
        {
            if (producerCache == null)
            {
                producerCache = GetComponent<TextLabelRenderTextureProducer>();
                if (producerCache == null)
                {
                    producerCache = gameObject.AddComponent<TextLabelRenderTextureProducer>();
                    m_ownedProducer = producerCache;
                    MarkWrapperDirty();
                }
            }

            producerCache.SetWorldSpaceConsumer();
            if (producerCache == m_ownedProducer)
            {
                if (isActiveAndEnabled && !producerCache.enabled)
                {
                    producerCache.enabled = true;
                }

                HideOwnedComponent(producerCache);
            }

            return producerCache;
        }

        private RectTransform RectTransformComponent()
        {
            if (rectTransformCache == null)
            {
                rectTransformCache = GetComponent<RectTransform>();
                if (rectTransformCache == null)
                {
                    rectTransformCache = gameObject.AddComponent<RectTransform>();
                }
            }

            return rectTransformCache;
        }

        private RenderTextureMeshPresenter PresenterComponent()
        {
            if (presenterCache == null)
            {
                presenterCache = GetComponent<RenderTextureMeshPresenter>();
                if (presenterCache == null)
                {
                    var hadMeshRenderer = GetComponent<MeshRenderer>() != null;
                    presenterCache = gameObject.AddComponent<RenderTextureMeshPresenter>();
                    m_ownedPresenter = presenterCache;
                    if (!hadMeshRenderer)
                    {
                        m_ownedMeshRenderer = GetComponent<MeshRenderer>();
                        meshRendererCache = m_ownedMeshRenderer;
                    }

                    MarkWrapperDirty();
                }
            }

            if (presenterCache == m_ownedPresenter)
            {
                HideOwnedComponent(presenterCache);
            }

            return presenterCache;
        }

        private static void HideOwnedComponent(Component ownedComponent)
        {
            var nextHideFlags = ownedComponent.hideFlags | HideFlags.HideInInspector;
            if (ownedComponent.hideFlags == nextHideFlags)
            {
                return;
            }

            ownedComponent.hideFlags = nextHideFlags;
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                EditorUtility.SetDirty(ownedComponent);
                EditorApplication.delayCall += RepaintEditorViews;
            }
#endif
        }

#if UNITY_EDITOR
        private static void RepaintEditorViews()
        {
            InternalEditorUtility.RepaintAllViews();
        }
#endif

        private MeshFilter MeshFilterComponent()
        {
            if (meshFilterCache == null)
            {
                meshFilterCache = GetComponent<MeshFilter>();
                if (meshFilterCache == null)
                {
                    meshFilterCache = gameObject.AddComponent<MeshFilter>();
                    m_ownedMeshFilter = meshFilterCache;
                    MarkWrapperDirty();
                }
            }

            if (meshFilterCache == m_ownedMeshFilter)
            {
                HideOwnedComponent(meshFilterCache);
            }

            return meshFilterCache;
        }

        private MeshRenderer MeshRendererComponent()
        {
            if (meshRendererCache == null)
            {
                meshRendererCache = GetComponent<MeshRenderer>();
                if (meshRendererCache == null)
                {
                    meshRendererCache = gameObject.AddComponent<MeshRenderer>();
                    m_ownedMeshRenderer = meshRendererCache;
                    MarkWrapperDirty();
                }
            }

            if (meshRendererCache == m_ownedMeshRenderer)
            {
                HideOwnedComponent(meshRendererCache);
            }

            return meshRendererCache;
        }

        private void ReleaseGeneratedResources()
        {
            DestroyUnityObject(generatedMesh);
            DestroyUnityObject(generatedMaterial);
            generatedMesh = null;
            generatedMaterial = null;
        }

        private void DestroyOwnedInternals()
        {
            var ownedProducer = m_ownedProducer;
            var ownedPresenter = m_ownedPresenter;
            var ownedMeshRenderer = m_ownedMeshRenderer;
            var ownedMeshFilter = m_ownedMeshFilter;

            if (producerCache == ownedProducer)
            {
                producerCache = null;
            }

            if (presenterCache == ownedPresenter)
            {
                presenterCache = null;
            }

            if (meshRendererCache == ownedMeshRenderer)
            {
                meshRendererCache = null;
            }

            if (meshFilterCache == ownedMeshFilter)
            {
                meshFilterCache = null;
            }

            m_ownedProducer = null;
            m_ownedPresenter = null;
            m_ownedMeshRenderer = null;
            m_ownedMeshFilter = null;

            DestroyOwnedComponent(ownedPresenter);
            DestroyOwnedComponent(ownedProducer);
            DestroyOwnedComponent(ownedMeshRenderer);
            DestroyOwnedComponent(ownedMeshFilter);
        }

        private static void DestroyOwnedComponent(Component? ownedComponent)
        {
            DestroyUnityObject(ownedComponent);
        }

        private static void DestroyUnityObject(UnityEngine.Object? targetObject)
        {
            if (targetObject == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(targetObject);
            }
            else
            {
                DestroyImmediate(targetObject);
            }
        }

        private void MarkWrapperDirty()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                EditorUtility.SetDirty(this);
            }
#endif
        }

        private Vector2Int CurrentTextureSizePixels(TextLabelRenderTextureProducer producer)
        {
            var manualSize = NormalizeTextureSize(m_textureSizePixels);
            if (m_widthMode == TextWidthMode.Fixed && m_heightMode == TextHeightMode.Fixed)
            {
                return manualSize;
            }

            try
            {
                var available = ExternalAvailablePixelSize();
                var sizing = producer.ResolveSizing(new Vector2(manualSize.x, manualSize.y), available);
                var width = m_widthMode == TextWidthMode.Fixed
                    ? manualSize.x
                    : Mathf.CeilToInt(sizing.UsedWidth);
                var height = m_heightMode == TextHeightMode.Fixed
                    ? manualSize.y
                    : Mathf.CeilToInt(sizing.UsedHeight);
                return NormalizeTextureSize(new Vector2Int(width, height));
            }
            catch (Exception)
            {
                return manualSize;
            }
        }

        private Vector2 ExternalAvailablePixelSize()
        {
            var rectTransform = RectTransformComponent();
            return rectTransform != null
                ? TextSizingBounds.ExternalAvailableSize(rectTransform)
                : new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        }

        private void NormalizeSerializedValues()
        {
            if (m_text == null)
            {
                m_text = "";
            }

            if (m_fontFamily == null)
            {
                m_fontFamily = "";
            }

            m_fontWeight = NormalizeFontWeight(m_fontWeight);
            m_fontSize = NormalizeFontSize(m_fontSize);
            m_autoFontSize.Normalize();
            if (!Enum.IsDefined(typeof(TextWidthMode), m_widthMode))
            {
                m_widthMode = TextWidthMode.Fixed;
            }
            if (!Enum.IsDefined(typeof(TextHeightMode), m_heightMode))
            {
                m_heightMode = TextHeightMode.Fixed;
            }
            m_textureSizePixels = NormalizeTextureSize(m_textureSizePixels);
            m_pixelsPerUnit = NormalizePixelsPerUnit(m_pixelsPerUnit);
            NormalizeRectOffsetInPlace();
            if (string.IsNullOrEmpty(m_texturePropertyName))
            {
                m_texturePropertyName = DefaultTexturePropertyName;
            }
        }

        private static Vector2Int NormalizeTextureSize(Vector2Int sizePixels)
        {
            return new Vector2Int(Mathf.Max(1, sizePixels.x), Mathf.Max(1, sizePixels.y));
        }

        private static int NormalizeFontWeight(int weight)
        {
            return Mathf.Clamp(weight, FontWeight.Invisible, FontWeight.ExtraBlack);
        }

        private static float NormalizeFontSize(float fontSize)
        {
            return FloatUtil.IsFinite(fontSize) ? Mathf.Max(1f, fontSize) : 1f;
        }

        private static float NormalizePixelsPerUnit(float pixelsPerUnit)
        {
            return FloatUtil.IsFinite(pixelsPerUnit) ? Mathf.Max(1f, pixelsPerUnit) : 1f;
        }

        private void EnsureRectOffset()
        {
            if (m_rectOffset == null)
            {
                m_rectOffset = new RectOffset();
            }
        }

        private void NormalizeRectOffsetInPlace()
        {
            EnsureRectOffset();
            m_rectOffset.left = Mathf.Max(0, m_rectOffset.left);
            m_rectOffset.right = Mathf.Max(0, m_rectOffset.right);
            m_rectOffset.top = Mathf.Max(0, m_rectOffset.top);
            m_rectOffset.bottom = Mathf.Max(0, m_rectOffset.bottom);
        }

        private static RectOffset CloneNormalizedRectOffset(RectOffset rectOffset)
        {
            if (rectOffset == null)
            {
                return new RectOffset();
            }

            return new RectOffset(Mathf.Max(0, rectOffset.left),
                Mathf.Max(0, rectOffset.right),
                Mathf.Max(0, rectOffset.top),
                Mathf.Max(0, rectOffset.bottom));
        }

    }
}

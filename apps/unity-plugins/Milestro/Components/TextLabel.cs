using System;
using System.Collections.Generic;
using Milestro.Components.Internal;
using Milestro.Configuration;
using Milestro.Model;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Milestro.Components
{
    [DisallowMultipleComponent]
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    [RequireComponent(typeof(RawImage))]
    [RequireComponent(typeof(TextLabelRenderTextureProducer))]
    [AddComponentMenu("Milestro/Text Label")]
    public sealed class TextLabel : UIBehaviour, IClippable
    {
        [NonSerialized] private RawImage image;
        [NonSerialized] private TextLabelRenderTextureProducer producer;
        [NonSerialized] private long observedOutputVersion = long.MinValue;
        internal long ObservedOutputVersion => observedOutputVersion;
        [NonSerialized] private TextGlyphMeshGraphic? glyphGraphic;
        [NonSerialized] private bool observedGlyphMeshCapability;
        [NonSerialized] private bool hasObservedGlyphMeshCapability;
        [NonSerialized] private readonly List<RectMask2D> ancestorRectMasks = new List<RectMask2D>();
        [NonSerialized] private bool ancestorRectMasksDirty = true;
        [NonSerialized] private Mask? selfMaskCache;
        [NonSerialized] private RectMask2D? selfRectMaskCache;
        [NonSerialized] private bool selfMasksValid;
        [NonSerialized] private bool hadSelfMask;
        [NonSerialized] private bool hadSelfRectMask;
#if UNITY_2022_2_OR_NEWER
        [NonSerialized] private int observedSelfComponentCount = -1;
#endif

        private bool IsGlyphMeshActiveOrEnabled =>
            MilestroConfiguration.Configuration?.RenderSurface?.EnableTextGlyphMesh == true ||
            (glyphGraphic != null && glyphGraphic.enabled) ||
            (producer != null && producer.GlyphMeshOutput != null);

        internal bool SupportsGlyphMesh => !Image.raycastTarget && !HasSelfMask() &&
            (Image.material == Image.defaultMaterial || TextTextureMaterial.IsOwned(Image.material)) && Image.color.a >= 1f &&
            Image.canvasRenderer.GetAlpha() >= 1f && Image.canvasRenderer.GetInheritedAlpha() >= 1f &&
            !TextGlyphPresentationSupport.HasSoftRectMask(Image,
                ancestorRectMasks,
                ref ancestorRectMasksDirty,
                isActiveAndEnabled);

        public string Text
        {
            get => Producer.text;
            set => SetContent(value, TextColor);
        }

        public Color TextColor
        {
            get => Producer.color;
            set => SetContent(Text, value);
        }

        public void SetContent(string content, Color color)
        {
            var target = Producer;
            var nextContent = content ?? string.Empty;
            var textChanged = target.text != nextContent;
            var colorChanged = target.color != color;
            if (!textChanged && !colorChanged)
            {
                return;
            }

            if (textChanged)
            {
                target.SetManagedStringText(nextContent);
            }

            if (colorChanged)
            {
                target.color = color;
            }

            target.RequestPreparation();
        }

        public void Configure(
            string content,
            float fontSize,
            TextLabelHorizontalAlign horizontalAlignment,
            Color color)
        {
            var target = Producer;
            target.fontFamily = TextLabelRenderTextureProducer.DefaultFontFamily;
            target.fontSize = fontSize;
            target.color = color;
            target.horizontalAlign = horizontalAlignment;
            target.verticalAlign = TextLabelVerticalAlign.Center;
            target.fallbackToSystemFont = true;
            target.SetManagedStringText(content);

            Image.raycastTarget = false;
            Image.color = Color.white;
            target.RequestPreparation();
        }

        private RawImage Image
        {
            get
            {
                if (image == null)
                {
                    image = GetComponent<RawImage>();
                }

                return image;
            }
        }

        private TextLabelRenderTextureProducer Producer
        {
            get
            {
                if (producer == null)
                {
                    producer = GetComponent<TextLabelRenderTextureProducer>();
                }

                if (producer != null)
                {
                    producer.SetCanvasPresenter(this);
                }

                return producer!;
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            ancestorRectMasksDirty = true;
            selfMasksValid = false;
            EnsureTextureMaterial();
            observedOutputVersion = long.MinValue;
            if (IsGlyphMeshActiveOrEnabled)
            {
                observedGlyphMeshCapability = SupportsGlyphMesh;
                hasObservedGlyphMeshCapability = true;
            }
            else
            {
                hasObservedGlyphMeshCapability = false;
            }
            UnityEngine.Canvas.preWillRenderCanvases += SynchronizeGlyphPresentation;
            Producer.OutputChanged += OnProducerOutputChanged;
            Producer.RequestPreparation();
            ApplyProducerOutput(force: true);
        }

        protected override void OnDisable()
        {
            UnityEngine.Canvas.preWillRenderCanvases -= SynchronizeGlyphPresentation;
            ancestorRectMasksDirty = true;
            selfMasksValid = false;
            hasObservedGlyphMeshCapability = false;
            if (glyphGraphic != null)
            {
                glyphGraphic.SetOutput(null, Color.white);
                glyphGraphic.enabled = false;
            }
            if (producer != null)
            {
                producer.OutputChanged -= OnProducerOutputChanged;
            }
            if (image != null)
            {
                if (TextTextureMaterial.IsOwned(image.material)) image.material = null;
                image.enabled = false;
                image.texture = null;
                image.uvRect = new Rect(0, 0, 1, 1);
            }

            observedOutputVersion = long.MinValue;
            base.OnDisable();
        }

        protected override void OnTransformParentChanged()
        {
            base.OnTransformParentChanged();
            ancestorRectMasksDirty = true;
        }

        protected override void OnCanvasHierarchyChanged()
        {
            base.OnCanvasHierarchyChanged();
            ancestorRectMasksDirty = true;
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            ancestorRectMasksDirty = true;
            selfMasksValid = false;
        }
#endif

        RectTransform IClippable.rectTransform => (RectTransform)transform;

        void IClippable.RecalculateClipping()
        {
            ancestorRectMasksDirty = true;
        }

        void IClippable.Cull(Rect clipRect, bool validRect)
        {
        }

        void IClippable.SetClipRect(Rect value, bool validRect)
        {
        }

        void IClippable.SetClipSoftness(Vector2 clipSoftness)
        {
        }

        private bool HasSelfMask()
        {
#if UNITY_2022_2_OR_NEWER
            var componentCount = gameObject.GetComponentCount();
            if (!selfMasksValid ||
                observedSelfComponentCount != componentCount ||
                (hadSelfMask && selfMaskCache == null) ||
                (hadSelfRectMask && selfRectMaskCache == null))
            {
                observedSelfComponentCount = componentCount;
                TryGetComponent(out selfMaskCache);
                TryGetComponent(out selfRectMaskCache);
                hadSelfMask = (object?)selfMaskCache != null;
                hadSelfRectMask = (object?)selfRectMaskCache != null;
                selfMasksValid = isActiveAndEnabled;
            }

            return Image.isMaskingGraphic || selfMaskCache != null || selfRectMaskCache != null;
#else
            return Image.isMaskingGraphic || TryGetComponent<Mask>(out _) || TryGetComponent<RectMask2D>(out _);
#endif
        }

        private void OnProducerOutputChanged()
        {
            if (isActiveAndEnabled)
            {
                ApplyProducerOutput(force: false);
            }
        }

        private void SynchronizeGlyphPresentation()
        {
            EnsureTextureMaterial();
            if (IsGlyphMeshActiveOrEnabled)
            {
                var capability = SupportsGlyphMesh;
                if (!hasObservedGlyphMeshCapability || observedGlyphMeshCapability != capability)
                {
                    hasObservedGlyphMeshCapability = true;
                    observedGlyphMeshCapability = capability;
                    Producer.RequestPreparation();
                }
            }
            else
            {
                hasObservedGlyphMeshCapability = false;
            }
            if (glyphGraphic == null || !glyphGraphic.enabled)
            {
                return;
            }
            var outputImage = Image;
            glyphGraphic.color = outputImage.color;
            glyphGraphic.maskable = outputImage.maskable;
            glyphGraphic.canvasRenderer.SetColor(outputImage.canvasRenderer.GetColor());
            glyphGraphic.gameObject.layer = gameObject.layer;
        }

        private void EnsureTextureMaterial()
        {
            var outputImage = Image;
            if (outputImage.material == outputImage.defaultMaterial)
            {
                outputImage.material = TextTextureMaterial.Material;
            }
        }

        protected override void OnDestroy()
        {
            if (glyphGraphic != null)
            {
                glyphGraphic.SetOutput(null, Color.white);
                if (Application.isPlaying)
                {
                    Destroy(glyphGraphic.gameObject);
                }
                else
                {
                    DestroyImmediate(glyphGraphic.gameObject);
                }
            }
            base.OnDestroy();
        }

        private void ApplyProducerOutput(bool force)
        {
            var target = Producer;
            var outputImage = Image;
            var glyphOutput = target.GlyphMeshOutput;
            if (glyphOutput?.IsValid == true && target.HasOutput)
            {
                var activatedGlyphGraphic = false;
                if (glyphGraphic == null)
                {
                    var child = new GameObject("Milestro Glyph Mesh", typeof(RectTransform),
                        typeof(CanvasRenderer), typeof(LayoutElement), typeof(TextGlyphMeshGraphic));
                    child.hideFlags = HideFlags.DontSave;
                    child.layer = gameObject.layer;
                    child.transform.SetParent(transform, false);
                    child.transform.SetAsFirstSibling();
                    child.GetComponent<LayoutElement>().ignoreLayout = true;
                    var childRect = (RectTransform)child.transform;
                    childRect.anchorMin = Vector2.zero;
                    childRect.anchorMax = Vector2.one;
                    childRect.offsetMin = Vector2.zero;
                    childRect.offsetMax = Vector2.zero;
                    glyphGraphic = child.GetComponent<TextGlyphMeshGraphic>();
                    glyphGraphic.raycastTarget = false;
                    activatedGlyphGraphic = true;
                }
                else if (!glyphGraphic.enabled)
                {
                    glyphGraphic.enabled = true;
                    activatedGlyphGraphic = true;
                }

                glyphGraphic.SetOutput(glyphOutput.Output, outputImage.color);
                var becameMaskable = !glyphGraphic.maskable && outputImage.maskable;
                SynchronizeGlyphPresentation();
                outputImage.enabled = false;
                outputImage.texture = null;
                if ((activatedGlyphGraphic || becameMaskable) && glyphGraphic.maskable)
                {
                    RefreshParentRectMasks();
                }
                observedOutputVersion = target.OutputVersion;
                return;
            }
            if (glyphGraphic != null)
            {
                glyphGraphic.SetOutput(null, Color.white);
                glyphGraphic.enabled = false;
            }
            if (!target.HasOutput || target.OutputTexture == null)
            {
                outputImage.enabled = false;
                if (force || outputImage.texture != null)
                {
                    outputImage.texture = null;
                    outputImage.uvRect = new Rect(0, 0, 1, 1);
                }

                observedOutputVersion = long.MinValue;
                return;
            }

            var activatedOutputImage = !outputImage.enabled;
            outputImage.enabled = true;
            if (activatedOutputImage && outputImage.maskable)
            {
                RefreshParentRectMasks();
            }
            if (!force &&
                observedOutputVersion == target.OutputVersion &&
                outputImage.texture == target.OutputTexture &&
                outputImage.uvRect == target.OutputUvRect)
            {
                return;
            }

            outputImage.texture = target.OutputTexture;
            outputImage.uvRect = target.OutputUvRect;
            observedOutputVersion = target.OutputVersion;
        }

        private void RefreshParentRectMasks()
        {
            _ = HasSelfMask();
            if (selfRectMaskCache != null && selfRectMaskCache.isActiveAndEnabled)
            {
                selfRectMaskCache.PerformClipping();
            }

            TextGlyphPresentationSupport.PerformAncestorRectMaskClipping(transform,
                ancestorRectMasks,
                ref ancestorRectMasksDirty,
                isActiveAndEnabled);
        }
    }
}

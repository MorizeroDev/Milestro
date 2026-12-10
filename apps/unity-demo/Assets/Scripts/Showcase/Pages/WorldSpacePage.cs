#nullable enable
using System;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Configuration;
using Milestro.Model;
using UnityEngine;
using UnityEngine.UI;

namespace Milestro.Demo.Showcase.Pages
{
    public sealed class WorldSpacePage : ShowcasePageBase, IDisposable
    {
        private const int MinLabelCount = 12;
        private const int MaxLabelCount = 120;
        private const int DefaultLabelCount = 48;

        public override string PageId => "world";
        public override string NavTitleKey => "nav.world";
        public override string InspectorTag => "WorldSpace";

        private TextBlock? _titleBlock;
        private TextBlock? _leadBlock;

        private TextBlock? _inspectorSectionTitle;
        private TextLabel? _countSliderLabel;
        private TextLabel? _batchToggleLabel;
        private TextLabel? _speedSliderLabel;

        private RenderTexture? _renderTexture;
        private Material? _sharedLabelMaterial;
        private GameObject? _rigRoot;
        private Camera? _rigCamera;
        private WorldSpaceTextBlock? _centerSignboard;
        private WorldSpaceTextBlock? _verticalPillar;
        private WorldSpaceTextBatch? _labelBatch;
        private WorldSpaceRigTicker? _ticker;

        private int _activeLabelCount = DefaultLabelCount;
        private bool _batchingEnabled = true;
        private float _orbitSpeed = 1.0f;

        public override void Build(RectTransform parent, ShowcaseUIFactory ui)
        {
            var root = CreatePageRoot(parent);

            ui.CreatePageHeader(
                root,
                null,
                "page.world.title",
                "page.world.lead",
                out _titleBlock,
                out _leadBlock);

            BuildViewportCard(root, ui);
            BuildIsolated3DRig();
            ApplyRigSettings();
        }

        private void BuildViewportCard(RectTransform root, ShowcaseUIFactory ui)
        {
            var bgDark = new Color(0x0e / 255f, 0x10 / 255f, 0x19 / 255f, 1f);
            var viewportFrame = ui.CreatePanel(root, "Viewport3DFrame", Color.clear);

            var frameLe = viewportFrame.gameObject.AddComponent<LayoutElement>();
            frameLe.minWidth = 0f;
            frameLe.minHeight = 380f;
            frameLe.preferredHeight = 440f;

            // Concentric 1px-inset rounded stencil mask (radius 11 inside radius 12) so the
            // opaque rectangular RenderTexture clips cleanly to all four rounded corners.
            var clipRect = ui.CreatePanel(
                viewportFrame,
                "ViewportRoundedClip",
                bgDark,
                ShowcaseTheme.RoundedRectSprite(11, false));
            ShowcaseUIFactory.SetInsets(clipRect, new Vector2(1f, 1f), new Vector2(-1f, -1f));
            var clipImage = clipRect.GetComponent<Image>();
            clipImage.raycastTarget = false;
            var stencilMask = clipRect.gameObject.AddComponent<Mask>();
            stencilMask.showMaskGraphic = true;

            _renderTexture = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32)
            {
                name = "MilestroShowcase_WorldSpaceRT",
                antiAliasing = 4,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            _renderTexture.Create();

            var rawImageGo = new GameObject("ViewportRawImage", typeof(RectTransform), typeof(RawImage));
            rawImageGo.layer = clipRect.gameObject.layer;
            var rawRect = (RectTransform)rawImageGo.transform;
            rawRect.SetParent(clipRect, false);
            ShowcaseUIFactory.SetFullStretch(rawRect);

            var rawImage = rawImageGo.GetComponent<RawImage>();
            rawImage.texture = _renderTexture;
            rawImage.color = Color.white;
            rawImage.maskable = true;
            rawImage.raycastTarget = false;

            // Render the 12px rounded border AFTER the RawImage so all four corner arcs stay intact.
            var border = ui.CreateBorderOverlay(viewportFrame, 12, ui.Palette.BorderStrong);
            border.rectTransform.SetAsLastSibling();
        }

        private void BuildIsolated3DRig()
        {
            _rigRoot = new GameObject("MilestroShowcase_WorldSpaceRig");
            _rigRoot.transform.position = new Vector3(0f, -200f, 0f);

            var camGo = new GameObject("ShowcaseWorldCamera", typeof(Camera));
            camGo.transform.SetParent(_rigRoot.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0.7f, -11.5f);
            camGo.transform.LookAt(_rigRoot.transform.position, Vector3.up);

            _rigCamera = camGo.GetComponent<Camera>();
            _rigCamera.clearFlags = CameraClearFlags.SolidColor;
            _rigCamera.backgroundColor = new Color(0x0e / 255f, 0x10 / 255f, 0x19 / 255f, 1f);
            _rigCamera.targetTexture = _renderTexture;
            _rigCamera.fieldOfView = 42f;
            _rigCamera.nearClipPlane = 0.1f;
            _rigCamera.farClipPlane = 80f;
            _rigCamera.allowHDR = false;
            _rigCamera.enabled = false;

            var signGo = new GameObject("CenterSignboard", typeof(RectTransform));
            signGo.SetActive(false);
            signGo.transform.SetParent(_rigRoot.transform, false);
            signGo.transform.localPosition = new Vector3(-1.05f, 0.25f, 0f);

            var signProducer = signGo.AddComponent<TextBlockRenderTextureProducer>();
            signProducer.richTextParserId = "milestro_rich_text";
            signProducer.wrapMode = TextBlockWrapMode.Wrap;
            signProducer.textStyle.size = 42f;
            signProducer.textStyle.textColor = new Color(0.95f, 0.97f, 1f, 1f);
            signProducer.textStyle.lineHeight = 1.35f;
            signProducer.paragraphStyle.textAlign = TextAlign.Center;
            signProducer.content =
                "<font size=\"52\" weight=\"600\" color=\"#7DD3FC\">WorldSpaceTextBlock</font><br />" +
                "<font size=\"26\" color=\"#C7D7EE\">3D 世界空間テキスト · 立体排版与批量合批</font>";

            _centerSignboard = signGo.AddComponent<WorldSpaceTextBlock>();
            _centerSignboard.textureSizePixels = new Vector2Int(960, 240);
            _centerSignboard.pixelsPerUnit = 145f;
            signGo.SetActive(true);

            var pillarGo = new GameObject("VerticalPillar3D", typeof(RectTransform));
            pillarGo.SetActive(false);
            pillarGo.transform.SetParent(_rigRoot.transform, false);
            pillarGo.transform.localPosition = new Vector3(3.15f, 0.18f, -0.2f);

            var pillarProducer = pillarGo.AddComponent<TextBlockRenderTextureProducer>();
            pillarProducer.richTextParserId = "milestro_rich_text";
            pillarProducer.enableAutoFontSize = false;
            pillarProducer.wrapMode = TextBlockWrapMode.Wrap;
            pillarProducer.textOverflow = TextOverflow.Clip;
            pillarProducer.paragraphStyle.writingMode = WritingMode.VerticalRl;
            pillarProducer.paragraphStyle.textAlign = TextAlign.Center;
            pillarProducer.paragraphStyle.paragraphSpacing = 14f;
            pillarProducer.textStyle.locale = "ja";
            pillarProducer.textStyle.size = 34f;
            pillarProducer.textStyle.textColor = new Color(0.95f, 0.97f, 1f, 1f);
            pillarProducer.textStyle.lineHeight = 1.4f;
            var pillarMargin = new Margin();
            pillarMargin.Left.Value = 20f;
            pillarMargin.Right.Value = 20f;
            pillarMargin.Top.Value = 24f;
            pillarMargin.Bottom.Value = 24f;
            pillarProducer.margin = pillarMargin;
            pillarProducer.content =
                "<span lang=\"ja\">" +
                "<p align=\"Center\"><font size=\"48\" weight=\"700\" color=\"#7DD3FC\"><ruby>立体組版<rt>りったいくみはん</rt></ruby></font></p>" +
                "<p align=\"Center\"><font size=\"26\" color=\"#C7D7EE\"><span style=\"text-combine-upright: all\">3D</span>立体縦書き · <span style=\"text-decoration: overline solid #38BDF8\">世界空間</span></font></p>" +
                "</span>";

            _verticalPillar = pillarGo.AddComponent<WorldSpaceTextBlock>();
            _verticalPillar.textureSizePixels = new Vector2Int(230, 640);
            _verticalPillar.pixelsPerUnit = 145f;
            pillarGo.SetActive(true);

            var batchGo = new GameObject("OrbitLabelBatch");
            batchGo.transform.SetParent(_rigRoot.transform, false);
            batchGo.transform.localPosition = Vector3.zero;
            _labelBatch = batchGo.AddComponent<WorldSpaceTextBatch>();

            var orbitLabels = new WorldSpaceTextLabel[MaxLabelCount];
            var paletteColors = new[]
            {
                new Color(0.49f, 0.83f, 0.99f, 1f),
                new Color(0.68f, 0.76f, 0.88f, 1f),
                new Color(0.53f, 0.94f, 0.67f, 1f),
                new Color(0.77f, 0.71f, 0.99f, 1f)
            };

            var defaultMatResource = Resources.Load<Material>(
                MilestroConfiguration.Configuration.WorldSpaceTextBlock.DefaultMaterialResourcePath);
            if (defaultMatResource != null)
            {
                _sharedLabelMaterial = new Material(defaultMatResource)
                {
                    name = "ShowcaseWorldSpaceLabelSharedMaterial"
                };
            }
            else
            {
                var shader = Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
                _sharedLabelMaterial = new Material(shader)
                {
                    name = "ShowcaseWorldSpaceLabelSharedMaterial"
                };
            }

            if (_sharedLabelMaterial.HasProperty("_Color"))
            {
                _sharedLabelMaterial.color = Color.white;
            }

            for (var i = 0; i < MaxLabelCount; ++i)
            {
                var lblGo = new GameObject($"OrbitLabel_{i:000}", typeof(RectTransform));
                lblGo.SetActive(false);
                lblGo.transform.SetParent(batchGo.transform, false);

                var label = lblGo.AddComponent<WorldSpaceTextLabel>();
                label.material = _sharedLabelMaterial;
                label.fontSize = 28f;
                label.fontWeight = FontWeight.Medium;
                label.color = paletteColors[i % paletteColors.Length];
                label.textureSizePixels = new Vector2Int(240, 48);
                label.pixelsPerUnit = 145f;
                label.horizontalAlign = TextLabelHorizontalAlign.Center;
                label.verticalAlign = TextLabelVerticalAlign.Center;
                label.PrepareTextUtf8NoAlloc(32);

                orbitLabels[i] = label;
            }

            _ticker = _rigRoot.AddComponent<WorldSpaceRigTicker>();
            _ticker.Initialize(
                _rigCamera,
                _centerSignboard.transform,
                _verticalPillar.transform,
                orbitLabels);

            _rigRoot.SetActive(false);
        }

        public override void BuildInspector(RectTransform inspectorContainer, ShowcaseUIFactory ui)
        {
            var sectionBody = ui.CreateInspectorSection(inspectorContainer, "insp.world");
            if (sectionBody.parent != null)
            {
                var titleTransform = sectionBody.parent.Find("SectionTitle");
                if (titleTransform != null)
                {
                    _inspectorSectionTitle = titleTransform.GetComponent<TextBlock>();
                }
            }

            var countSlider = ui.CreateInspectorSlider(
                sectionBody,
                "insp.worldCount",
                MinLabelCount,
                MaxLabelCount,
                _activeLabelCount,
                v => $"{Mathf.RoundToInt(v)}",
                v =>
                {
                    _activeLabelCount = Mathf.Clamp(Mathf.RoundToInt(v), MinLabelCount, MaxLabelCount);
                    ApplyRigSettings();
                },
                wholeNumbers: true);
            _countSliderLabel = FindSliderNameLabel(countSlider);

            var batchToggle = ui.CreateInspectorToggle(
                sectionBody,
                "insp.worldBatch",
                _batchingEnabled,
                isOn =>
                {
                    _batchingEnabled = isOn;
                    ApplyRigSettings();
                });
            if (batchToggle.transform.parent != null)
            {
                var lbl = batchToggle.transform.parent.Find("Label");
                if (lbl != null) _batchToggleLabel = lbl.GetComponent<TextLabel>();
            }

            var speedSlider = ui.CreateInspectorSlider(
                sectionBody,
                "insp.worldSpeed",
                0f,
                2.5f,
                _orbitSpeed,
                v => $"{v:0.0}x",
                v =>
                {
                    _orbitSpeed = v;
                    if (_ticker != null)
                    {
                        _ticker.OrbitSpeed = _orbitSpeed;
                    }
                });
            _speedSliderLabel = FindSliderNameLabel(speedSlider);
        }

        public override void OnShown()
        {
            base.OnShown();
            if (_rigRoot != null)
            {
                _rigRoot.SetActive(true);
            }

            if (_rigCamera != null)
            {
                _rigCamera.enabled = true;
            }

            ApplyRigSettings();
        }

        public override void OnHidden()
        {
            if (_rigCamera != null)
            {
                _rigCamera.enabled = false;
            }

            if (_rigRoot != null)
            {
                _rigRoot.SetActive(false);
            }

            base.OnHidden();
        }

        public override void RefreshLocalization()
        {
            if (_titleBlock != null) _titleBlock.Text = ShowcaseLocalization.T("page.world.title");
            if (_leadBlock != null) _leadBlock.Text = ShowcaseLocalization.T("page.world.lead");
            if (_inspectorSectionTitle != null) _inspectorSectionTitle.Text = ShowcaseLocalization.T("insp.world");
            if (_countSliderLabel != null) _countSliderLabel.Text = ShowcaseLocalization.T("insp.worldCount");
            if (_batchToggleLabel != null) _batchToggleLabel.Text = ShowcaseLocalization.T("insp.worldBatch");
            if (_speedSliderLabel != null) _speedSliderLabel.Text = ShowcaseLocalization.T("insp.worldSpeed");
        }

        public void Dispose()
        {
            if (_rigCamera != null)
            {
                _rigCamera.targetTexture = null;
            }

            if (_rigRoot != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_rigRoot);
                else UnityEngine.Object.DestroyImmediate(_rigRoot);
                _rigRoot = null;
            }

            if (_sharedLabelMaterial != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_sharedLabelMaterial);
                else UnityEngine.Object.DestroyImmediate(_sharedLabelMaterial);
                _sharedLabelMaterial = null;
            }

            if (_renderTexture != null)
            {
                _renderTexture.Release();
                if (Application.isPlaying) UnityEngine.Object.Destroy(_renderTexture);
                else UnityEngine.Object.DestroyImmediate(_renderTexture);
                _renderTexture = null;
            }
        }

        private void ApplyRigSettings()
        {
            if (_ticker != null)
            {
                _ticker.SetActiveCount(_activeLabelCount);
                _ticker.OrbitSpeed = _orbitSpeed;
            }

            if (_labelBatch != null)
            {
                _labelBatch.enabled = _batchingEnabled;
                if (_batchingEnabled && _rigRoot != null && _rigRoot.activeInHierarchy)
                {
                    _labelBatch.Rebuild();
                }
            }
        }

        private static TextLabel? FindSliderNameLabel(Slider slider)
        {
            if (slider.transform.parent == null) return null;
            var labelRow = slider.transform.parent.Find("LabelRow");
            if (labelRow == null) return null;
            var nameTransform = labelRow.Find("Name");
            return nameTransform != null ? nameTransform.GetComponent<TextLabel>() : null;
        }

        private sealed class WorldSpaceRigTicker : MonoBehaviour
        {
            private Camera _camera = null!;
            private Transform _signboard = null!;
            private Transform? _verticalPillar;
            private WorldSpaceTextLabel[] _labels = Array.Empty<WorldSpaceTextLabel>();

            private readonly byte[] _utf8Buffer = new byte[32];
            private float _phase;
            private int _activeCount;
            private int _updateCursor;

            public float OrbitSpeed { get; set; } = 1.0f;

            public void Initialize(
                Camera cam,
                Transform signboard,
                Transform? verticalPillar,
                WorldSpaceTextLabel[] labels)
            {
                _camera = cam;
                _signboard = signboard;
                _verticalPillar = verticalPillar;
                _labels = labels;
            }

            public void SetActiveCount(int count)
            {
                _activeCount = Mathf.Clamp(count, 0, _labels.Length);
                for (var i = 0; i < _labels.Length; ++i)
                {
                    var shouldBeActive = i < _activeCount;
                    if (_labels[i].gameObject.activeSelf != shouldBeActive)
                    {
                        _labels[i].gameObject.SetActive(shouldBeActive);
                    }

                    if (shouldBeActive)
                    {
                        WriteDynamicLabelUtf8(_labels[i], i, 0);
                    }
                }
            }

            private void Update()
            {
                var dt = Time.unscaledDeltaTime;
                _phase += dt * OrbitSpeed;

                if (_signboard != null)
                {
                    _signboard.localRotation = Quaternion.Euler(
                        Mathf.Sin(_phase * 0.75f) * 5.5f,
                        Mathf.Sin(_phase * 0.50f) * 14f,
                        0f);
                }

                if (_verticalPillar != null)
                {
                    _verticalPillar.localPosition = new Vector3(
                        3.15f,
                        0.18f + Mathf.Sin(_phase * 0.85f) * 0.08f,
                        -0.2f);
                    _verticalPillar.localRotation = Quaternion.Euler(
                        Mathf.Cos(_phase * 0.65f) * 4.5f,
                        -10f + Mathf.Cos(_phase * 0.48f) * 11f,
                        0f);
                }

                var camRot = _camera != null ? _camera.transform.rotation : Quaternion.identity;
                var denom = Mathf.Max(1, _activeCount);

                for (var i = 0; i < _activeCount; ++i)
                {
                    var ring = i % 3;
                    var radius = 3.4f + ring * 1.15f;
                    var angle = (i / (float)denom) * Mathf.PI * 2f + _phase * (0.42f + ring * 0.14f);
                    var y = (ring - 1) * 1.25f + Mathf.Sin(angle * 2f + i * 0.35f) * 0.45f;
                    var x = Mathf.Cos(angle) * radius;
                    var z = Mathf.Sin(angle) * radius * 0.72f;

                    var t = _labels[i].transform;
                    t.localPosition = new Vector3(x, y, z);
                    t.rotation = camRot;
                }

                // Update a rotating slice of labels each frame with zero heap allocations.
                if (_activeCount > 0)
                {
                    var batchUpdates = Mathf.Min(_activeCount, 8);
                    var tick = Mathf.FloorToInt(_phase * 60f);
                    for (var k = 0; k < batchUpdates; ++k)
                    {
                        var idx = (_updateCursor + k) % _activeCount;
                        WriteDynamicLabelUtf8(_labels[idx], idx, tick);
                    }

                    _updateCursor = (_updateCursor + batchUpdates) % _activeCount;
                }
            }

            private void WriteDynamicLabelUtf8(WorldSpaceTextLabel label, int index, int tick)
            {
                // Format: "N001 · 042" directly into _utf8Buffer with 0 B managed allocation.
                var len = 0;
                _utf8Buffer[len++] = (byte)'N';
                var id = index + 1;
                _utf8Buffer[len++] = (byte)('0' + (id / 100) % 10);
                _utf8Buffer[len++] = (byte)('0' + (id / 10) % 10);
                _utf8Buffer[len++] = (byte)('0' + id % 10);
                _utf8Buffer[len++] = (byte)' ';
                _utf8Buffer[len++] = (byte)'|';
                _utf8Buffer[len++] = (byte)' ';
                var val = (tick + index * 17) % 1000;
                if (val < 0) val += 1000;
                _utf8Buffer[len++] = (byte)('0' + (val / 100) % 10);
                _utf8Buffer[len++] = (byte)('0' + (val / 10) % 10);
                _utf8Buffer[len++] = (byte)('0' + val % 10);

                label.SetTextUtf8NoAlloc(_utf8Buffer, 0, len);
            }
        }
    }
}

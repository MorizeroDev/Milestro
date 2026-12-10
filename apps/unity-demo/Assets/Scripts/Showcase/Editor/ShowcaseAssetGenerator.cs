#if UNITY_EDITOR
#nullable enable
using System;
using System.Collections.Generic;
using Milestro.Demo.Showcase.Data;
using Milestro.Model;
using UnityEditor;
using UnityEngine;

namespace Milestro.Demo.Showcase
{
    public static class ShowcaseAssetGenerator
    {
        private const string OutputDir = "Assets/Resources/Demo/StyleDocs";
        private const string CatalogAssetPath = OutputDir + "/StyleCatalog.asset";

        private const string SvgSwordUri =
            "data:image/svg+xml,%3Csvg%20xmlns%3D%22http%3A%2F%2Fwww.w3.org%2F2000%2Fsvg%22%20viewBox%3D%220%200%2024%2024%22%3E%3Cpath%20d%3D%22M22%202L22%206L10%2018L6%2014L18%202Z%22%20fill%3D%22%23e2e8f0%22%2F%3E%3Cpath%20d%3D%22M19%205L8%2016%22%20stroke%3D%22%2394a3b8%22%20stroke-width%3D%221.5%22%2F%3E%3Cpath%20d%3D%22M4%2013L11%2020%22%20stroke%3D%22%23f59e0b%22%20stroke-width%3D%223%22%2F%3E%3Cpath%20d%3D%22M3%2020L7%2016%22%20stroke%3D%22%2378350f%22%20stroke-width%3D%224%22%2F%3E%3Ccircle%20cx%3D%222.5%22%20cy%3D%2221%22%20r%3D%222%22%20fill%3D%22%23fbbf24%22%2F%3E%3C%2Fsvg%3E";

        private const string SvgLandscapeUri =
            "data:image/svg+xml,%3Csvg%20xmlns%3D%22http%3A%2F%2Fwww.w3.org%2F2000%2Fsvg%22%20viewBox%3D%220%200%20160%2096%22%3E%3Crect%20width%3D%22160%22%20height%3D%2296%22%20rx%3D%2212%22%20fill%3D%22%230f172a%22%2F%3E%3Ccircle%20cx%3D%22120%22%20cy%3D%2227%22%20r%3D%2215%22%20fill%3D%22%23fbbf24%22%2F%3E%3Cpath%20d%3D%22M8%2088L52%2034L88%2078L108%2054L152%2088Z%22%20fill%3D%22%2338bdf8%22%2F%3E%3Cpath%20d%3D%22M8%2088L52%2034L67%2056L45%2062L30%2088Z%22%20fill%3D%22%2314b8a6%22%2F%3E%3C%2Fsvg%3E";

        [MenuItem("Milestro/Generate MDN Style Assets")]
        public static void GenerateAssetsMenu()
        {
            GenerateAssetsInternal(exitOnComplete: false);
        }

        public static void GenerateAssetsBatch()
        {
            GenerateAssetsInternal(exitOnComplete: true);
        }

        private static void GenerateAssetsInternal(bool exitOnComplete)
        {
            try
            {
                EnsureFolderHierarchy(OutputDir);

                var definitions = BuildEntryDefinitions();
                var createdAssets = new List<StyleDocEntryAsset>(definitions.Count);

                for (var i = 0; i < definitions.Count; ++i)
                {
                    var def = definitions[i];
                    var assetPath = $"{OutputDir}/{def.PageId}.asset";
                    var asset = UpsertDocEntry(assetPath, def);
                    createdAssets.Add(asset);
                }

                UpsertCatalog(CatalogAssetPath, createdAssets);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log($"[ShowcaseAssetGenerator] Generated {createdAssets.Count} StyleDocEntryAsset files and StyleCatalog.asset under {OutputDir}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ShowcaseAssetGenerator] Failed to generate style assets: {ex}");
                if (exitOnComplete)
                {
                    EditorApplication.Exit(1);
                }
            }
        }

        private static void EnsureFolderHierarchy(string folderPath)
        {
            var segments = folderPath.Split('/');
            var current = segments[0];
            for (var i = 1; i < segments.Length; ++i)
            {
                var next = $"{current}/{segments[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, segments[i]);
                }

                current = next;
            }
        }

        private static StyleDocEntryAsset UpsertDocEntry(string assetPath, EntryDef def)
        {
            var asset = AssetDatabase.LoadAssetAtPath<StyleDocEntryAsset>(assetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<StyleDocEntryAsset>();
                AssetDatabase.CreateAsset(asset, assetPath);
            }

            asset.pageId = def.PageId;
            asset.groupId = def.GroupId;
            asset.navTitle = def.NavTitle;
            asset.eyebrow = def.Eyebrow;
            asset.title = def.Title;
            asset.summary = def.Summary;
            asset.searchKeywords = def.SearchKeywords;
            asset.writingMode = def.WritingMode;
            asset.defaultFontSize = def.DefaultFontSize;
            asset.defaultContainerHeight = def.DefaultContainerHeight;
            asset.presets = def.Presets;

            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void UpsertCatalog(string catalogPath, List<StyleDocEntryAsset> entries)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<StyleCatalogAsset>(catalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<StyleCatalogAsset>();
                AssetDatabase.CreateAsset(catalog, catalogPath);
            }

            catalog.entries = new List<StyleDocEntryAsset>(entries);
            EditorUtility.SetDirty(catalog);
        }

        private static StylePresetEntry Preset(string label, string xml, string note)
        {
            return new StylePresetEntry
            {
                label = label,
                xml = xml,
                note = note
            };
        }

        private sealed class EntryDef
        {
            public string PageId = "";
            public string GroupId = "typography";
            public string NavTitle = "";
            public string Eyebrow = "";
            public string Title = "";
            public string Summary = "";
            public string SearchKeywords = "";
            public WritingMode WritingMode = WritingMode.HorizontalTb;
            public float DefaultFontSize = 24f;
            public float DefaultContainerHeight = 360f;
            public List<StylePresetEntry> Presets = new();
        }

        private static List<EntryDef> BuildEntryDefinitions()
        {
            return new List<EntryDef>
            {
                // =====================================================================
                // Group: typography (8 entries)
                // =====================================================================
                new EntryDef
                {
                    PageId = "inline-emphasis",
                    GroupId = "typography",
                    NavTitle = "Inline Emphasis",
                    Eyebrow = "",
                    Title = "Inline Emphasis, Code & Sub/Superscripts",
                    Summary = "Semantic inline tags for bold, italic, underline, strikethrough, inline code, and nested superscripts/subscripts.",
                    SearchKeywords = "bold strong italic em underline strike del code sub sup nested inline",
                    DefaultFontSize = 24f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "Basic Tags",
                            "<p><b>Bold (&lt;b&gt;)</b> / <strong>Strong (&lt;strong&gt;)</strong> / <i>Italic (&lt;i&gt;)</i> / <em>Emphasis (&lt;em&gt;)</em></p>\n" +
                            "<p><u>Underline (&lt;u&gt;)</u> / <s>Strikethrough (&lt;s&gt;)</s> / <del>Deleted (&lt;del&gt;)</del> / <code>Inline code (&lt;code&gt;)</code></p>",
                            "All semantic inline tags restore inherited style cleanly when closed."),
                        Preset(
                            "Nested Composition",
                            "<p><b><i><u>Bold + italic + underline</u></i></b> / <u><s>Underline + strikethrough</s></u></p>\n" +
                            "<p>Mix <b>bold with <code>inline_code()</code> inside</b> and normal text resumes automatically.</p>",
                            "Styles push onto a stack so nested combinations compose predictably."),
                        Preset(
                            "Subscript & Superscript",
                            "<p>Chemistry: H<sub>2</sub>O, CO<sub>2</sub>, C<sub>6</sub>H<sub>12</sub>O<sub>6</sub></p>\n" +
                            "<p>Mathematics: E = mc<sup>2</sup>, nested superscript x<sup>2<sup>3</sup></sup>, nested subscript a<sub>i<sub>j</sub></sub></p>",
                            "<sub> and <sup> halve the inherited scale and accumulate em offsets when nested.")
                    }
                },
                new EntryDef
                {
                    PageId = "font-size-weight",
                    GroupId = "typography",
                    NavTitle = "Font Size & Weight",
                    Eyebrow = "",
                    Title = "Font Size, Continuous Weight & Variable Axes",
                    Summary = "Control point sizes, continuous numeric font weights from 100 to 1000, and variable font axes via font-variation-settings.",
                    SearchKeywords = "size weight thin light regular medium semibold bold black variable wght wdth font-variation-settings",
                    DefaultFontSize = 24f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "Size Ramp (18–48)",
                            "<p><font size=\"18\">18px</font> / <font size=\"24\">24px (base)</font> / <font size=\"32\">32px</font> / <font size=\"40\">40px</font> / <font size=\"48\">48px</font></p>\n" +
                            "<p><font size=\"28.5\" weight=\"650\" color=\"#38bdf8\">Fractional size 28.5 + weight 650 + color</font></p>",
                            "Explicit <font size=\"...\"> accepts integer and fractional point values."),
                        Preset(
                            "Weight Scale (100–900)",
                            "<p><font weight=\"100\">100 Thin</font> / <font weight=\"200\">200 ExtraLight</font> / <font weight=\"300\">300 Light</font> / <font weight=\"400\">400 Normal</font> / <font weight=\"500\">500 Medium</font></p>\n" +
                            "<p><font weight=\"600\">600 SemiBold</font> / <font weight=\"700\">700 Bold</font> / <font weight=\"800\">800 ExtraBold</font> / <font weight=\"900\">900 Black</font></p>",
                            "Numeric weights accept any integer from 1 to 1000."),
                        Preset(
                            "Variable Font Axes",
                            "<p><span face=\"&quot;Source Han Sans VF&quot;, sans-serif\" style=\"font-variation-settings: 'wght' 200\">wght 200 思源黑体 Light</span> / <span face=\"&quot;Source Han Sans VF&quot;, sans-serif\" style=\"font-variation-settings: 'wght' 500\">wght 500 Medium</span> / <span face=\"&quot;Source Han Sans VF&quot;, sans-serif\" style=\"font-variation-settings: 'wght' 900\">wght 900 Heavy</span></p>\n" +
                            "<p><span style=\"font-variation-settings: 'wght' 700, 'wdth' 85\">Multi-axis ('wght' 700, 'wdth' 85) / <span style=\"font-variation-settings: normal\">normal resets axes</span> / parent again</span></p>",
                            "Axis rendering depends on installed variable fonts; normal clears inherited axes.")
                    }
                },
                new EntryDef
                {
                    PageId = "font-families",
                    GroupId = "typography",
                    NavTitle = "Font Families & Fallback",
                    Eyebrow = "",
                    Title = "Font Families & Multilingual Fallback",
                    Summary = "Select generic CSS families, quoted literal font names, and ordered multilingual fallback chains across Latin, CJK, and Emoji.",
                    SearchKeywords = "font face family system-ui sans-serif serif monospace fallback cjk emoji",
                    DefaultFontSize = 24f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "Generic Families",
                            "<p><font face=\"system-ui\">system-ui · Default UI face</font></p>\n" +
                            "<p><font face=\"sans-serif\">sans-serif · Clean geometric strokes</font></p>\n" +
                            "<p><font face=\"serif\">serif · Editorial contrast</font></p>\n" +
                            "<p><font face=\"monospace\">monospace · 0123456789 == != =&gt;</font></p>",
                            "Bare generic keywords resolve through configured platform font lists."),
                        Preset(
                            "Quoted Literal + Fallback",
                            "<p><font face=\"&quot;Google Sans&quot;, system-ui\">Quoted literal + fallback: Google Sans</font></p>\n" +
                            "<p><span face=\"&quot;Source Han Sans VF&quot;, sans-serif\">Span face: 思源黑体与拉丁字符自然回退</span></p>",
                            "Double-quoted names match literal family names; missing glyphs fall back in order."),
                        Preset(
                            "Multilingual & Emoji Chain",
                            "<p><font face=\"&quot;Google Sans&quot;, &quot;Source Han Sans VF&quot;, &quot;Noto Color Emoji&quot;, system-ui\">Ordered fallback: Hello · 你好 · 日本語 · 한국어 · 😀 🎉 🌈</font></p>\n" +
                            "<p><span lang=\"zh-Hans\">zh-Hans: 骨直令</span> / <span lang=\"zh-Hant\">zh-Hant: 骨直令</span> / <span lang=\"ja\">ja: 骨直令</span></p>",
                            "Combining ordered face fallback with lang selects region-appropriate CJK glyph variants.")
                    }
                },
                new EntryDef
                {
                    PageId = "font-width-slant",
                    GroupId = "typography",
                    NavTitle = "Font Width & Slant",
                    Eyebrow = "",
                    Title = "Font Width & Slant Styles",
                    Summary = "Adjust condensed/expanded font widths and upright, italic, or oblique slant styles on spans.",
                    SearchKeywords = "width condensed expanded slant upright italic oblique stretch",
                    DefaultFontSize = 24f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "Width Spectrum",
                            "<p><span width=\"UltraCondensed\">UltraCondensed</span> / <span width=\"ExtraCondensed\">ExtraCondensed</span> / <span width=\"Condensed\">Condensed</span> / <span width=\"SemiCondensed\">SemiCondensed</span></p>\n" +
                            "<p><span width=\"Normal\">Normal</span> / <span width=\"SemiExpanded\">SemiExpanded</span> / <span width=\"Expanded\">Expanded</span> / <span width=\"UltraExpanded\">UltraExpanded</span></p>",
                            "Width selects matching font stretch styles when available in the font family."),
                        Preset(
                            "Slant Modes",
                            "<p><span slant=\"Upright\">Upright</span> / <span slant=\"Italic\">Italic</span> / <span slant=\"Oblique\">Oblique</span></p>\n" +
                            "<p><i>Italic parent, <span slant=\"Upright\">upright child resets slant</span>, italic resumes automatically.</i></p>",
                            "Use slant=\"Upright\" to cancel italic inheritance inside emphasized blocks."),
                        Preset(
                            "Combined Font Matching",
                            "<p><span face=\"sans-serif\" weight=\"700\" width=\"Condensed\" slant=\"Italic\">sans-serif + 700 + Condensed + Italic</span></p>\n" +
                            "<p><span face=\"serif\" weight=\"600\" width=\"Expanded\" slant=\"Oblique\">serif + 600 + Expanded + Oblique</span></p>",
                            "Family, weight, width, and slant combine into a single Skia font style query.")
                    }
                },
                new EntryDef
                {
                    PageId = "letter-spacing",
                    GroupId = "typography",
                    NavTitle = "Letter Spacing & Scale",
                    Eyebrow = "",
                    Title = "Letter Spacing & Relative Font Scale",
                    Summary = "Fine-tune character tracking with cspace and apply relative size multipliers with fscale.",
                    SearchKeywords = "letter-spacing tracking cspace fscale scale multiplier",
                    DefaultFontSize = 24f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "Tracking (cspace)",
                            "<p><span cspace=\"-1\">cspace = -1 · TIGHT TRACKING</span></p>\n" +
                            "<p><span cspace=\"0\">cspace = 0 · NORMAL TRACKING</span></p>\n" +
                            "<p><span cspace=\"2\">cspace = 2 · SPACED HEADING</span></p>\n" +
                            "<p><span cspace=\"6\">cspace = 6 · WIDE DISPLAY</span></p>",
                            "Negative cspace tightens tracking; positive values open up display headings."),
                        Preset(
                            "Relative Scale (fscale)",
                            "<p><span fscale=\"0.5\">fscale = 0.5</span> / <span fscale=\"0.8\">fscale = 0.8</span> / <span fscale=\"1\">fscale = 1.0</span> / <span fscale=\"1.5\">fscale = 1.5</span></p>\n" +
                            "<p><span fscale=\"1.4\">Outer 1.4x, <span fscale=\"1\">inner resets to 1.0x</span>, outer 1.4x resumes.</span></p>",
                            "fscale multiplies the current font size without hardcoding absolute pixel values."),
                        Preset(
                            "Size × Scale Composition",
                            "<p><font size=\"36\"><span fscale=\"0.75\">Explicit size 36 × fscale 0.75 = 27</span></font></p>\n" +
                            "<p><font size=\"28\" color=\"#7dd3fc\"><span cspace=\"3\" fscale=\"1.1\">TRACKED DISPLAY</span></font></p>",
                            "Combine explicit <font size> with nested fscale and cspace for typographic hierarchy.")
                    }
                },
                new EntryDef
                {
                    PageId = "baseline-shift",
                    GroupId = "typography",
                    NavTitle = "Baseline Shift",
                    Eyebrow = "",
                    Title = "Baseline Shift",
                    Summary = "Raise or lower inline runs in pixels or em units, or compose nested superscripts and subscripts.",
                    SearchKeywords = "baseline voffset voffset-em superscript subscript raise lower",
                    DefaultFontSize = 24f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "Pixel Offset (voffset)",
                            "<p>Baseline / <span voffset=\"10\">voffset = +10 (raised)</span> / Baseline / <span voffset=\"-8\">voffset = -8 (lowered)</span> / Baseline</p>",
                            "Positive voffset shifts text upward; negative values shift downward in text units."),
                        Preset(
                            "Em Offset (voffset-em)",
                            "<p>Baseline / <span voffset-em=\"0.5\">voffset-em = +0.5</span> / Baseline / <span voffset-em=\"-0.25\">voffset-em = -0.25</span></p>\n" +
                            "<p>Manual superscript: x<span fscale=\"0.5\" voffset-em=\"0.5\">2</span> / Manual subscript: H<span fscale=\"0.5\" voffset-em=\"-0.25\">2</span>O</p>",
                            "voffset-em scales proportionally with the font size before fscale is applied."),
                        Preset(
                            "Precedence & Nesting",
                            "<p>Absolute precedence: <span voffset=\"0\" voffset-em=\"0.5\">voffset=\"0\" overrides voffset-em=\"0.5\"</span></p>\n" +
                            "<p>Automatic nested scripts: x<sup>2<sup>3</sup></sup> + a<sub>i<sub>j</sub></sub> = CO<sub>2</sub></p>",
                            "When both attributes appear on the same span, voffset takes precedence over voffset-em.")
                    }
                },
                new EntryDef
                {
                    PageId = "text-transform",
                    GroupId = "typography",
                    NavTitle = "Text Transform",
                    Eyebrow = "",
                    Title = "Case Transformation & Locale Rules",
                    Summary = "Transform text case with lowercase, uppercase, smallcaps, and locale-sensitive ICU casing rules such as Turkish dotted İ.",
                    SearchKeywords = "text-transform lowercase uppercase smallcaps turkish lang casing",
                    DefaultFontSize = 24f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "Case Modes",
                            "<p><span lang=\"en\" style=\"text-transform: lowercase\">LOWERCASE AbCd</span></p>\n" +
                            "<p><span lang=\"de\" style=\"text-transform: uppercase\">uppercase Straße (German ß → SS)</span></p>\n" +
                            "<p><span style=\"text-transform: smallcaps\">Small Caps AbCd Typography</span></p>",
                            "smallcaps scales original lowercase characters to 80% uppercase independently of font smcp."),
                        Preset(
                            "Turkish Locale (lang=\"tr\")",
                            "<p><span lang=\"en\" style=\"text-transform: uppercase\">en: istanbul / izmir</span></p>\n" +
                            "<p><span lang=\"tr\" style=\"text-transform: uppercase\">tr: istanbul / izmir</span></p>\n" +
                            "<p><span lang=\"tr\" style=\"text-transform: uppercase\">istanbul / <span style=\"text-transform: none\">Original AbCd</span> / istanbul</span></p>",
                            "ICU locale rules preserve the dot on uppercase Turkish İ when lang=\"tr\" is active.")
                    }
                },
                new EntryDef
                {
                    PageId = "metric-trim-code",
                    GroupId = "typography",
                    NavTitle = "Text-Box Trim & Code",
                    Eyebrow = "",
                    Title = "Vertical Metric Trimming & Inline Code",
                    Summary = "Trim outer half-leading to exact font metric edges (cap, ex, alphabetic, ideographic) with even leading distribution, and preserve literal casing inside monospace <code> spans.",
                    SearchKeywords = "text-box-trim trim-both trim-start trim-end text-box-edge cap ex alphabetic ideographic leading-distribution even proportional code monospace uppercase",
                    DefaultFontSize = 24f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "Cap / Alphabetic Trim",
                            "<p style=\"text-box-trim: trim-both; text-box-edge: cap alphabetic; --milestro-leading-distribution: even\"><span style=\"background-color: #1e293b\">TRIMMED (cap alphabetic + even): Tight optical alignment for UI buttons &amp; pills</span></p>\n" +
                            "<p style=\"text-box-trim: none\"><span style=\"background-color: #334155\">UNTRIMMED (text-box-trim: none): Retains full ascent/descent &amp; outer half-leading</span></p>",
                            "text-box-trim: trim-both; text-box-edge: cap alphabetic trims outer leading above cap height and below the alphabetic baseline."),
                        Preset(
                            "ex & Ideographic Edges",
                            "<p style=\"text-box-trim: trim-both; text-box-edge: ex alphabetic; --milestro-leading-distribution: even\"><span style=\"background-color: #1e3a5f\">ex alphabetic — trims top edge to lowercase x-height: typography &amp; layout</span></p>\n" +
                            "<p style=\"text-box-trim: trim-both; text-box-edge: ideographic; --milestro-leading-distribution: even\"><span lang=\"ja\" style=\"background-color: #14532d\">ideographic — 東アジア文字の仮想ボディ（em枠）基準で上下の余白を均等に整えます</span></p>",
                            "text-box-edge supports text, cap, ex, and ideographic over-edges paired with text, alphabetic, or ideographic under-edges."),
                        Preset(
                            "Inline <code> Case Protection",
                            "<p>Monospace inline code: Call <code style=\"background-color: #1e293b\">TextBlock.RebuildOutput(false)</code> or <code style=\"background-color: #1e293b\">producer.RefreshInlineImages()</code>.</p>\n" +
                            "<p><span style=\"text-transform: uppercase\">uppercased heading context keeps <code style=\"background-color: #1e293b\">TextBlock.RebuildOutput(false)</code> and <code style=\"background-color: #1e293b\">utf16Offset</code> literal</span>.</p>",
                            "<code> automatically selects monospace and resets text-transform to none so identifiers preserve exact casing inside uppercase blocks.")
                    }
                },

                // =====================================================================
                // Group: effects (4 entries)
                // =====================================================================
                new EntryDef
                {
                    PageId = "text-color",
                    GroupId = "effects",
                    NavTitle = "Text Color & Opacity",
                    Eyebrow = "",
                    Title = "Text Color, Opacity & Perceptual Color Spaces",
                    Summary = "Specify sRGB hex colors with alpha, unsigned RGBA integers, and perceptual CSS Color 4 oklab() / oklch() values.",
                    SearchKeywords = "color hex rgb rgba alpha opacity oklab oklch",
                    DefaultFontSize = 24f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "Hex & Alpha",
                            "<p><font color=\"#f80\">#RGB (#f80)</font> / <font color=\"#38bdf8\">#RRGGBB (#38bdf8)</font></p>\n" +
                            "<p><font color=\"#38bdf880\">#RRGGBBAA (50% alpha)</font> / <font color=\"#f43f5e40\">25% alpha rose</font></p>",
                            "3-digit, 6-digit, and 8-digit hex notations are supported directly on <font color>."),
                        Preset(
                            "OKLab & OKLCH",
                            "<p><font color=\"oklab(0.74 0.12 -0.08)\">oklab(0.74 0.12 -0.08)</font></p>\n" +
                            "<p><font color=\"oklch(75% 0.16 240)\">oklch(75% 0.16 240)</font> / <font color=\"oklch(75% 0.16 150)\">oklch(75% 0.16 150)</font> / <font color=\"oklch(75% 0.16 45)\">oklch(75% 0.16 45)</font></p>\n" +
                            "<p><font color=\"oklch(75% 0.16 250 / 50%)\">OKLCH with 50% alpha</font></p>",
                            "OKLCH keeps perceived lightness consistent across hues while supporting slash alpha."),
                        Preset(
                            "RGBA Integer & Nesting",
                            "<p><font color=\"4286578943\">Unsigned RGBA integer (0xFF8000FF)</font></p>\n" +
                            "<p><font color=\"#7dd3fc\">Outer cyan, <font color=\"#fbbf24\">inner amber</font>, outer cyan returns.</font></p>",
                            "Nested <font color> tags restore the parent text color when closed.")
                    }
                },
                new EntryDef
                {
                    PageId = "text-background",
                    GroupId = "effects",
                    NavTitle = "Text Backgrounds",
                    Eyebrow = "",
                    Title = "Text Backgrounds & Highlight Spans",
                    Summary = "Highlight inline spans with semantic <mark> tags, translucent background-color CSS, and nested transparency overrides.",
                    SearchKeywords = "mark background-color highlight translucent transparent",
                    DefaultFontSize = 24f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "Mark & Custom Colors",
                            "<p><mark><font color=\"#172554\">Default &lt;mark&gt; highlight</font></mark></p>\n" +
                            "<p><mark style=\"background-color: #3366ff80\">Translucent blue mark</mark> / <span style=\"background-color: #14532d\">Forest green span</span></p>",
                            "<mark> provides a default highlight fill that can be customized via background-color."),
                        Preset(
                            "Nested Transparency",
                            "<p><span style=\"background-color: #7c2d12\">Inherited background / <span style=\"background-color: transparent\">transparent child clears fill</span> / inherited again</span></p>\n" +
                            "<p><span style=\"background-color: #1e3a5f\">Outer blue <span style=\"background-color: #be123c\">inner crimson</span> outer blue</span></p>",
                            "Set background-color: transparent on a nested span to punch out the parent fill.")
                    }
                },
                new EntryDef
                {
                    PageId = "text-decoration",
                    GroupId = "effects",
                    NavTitle = "Text Decoration",
                    Eyebrow = "",
                    Title = "Underlines, Overlines & Decoration Styles",
                    Summary = "Render solid, double, dotted, dashed, and wavy underlines, overlines, and strikethroughs with custom colors and thickness.",
                    SearchKeywords = "text-decoration underline overline line-through solid double dotted dashed wavy thickness",
                    DefaultFontSize = 24f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "Line Styles",
                            "<p><span style=\"text-decoration: underline solid #38bdf8\">Solid underline</span> / <span style=\"text-decoration: underline double #fbbf24\">Double underline</span></p>\n" +
                            "<p><span style=\"text-decoration: underline dotted #34d399\">Dotted underline</span> / <span style=\"text-decoration: underline dashed #a78bfa\">Dashed underline</span> / <span style=\"text-decoration: underline wavy #f43f5e\">Wavy underline</span></p>",
                            "Shorthand text-decoration accepts line, style, color, and thickness in any standard order."),
                        Preset(
                            "Overline & Longhands",
                            "<p><span style=\"text-decoration: overline solid #38bdf8\">Overline solid</span></p>\n" +
                            "<p><span style=\"text-decoration-line: underline overline; text-decoration-style: solid; text-decoration-color: #f59e0b; text-decoration-thickness: 2\">Longhand underline + overline (2x thickness)</span></p>",
                            "Combine multiple decoration lines with longhand properties for precise control."),
                        Preset(
                            "Wavy Strikethrough",
                            "<p><span style=\"text-decoration: line-through wavy rgb(248, 113, 113) 150%\">Wavy strikethrough (150% thickness, rgb)</span></p>\n" +
                            "<p><span style=\"text-decoration: underline wavy #38bdf8 180%\">Thick wavy accent (180%)</span></p>",
                            "Thickness accepts numeric multipliers (e.g. 2) or percentages (e.g. 150%).")
                    }
                },
                new EntryDef
                {
                    PageId = "text-stroke-shadow",
                    GroupId = "effects",
                    NavTitle = "Text Stroke & Shadow",
                    Eyebrow = "",
                    Title = "Text Outlines, Drop Shadows & Glow",
                    Summary = "Style outlines with -webkit-text-stroke / --milestro-text-stroke and multi-layer text-shadow effects.",
                    SearchKeywords = "stroke outline -webkit-text-stroke --milestro-text-stroke text-shadow glow shadow",
                    DefaultFontSize = 26f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "Text Stroke",
                            "<p><span style=\"-webkit-text-stroke: 2px #ef4444\">Red outline (-webkit-text-stroke)</span></p>\n" +
                            "<p><span style=\"--milestro-text-stroke: 3px #0284c7\">Blue outline (--milestro-text-stroke)</span></p>\n" +
                            "<p><span style=\"-webkit-text-stroke: 2px #f59e0b\">Parent outline / <span style=\"-webkit-text-stroke: none\">none clears outline</span> / parent again</span></p>",
                            "Use -webkit-text-stroke: none on a child span to clear an inherited stroke."),
                        Preset(
                            "Shadows & Glow",
                            "<p><span style=\"text-shadow: 2px 2px 4px rgba(0, 0, 0, 0.85)\">Drop shadow (rgba)</span></p>\n" +
                            "<p><span style=\"text-shadow: 0px 0px 8px #38bdf8\">Cyan glow (zero offset)</span></p>\n" +
                            "<p><span style=\"text-shadow: 0px 0px 8px #a855f7, 2px 2px 0px #0f172a\">Layered glow + hard shadow</span></p>",
                            "Multiple shadows can be comma-separated; zero offset produces a soft neon glow."),
                        Preset(
                            "Stroke + Glow Combo",
                            "<p><font size=\"34\" weight=\"700\"><span style=\"-webkit-text-stroke: 2px #0f172a; text-shadow: 0px 0px 10px #fbbf24\">Outline + Golden Glow</span></font></p>\n" +
                            "<p><span style=\"text-shadow: 2px 2px 4px #000\">Parent shadow / <span style=\"text-shadow: none\">none clears shadow</span></span></p>",
                            "Outlines and shadows compose cleanly for game HUD titles and subtitles.")
                    }
                },

                // =====================================================================
                // Group: paragraph (8 entries)
                // =====================================================================
                new EntryDef
                {
                    PageId = "alignment",
                    GroupId = "paragraph",
                    NavTitle = "Alignment & Line Breaks",
                    Eyebrow = "",
                    Title = "Paragraph Alignment & Hard Line Breaks",
                    Summary = "Compare explicit <br/> line breaks with Left, Center, Right, Justify, Start, and End paragraph alignments.",
                    SearchKeywords = "align alignment br line break left center right justify start end",
                    DefaultFontSize = 22f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "Physical Alignments",
                            "<p align=\"Left\">Left: aligned to the left edge.</p>\n" +
                            "<p align=\"Center\">Center: centered within the paragraph box.</p>\n" +
                            "<p align=\"Right\">Right: aligned to the right edge.</p>",
                            "Per-paragraph align attributes override the component default alignment."),
                        Preset(
                            "Justify & Line Breaks",
                            "<p>First line inside one paragraph.<br/>Second line after &lt;br/&gt;.<br/>Third line in the same paragraph.</p>\n" +
                            "<p align=\"Justify\">Justify: this longer paragraph demonstrates automatic line wrapping and justified spacing across the available container width while the final line retains natural ending alignment.</p>",
                            "<br/> forces a hard line break without starting a new paragraph margin."),
                        Preset(
                            "Logical Start & End",
                            "<p align=\"Start\" dir=\"Ltr\">Start (Ltr): follows the logical start of the writing direction.</p>\n" +
                            "<p align=\"End\" dir=\"Ltr\">End (Ltr): follows the logical end of the writing direction.</p>",
                            "Logical Start/End automatically adapt when paragraph direction switches between LTR and RTL.")
                    }
                },
                new EntryDef
                {
                    PageId = "bidi-direction",
                    GroupId = "paragraph",
                    NavTitle = "BiDi & Direction",
                    Eyebrow = "",
                    Title = "Bidirectional Text Layout",
                    Summary = "Mix Left-to-Right and Right-to-Left scripts such as Arabic, Hebrew, and English using ICU BiDi ordering.",
                    SearchKeywords = "bidi rtl ltr direction arabic hebrew multilingual",
                    DefaultFontSize = 24f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "LTR with Embedded RTL",
                            "<p dir=\"Ltr\" align=\"Start\">Ltr + Start: English 123 · <span lang=\"ar\">مرحبا بالعالم</span> · English resumes naturally.</p>\n" +
                            "<p dir=\"Ltr\" align=\"Start\">Order #2026: <span lang=\"he\">שלום עולם</span> (Hebrew) and <span lang=\"ar\">العربية</span> (Arabic).</p>",
                            "ICU BiDi resolves embedded RTL runs cleanly inside an LTR base paragraph."),
                        Preset(
                            "RTL Paragraphs",
                            "<p dir=\"Rtl\" align=\"Start\"><span lang=\"ar\">من اليمين إلى اليسار: مرحباً بالعالم ١٢٣</span> / Rtl + Start</p>\n" +
                            "<p dir=\"Rtl\" align=\"End\"><span lang=\"ar\">محاذاة نهاية الفقرة: مرحباً بالعالم</span> / Rtl + End</p>",
                            "In dir=\"Rtl\", align=\"Start\" anchors to the right edge and align=\"End\" anchors to the left."),
                        Preset(
                            "Mixed Script RTL",
                            "<p dir=\"Rtl\" align=\"Right\"><span lang=\"he\">שלום עולם</span> / <span lang=\"ar\">العربية</span> / English 2026 / Mixed scripts in one paragraph.</p>",
                            "Numerals and Latin words preserve internal LTR reading order within RTL paragraphs.")
                    }
                },
                new EntryDef
                {
                    PageId = "first-line-indent",
                    GroupId = "paragraph",
                    NavTitle = "First-Line Indent",
                    Eyebrow = "",
                    Title = "First-Line & Hanging Indentation",
                    Summary = "Indent the opening line of a paragraph in pixels, percentages of container width, or negative hanging em units.",
                    SearchKeywords = "text-indent indent hanging first-line px em percent",
                    DefaultFontSize = 22f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "Zero vs 64px",
                            "<p style=\"text-indent: 0\">text-indent: 0 — the first line starts flush with the normal paragraph edge, matching all wrapped lines below it.</p>\n" +
                            "<p style=\"text-indent: 64px\">text-indent: 64px — the first line starts 64 text units inward while subsequent wrapped lines return to the left edge for classic editorial indentation.</p>",
                            "Only the first line of each paragraph receives text-indent."),
                        Preset(
                            "Percentage Indent (10%)",
                            "<p style=\"text-indent: 10%\">text-indent: 10% — scales dynamically with the paragraph layout width so indentation stays proportional across narrow cards and wide viewports.</p>",
                            "Percentage values resolve against the paragraph container width."),
                        Preset(
                            "Hanging Indent (-3em)",
                            "<p style=\"margin-left: 3em; text-indent: -3em\">text-indent: -3em — paired with margin-left: 3em, a negative indent pulls the first line outward to create a clean hanging bibliography or list item.</p>",
                            "Pair negative text-indent with positive margin-left to keep hanging text inside the viewport.")
                    }
                },
                new EntryDef
                {
                    PageId = "paragraph-margins",
                    GroupId = "paragraph",
                    NavTitle = "Paragraph Margins",
                    Eyebrow = "",
                    Title = "Paragraph Margins & Margin Collapsing",
                    Summary = "Apply four-sided CSS margins in px, em, and %, and inspect vertical margin collapsing between adjacent paragraphs.",
                    SearchKeywords = "margin margin-top margin-bottom margin-left margin-right collapse em percent",
                    DefaultFontSize = 22f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "Four-Sided Shorthand",
                            "<p style=\"margin: 12px 48px 16px 64px\">margin: 12px 48px 16px 64px — top 12, right 48, bottom 16, left 64. Horizontal insets apply to every wrapped line.</p>\n" +
                            "<p style=\"margin: 12px 2em\">margin: 12px 2em — top/bottom 12px and left/right 2em.</p>",
                            "CSS 1-, 2-, 3-, and 4-value margin shorthands work just like the web."),
                        Preset(
                            "Margin Collapse",
                            "<p style=\"margin-top: 0; margin-bottom: 16px\">Paragraph A: margin-bottom = 16px.</p>\n" +
                            "<p style=\"margin-top: 32px; margin-bottom: 16px\">Paragraph B: margin-top = 32px. Adjacent vertical margins collapse to max(16, 32) = 32px.</p>",
                            "Vertical margins between sibling horizontal paragraphs collapse; component paragraphSpacing adds separately."),
                        Preset(
                            "Percentage & Overrides",
                            "<p style=\"margin: 10px; margin-left: 10%; margin-right: 10%\">Later longhands override shorthand: each horizontal inset is 10% of the container width.</p>\n" +
                            "<p style=\"margin-top: 1em; margin-bottom: 0.5em\">Font-relative margins: margin-top: 1em; margin-bottom: 0.5em.</p>",
                            "Horizontal percentage margins resolve against container width; vertical percentages resolve against container height.")
                    }
                },
                new EntryDef
                {
                    PageId = "wrapping-autospace",
                    GroupId = "paragraph",
                    NavTitle = "Wrapping & Autospace",
                    Eyebrow = "",
                    Title = "Line Wrapping, Soft Hyphens & CJK Autospace",
                    Summary = "Control wrapping with white-space: nowrap, discretionary breaks with soft hyphens (&#173;), and CJK-Latin micro-spacing with text-autospace.",
                    SearchKeywords = "white-space nowrap hyphens soft-hyphen autospace text-autospace ideograph",
                    DefaultFontSize = 22f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "white-space: nowrap",
                            "<p>Normal wrapping: Alpha Beta Gamma Delta / Protected phrase: <span style=\"white-space: nowrap\">Alpha Beta Gamma Delta</span>.</p>\n" +
                            "<p><span style=\"white-space: nowrap\">Outer nowrap / <span style=\"white-space: normal\">nested normal wraps again</span> / outer nowrap.</span></p>",
                            "Hard <br/> breaks still take effect inside white-space: nowrap ranges."),
                        Preset(
                            "Soft Hyphens (&#173;)",
                            "<p style=\"hyphens: manual\">hyphens: manual — extra&#173;ordinary, in&#173;ter&#173;na&#173;tion&#173;al&#173;i&#173;za&#173;tion, super&#173;cali&#173;fragi&#173;listic.</p>\n" +
                            "<p style=\"hyphens: none\">hyphens: none — extra&#173;ordinary, in&#173;ter&#173;na&#173;tion&#173;al&#173;i&#173;za&#173;tion.</p>",
                            "Increase Font Size in the Inspector to watch long words hyphenate cleanly at &#173; points."),
                        Preset(
                            "CJK text-autospace",
                            "<p style=\"text-autospace: no-autospace\">no-autospace: 中文abc123中文 / 日本語2026年Version1.0</p>\n" +
                            "<p style=\"text-autospace: normal\">normal (alpha + numeric): 中文abc123中文 / 日本語2026年Version1.0</p>\n" +
                            "<p style=\"text-autospace: ideograph-alpha\">ideograph-alpha only: 中文abc123中文 / 日本語2026年Version1.0</p>\n" +
                            "<p style=\"text-autospace: ideograph-numeric\">ideograph-numeric only: 中文abc123中文 / 日本語2026年Version1.0</p>",
                            "Automatic micro-spacing keeps mixed CJK/Latin/numeric copy legible without manual spaces.")
                    }
                },
                new EntryDef
                {
                    PageId = "phrase-breaking-wrap",
                    GroupId = "paragraph",
                    NavTitle = "Phrase & Balanced Wrap",
                    Eyebrow = "",
                    Title = "Phrase Breaking, Balanced Wrapping & Hanging Punctuation",
                    Summary = "Keep Japanese and Simplified Chinese words intact with word-break: auto-phrase, enforce strict kinsoku with line-break: strict, equalize headings with text-wrap: balance, optimize rag with text-wrap: pretty, and align edges with hanging-punctuation.",
                    SearchKeywords = "budoux word-break auto-phrase line-break strict kinsoku text-wrap text-wrap-style balance pretty knuth-plass hanging-punctuation first allow-end last",
                    DefaultFontSize = 22f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "BudouX & Strict Kinsoku",
                            "<p style=\"word-break: auto-phrase\"><span lang=\"ja\">word-break: auto-phrase (ja) — 今日は天気がいいので静かな公園へ散歩に行きましょう。文節の途中で不自然に改行されにくくなります。</span></p>\n" +
                            "<p style=\"word-break: auto-phrase\"><span lang=\"zh-Hans\">word-break: auto-phrase (zh-Hans) — 智能语义断行可以在缩放窗口宽度时尽量保持中文词组完整，避免把常见双字词拆到两行。</span></p>\n" +
                            "<p style=\"line-break: strict\"><span lang=\"ja\">line-break: strict — 小書き仮名（っ・ゃ・ゅ・ょ）や長音符（ー）の行頭禁則を厳密に適用します。</span></p>",
                            "Drag Font Size in the Inspector to reflow lines and observe BudouX phrase boundaries and strict Japanese kinsoku rules."),
                        Preset(
                            "Balance & Pretty Wrap",
                            "<p align=\"Center\" style=\"text-wrap: balance\"><font color=\"#7dd3fc\" size=\"34\" weight=\"700\">Balanced Multi-Line Display Heading Keeps Wrapped Line Widths Visually Uniform</font></p>\n" +
                            "<p style=\"text-wrap: pretty\">text-wrap: pretty — Knuth-Plass paragraph optimization evaluates line-break candidates across the whole paragraph to reduce raggedness and avoid leaving a single short word on the final line.</p>",
                            "text-wrap: balance equalizes line widths for display titles; text-wrap: pretty runs multi-line Knuth-Plass optimization for body copy."),
                        Preset(
                            "Hanging Punctuation",
                            "<p style=\"hanging-punctuation: first allow-end; margin-left: 28px\"><span lang=\"ja\">「ぶら下げ組版（hanging-punctuation: first allow-end）では、行頭の開き括弧や行末の句読点を揃えて本文の視覚的な端を美しく整えます。」</span></p>\n" +
                            "<p style=\"hanging-punctuation: none; margin-left: 28px\"><span lang=\"ja\">「比較（hanging-punctuation: none）：開き括弧と句読点が通常の段落ボックス内に収まる既定の配置です。」</span></p>",
                            "hanging-punctuation supports none, first, allow-end, and last tokens on paragraph blocks.")
                    }
                },
                new EntryDef
                {
                    PageId = "ellipsis-truncation",
                    GroupId = "paragraph",
                    NavTitle = "Overflow & Ellipsis",
                    Eyebrow = "",
                    Title = "Line Clamping & Ellipsis Placement",
                    Summary = "Truncate single-line or multi-line paragraphs using TextOverflow.Ellipsis, per-block CSS width constraints, and end, start, or ratio-controlled middle ellipsis placement.",
                    SearchKeywords = "ellipsis truncation overflow maxlines singleline width --milestro-ellipsis-position start middle end --milestro-ellipsis-middle-ratio clamp",
                    DefaultFontSize = 22f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "End, Start & Middle",
                            "<p style=\"width: 440px; --milestro-ellipsis-position: end\"><font color=\"#7dd3fc\">end:</font> Assets/Plugins/Milestro/RichTextParser/Css/TextEffectCssParser.cs</p>\n" +
                            "<p style=\"width: 440px; --milestro-ellipsis-position: start\"><font color=\"#fbbf24\">start:</font> Assets/Plugins/Milestro/RichTextParser/Css/TextEffectCssParser.cs</p>\n" +
                            "<p style=\"width: 440px; --milestro-ellipsis-position: middle\"><font color=\"#34d399\">middle:</font> Assets/Plugins/Milestro/RichTextParser/Css/TextEffectCssParser.cs</p>",
                            "With TextOverflow.Ellipsis and Max Lines = 1, --milestro-ellipsis-position selects end, start, or middle truncation per paragraph."),
                        Preset(
                            "Middle Split Ratio",
                            "<p style=\"width: 440px; --milestro-ellipsis-position: middle; --milestro-ellipsis-middle-ratio: 25%\"><font color=\"#7dd3fc\">25%:</font> Milestro_Release_2026_12_Build_f1621d1_Windows_x64.bundle</p>\n" +
                            "<p style=\"width: 440px; --milestro-ellipsis-position: middle; --milestro-ellipsis-middle-ratio: 50%\"><font color=\"#a78bfa\">50%:</font> Milestro_Release_2026_12_Build_f1621d1_Windows_x64.bundle</p>\n" +
                            "<p style=\"width: 440px; --milestro-ellipsis-position: middle; --milestro-ellipsis-middle-ratio: 75%\"><font color=\"#fbbf24\">75%:</font> Milestro_Release_2026_12_Build_f1621d1_Windows_x64.bundle</p>",
                            "--milestro-ellipsis-middle-ratio accepts 0–1 or 0%–100% to control leading vs trailing characters around a middle ellipsis."),
                        Preset(
                            "Multi-Line Clamp (2 Lines)",
                            "<p style=\"width: 520px; --milestro-ellipsis-position: end\">Multi-line clamping with TextOverflow.Ellipsis and maxLines = 2 wraps normally across lines until the line limit is reached, then appends an ellipsis cleanly at the end of the second visible line.</p>\n" +
                            "<p style=\"width: 520px; word-break: auto-phrase\"><span lang=\"ja\">複数行の省略表示（maxLines = 2）：BudouX の文節改行と組み合わせることで、自然な位置で折り返しながら二行目の末尾を三点リーダーで美しく省略できます。</span></p>",
                            "Switch the Max Lines (Ellipsis) chips in the Inspector (1 Line, 2 Lines, 3 Lines, Off) to test clamping interactively.")
                    }
                },
                new EntryDef
                {
                    PageId = "kerning-opentype",
                    GroupId = "paragraph",
                    NavTitle = "Kerning & OpenType",
                    Eyebrow = "",
                    Title = "Pair Kerning & OpenType Feature Tags",
                    Summary = "Toggle font-kerning and OpenType feature tags including ligatures (liga), tabular numerals (tnum), small caps (smcp), fractions (frac), and CJK punctuation compression (chws).",
                    SearchKeywords = "kerning font-kerning opentype font-feature-settings liga tnum pnum smcp frac chws",
                    DefaultFontSize = 24f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "Font Kerning",
                            "<p><span style=\"font-kerning: normal\">normal: AVATAR · To Wa Yo</span></p>\n" +
                            "<p><span style=\"font-kerning: none\">none: AVATAR · To Wa Yo</span></p>\n" +
                            "<p><span style=\"font-kerning: none\">Parent none: AVATAR / <span style=\"font-kerning: normal\">child normal: AVATAR</span> / parent none again: AVATAR</span></p>",
                            "font-kerning controls pair kerning independently of other OpenType features."),
                        Preset(
                            "Ligatures & Numerals",
                            "<p><span style=\"font-feature-settings: 'liga' on\">liga on: office affine ffi fl</span> / <span style=\"font-feature-settings: 'liga' off\">liga off: office affine ffi fl</span></p>\n" +
                            "<p><span style=\"font-feature-settings: 'tnum' 1, 'pnum' 0\">Tabular (tnum): 1111 2222 8888</span> / <span style=\"font-feature-settings: 'pnum' 1, 'tnum' 0\">Proportional (pnum): 1111 2222 8888</span></p>\n" +
                            "<p><span style=\"font-feature-settings: 'smcp' 1\">Small caps (smcp): Typography</span> / <span style=\"font-feature-settings: 'frac' 1\">Fractions (frac): 1/2 3/4 5/8</span></p>",
                            "Feature visibility depends on the glyph tables present in the active font."),
                        Preset(
                            "CJK Compression (chws)",
                            "<p><span style=\"font-feature-settings: 'chws' 1\">chws 1 (on): 「你好」，世界。（测试）</span></p>\n" +
                            "<p><span style=\"font-feature-settings: 'chws' 0\">chws 0 (off): 「你好」，世界。（测试）</span></p>",
                            "Contextual half-width spacing (chws) compresses consecutive full-width CJK punctuation.")
                    }
                },

                // =====================================================================
                // Group: eastasian (2 entries)
                // =====================================================================
                new EntryDef
                {
                    PageId = "ruby-annotations",
                    GroupId = "eastasian",
                    NavTitle = "Ruby Annotations",
                    Eyebrow = "",
                    Title = "Ruby Annotations & Dual-Side Glosses",
                    Summary = "Configure single or dual-side ruby annotations (over + under), per-span styled <rt> runs, alignment, overhang, overflow mode, size, and gap.",
                    SearchKeywords = "ruby rt rp furigana dual-side over under ruby-position ruby-align ruby-overhang milestro-ruby",
                    DefaultFontSize = 24f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "Position & Alignment",
                            "<p>Position: <ruby style=\"ruby-position: over\">東京<rt>とうきょう</rt></ruby> (over) / <ruby style=\"ruby-position: under\">東京<rt>とうきょう</rt></ruby> (under)</p>\n" +
                            "<p>Align: <ruby style=\"ruby-align: start\">Typography<rt>type</rt></ruby> (start) / <ruby style=\"ruby-align: center\">Typography<rt>type</rt></ruby> (center) / <ruby style=\"ruby-align: space-around\">Typography<rt>type</rt></ruby> (space-around) / <ruby style=\"ruby-align: space-between\">Typography<rt>type</rt></ruby> (space-between)</p>",
                            "Default ruby uses position: over, align: space-around, size: 0.5, gap: 2."),
                        Preset(
                            "Overhang & Overflow",
                            "<p>Overhang none: 前<ruby style=\"ruby-overhang: none\">字<rt>ながいよみかた</rt></ruby>後 / Overhang auto: 前<ruby style=\"ruby-overhang: auto\">字<rt>ながいよみかた</rt></ruby>後</p>\n" +
                            "<p>Preserve base: 前<ruby style=\"--milestro-ruby-overflow: preserve-base; ruby-overhang: none\">字<rt>ながいよみかた</rt></ruby>後 / Inline: 前<ruby style=\"--milestro-ruby-overflow: inline; ruby-overhang: none\">字<rt>ながいよみかた</rt></ruby>後</p>",
                            "Control how long ruby annotations interact with neighboring base glyphs."),
                        Preset(
                            "Size, Gap & <rp>",
                            "<p>Size: <ruby style=\"--milestro-ruby-size: 0.5\">漢字<rt>かんじ</rt></ruby> (0.5) / <ruby style=\"--milestro-ruby-size: 0.75\">漢字<rt>かんじ</rt></ruby> (0.75)</p>\n" +
                            "<p>Gap: <ruby style=\"--milestro-ruby-gap: 0\">漢字<rt>かんじ</rt></ruby> (0) / <ruby style=\"--milestro-ruby-gap: 8\">漢字<rt>かんじ</rt></ruby> (8)</p>\n" +
                            "<p>Fallback &lt;rp&gt;: <ruby>漢字<rp>(</rp><rt>かんじ</rt><rp>)</rp></ruby> / Styled base: <ruby><font color=\"#f59e0b\"><b>排版</b></font><rt>typography</rt></ruby></p>",
                            "<rp> fallback parentheses are accepted by the parser and omitted during ruby rendering."),
                        Preset(
                            "Dual-Side & Styled Ruby",
                            "<p>Dual-side (over + under): <ruby>東京<rt>とうきょう</rt><rt><font color=\"#94a3b8\">Tokyo</font></rt></ruby> / <ruby>漢字<rt>かんじ</rt><rt><font color=\"#38bdf8\">Hanzi</font></rt></ruby> / <ruby>日本語<rt>にほんご</rt><rt><font color=\"#fbbf24\">Japanese</font></rt></ruby></p>\n" +
                            "<p>Multi-color styled &lt;rt&gt;: <ruby><font color=\"#f59e0b\"><b>漢字</b></font><rt><font color=\"#38bdf8\"><b>かん</b></font><font color=\"#fbbf24\">じ</font></rt></ruby> / <ruby>色彩<rt><font color=\"#34d399\"><b>しき</b></font><font color=\"#a78bfa\"><i>さい</i></font></rt></ruby></p>",
                            "A <ruby> element accepts two <rt> annotations (paired over and under) with per-run color, bold, and italic styling.")
                    }
                },
                new EntryDef
                {
                    PageId = "vertical-tcy",
                    GroupId = "eastasian",
                    NavTitle = "Vertical & Tate-chu-yoko",
                    Eyebrow = "",
                    Title = "Vertical Text Orientation & Tate-chu-yoko",
                    Summary = "Inspect text-orientation, manual & automatic digits tate-chu-yoko, dual-side right/left vertical ruby, and vertical sidemark decorations across VerticalRl and VerticalLr.",
                    SearchKeywords = "vertical vertical-rl vertical-lr text-orientation mixed upright sideways tate-chu-yoko text-combine-upright digits squeeze grow ruby overline wavy double dotted dashed",
                    WritingMode = WritingMode.VerticalRl,
                    DefaultFontSize = 26f,
                    DefaultContainerHeight = 380f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "Text Orientation",
                            "<span lang=\"ja\">" +
                            "<p style=\"text-orientation: mixed\">混在（mixed）：漢字と仮名は直立し、欧文 ABC 123 は時計回りに回転します。</p>\n" +
                            "<p style=\"text-orientation: upright\">直立（upright）：ABC123 が一文字ずつ縦に並びます。<span style=\"text-orientation: mixed\">子では混在 ABC123</span>。</p>\n" +
                            "<p style=\"text-orientation: sideways\">横倒し（sideways）：漢字も ABC123 も時計回りに回転します。<span style=\"text-orientation: upright\">子だけ直立</span>。</p>" +
                            "</span>",
                            "Use the Writing Mode chips in the Inspector to flip column progression between VerticalRl (right-to-left) and VerticalLr (left-to-right)."),
                        Preset(
                            "Tate-chu-yoko Dates",
                            "<span lang=\"ja\">" +
                            "<p>縦中横の日付：<span style=\"text-combine-upright: all\">2026</span>年<span style=\"text-combine-upright: all\">11</span>月<span style=\"text-combine-upright: all\">01</span>日・第<span style=\"text-combine-upright: all\">12</span>回。</p>\n" +
                            "<p>指定のない数字：2026。縦中横で一文字分の高さに収まります。</p>\n" +
                            "<p><ruby>縦中横<rt>たてちゅうよこ</rt></ruby>とルビも自然に共存します。</p>" +
                            "</span>",
                            "text-combine-upright: all sets short runs horizontally inside a single vertical em-box."),
                        Preset(
                            "Squeeze vs Grow",
                            "<span lang=\"ja\">" +
                            "<p>幅を圧縮（squeeze）：<span style=\"text-combine-upright: all; --milestro-text-combine-upright-sizing: squeeze\">2026</span>年・<span style=\"text-combine-upright: all; --milestro-text-combine-upright-sizing: squeeze\">100%</span></p>\n" +
                            "<p>列幅を拡張（grow）：<span style=\"text-combine-upright: all; --milestro-text-combine-upright-sizing: grow\">Milestro</span>・自然な文字幅を保ちます。</p>\n" +
                            "<p>解除の例：<span style=\"text-combine-upright: all\">12<span style=\"text-combine-upright: none\">結合しない</span>34</span></p>" +
                            "</span>",
                            "squeeze compresses wide runs to fit the column width; grow preserves natural glyph width."),
                        Preset(
                            "Auto Digits TCY",
                            "<span lang=\"ja\">" +
                            "<p>既定の digits（2桁まで自動結合）：<span style=\"text-combine-upright: digits\">令和08年12月09日（西暦2026年は4桁なので直立のまま）</span></p>\n" +
                            "<p>digits 4（2〜4桁を自動結合）：<span style=\"text-combine-upright: digits 4\">2026年12月09日・全128頁・第3章</span></p>" +
                            "</span>",
                            "text-combine-upright: digits (default 2) or digits 2..4 automatically combines matching ASCII digit runs without wrapping each number."),
                        Preset(
                            "Dual-Side Vertical Ruby",
                            "<span lang=\"ja\">" +
                            "<p>右側と左側：<ruby style=\"ruby-position: over\">東京<rt>とうきょう</rt></ruby>（over＝列右側）・<ruby style=\"ruby-position: under\">京都<rt>きょうと</rt></ruby>（under＝列左側）</p>\n" +
                            "<p>両側ルビ（右＋左）：<ruby>東京<rt>とうきょう</rt><rt><font color=\"#94a3b8\">TOKYO</font></rt></ruby>・<ruby>縦書き<rt>たてがき</rt><rt><font color=\"#38bdf8\">VERTICAL</font></rt></ruby></p>\n" +
                            "<p>色分けルビ：<ruby><font color=\"#f59e0b\"><b>漢字</b></font><rt><font color=\"#38bdf8\"><b>かん</b></font><font color=\"#fbbf24\">じ</font></rt></ruby></p>" +
                            "</span>",
                            "In vertical writing, dual <rt> tags place the primary reading on the right side of the column and the secondary gloss on the left."),
                        Preset(
                            "Vertical Decorations",
                            "<span lang=\"ja\">" +
                            "<p><span style=\"text-decoration: overline solid #38bdf8\">傍線（overline＝列右側の実線）</span>・<span style=\"text-decoration: overline wavy #f59e0b 2\">太さ二倍の右側波線</span></p>\n" +
                            "<p><span style=\"text-decoration: underline solid #38bdf8\">左側実線</span>・<span style=\"text-decoration: underline double #fbbf24\">二重線（double）</span>・<span style=\"text-decoration: underline dotted #34d399\">点線（dotted）</span></p>\n" +
                            "<p><span style=\"text-decoration: underline dashed #a78bfa\">破線（dashed）</span>・<span style=\"text-decoration: underline wavy #f43f5e\">波線（wavy）</span>・<span style=\"text-decoration: line-through solid #94a3b8\">打ち消し線</span></p>" +
                            "</span>",
                            "Vertical overline renders right-side emphasis sidemarks (傍線), while solid, double, dotted, dashed, and wavy styles work along vertical columns.")
                    }
                },

                // =====================================================================
                // Group: interactive (1 entry)
                // =====================================================================
                new EntryDef
                {
                    PageId = "inline-images",
                    GroupId = "interactive",
                    NavTitle = "Inline Images & SVG",
                    Eyebrow = "",
                    Title = "Inline Vector Images & Layout Placeholders",
                    Summary = "Embed crisp vector SVG icons and banners inline via <img src=\"data:image/svg+xml,...\"/> or reserve geometry with <placeholder/>.",
                    SearchKeywords = "img image svg data-uri inline icon banner placeholder",
                    DefaultFontSize = 24f,
                    Presets = new List<StylePresetEntry>
                    {
                        Preset(
                            "Inline SVG Icon",
                            $"<p>Equipped weapon: <img src=\"{SvgSwordUri}\" width=\"32\" height=\"32\"/> <b>Iron Sword</b> (+42 ATK)</p>\n" +
                            $"<p>Compact badge: <img src=\"{SvgSwordUri}\" width=\"22\" height=\"22\"/> Scales smoothly with inline text and line height.</p>",
                            "SVG Data URIs are rasterized natively by Skia at crisp screen-space resolution."),
                        Preset(
                            "Centered SVG Banner",
                            "<p align=\"Center\"><font color=\"#7dd3fc\" weight=\"600\">Inline Vector Illustration</font></p>\n" +
                            $"<p align=\"Center\"><img src=\"{SvgLandscapeUri}\" width=\"200\" height=\"120\"/></p>\n" +
                            "<p align=\"Center\"><font color=\"#94a3b8\" size=\"16\">160 × 96 viewBox rendered at 200 × 120</font></p>",
                            "Center-aligned paragraphs position standalone inline images cleanly like block figures."),
                        Preset(
                            "Placeholders & Links",
                            "<p>Score: [<placeholder width=\"24\" height=\"24\" key=\"coin-icon\"/>] 1200 / Status: [<placeholder width=\"28\" height=\"28\" key=\"status-icon\"/>] Ready</p>\n" +
                            $"<p><a href=\"milestro://action/reward\" id=\"reward-link\"><font color=\"#34d399\"><u>Claim <img src=\"{SvgSwordUri}\" width=\"24\" height=\"24\"/> Reward</u></font></a></p>",
                            "<placeholder/> reserves layout geometry for custom Unity UI widgets without painting pixels.")
                    }
                }
            };
        }
    }
}
#endif

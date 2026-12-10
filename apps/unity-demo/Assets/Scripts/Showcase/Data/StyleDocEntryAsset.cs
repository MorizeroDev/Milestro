#nullable enable
using System;
using System.Collections.Generic;
using Milestro.Model;
using UnityEngine;

namespace Milestro.Demo.Showcase.Data
{
    [Serializable]
    public sealed class StylePresetEntry
    {
        public string label = "";

        [TextArea(3, 12)]
        public string xml = "";

        public string note = "";
    }

    [CreateAssetMenu(menuName = "Milestro/Showcase/Style Doc Entry")]
    public sealed class StyleDocEntryAsset : ScriptableObject
    {
        public string pageId = "";
        public string groupId = "typography";
        public string navTitle = "";
        public string eyebrow = "";
        public string title = "";
        public string summary = "";
        public string searchKeywords = "";
        public WritingMode writingMode = WritingMode.HorizontalTb;
        public float defaultFontSize = 24f;
        public float defaultContainerHeight = 360f;
        public List<StylePresetEntry> presets = new List<StylePresetEntry>();
    }
}

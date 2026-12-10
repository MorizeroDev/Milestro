#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace Milestro.Demo.Showcase.Data
{
    [CreateAssetMenu(menuName = "Milestro/Showcase/Style Catalog")]
    public sealed class StyleCatalogAsset : ScriptableObject
    {
        public List<StyleDocEntryAsset> entries = new List<StyleDocEntryAsset>();
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Milestro.Components.Internal
{
    internal static class TextGlyphPresentationSupport
    {
        internal static void RefreshAncestorRectMasks(Transform origin,
            List<RectMask2D> ancestorRectMasks,
            ref bool ancestorRectMasksDirty,
            bool cacheable)
        {
            if (!ancestorRectMasksDirty)
            {
                return;
            }

            ancestorRectMasks.Clear();
            var parent = origin.parent;
            if (parent != null)
            {
                parent.GetComponentsInParent(true, ancestorRectMasks);
            }

            ancestorRectMasksDirty = !cacheable;
        }

        internal static bool HasSoftRectMask(MaskableGraphic graphic,
            List<RectMask2D> ancestorRectMasks,
            ref bool ancestorRectMasksDirty,
            bool cacheable)
        {
            if (!graphic.maskable)
            {
                return false;
            }

            RefreshAncestorRectMasks(graphic.transform,
                ancestorRectMasks,
                ref ancestorRectMasksDirty,
                cacheable);

            for (var i = 0; i < ancestorRectMasks.Count; ++i)
            {
                var mask = ancestorRectMasks[i];
                if (mask != null && mask.isActiveAndEnabled &&
                    (mask.softness.x != 0 || mask.softness.y != 0))
                {
                    return true;
                }
            }

            return false;
        }

        internal static void PerformAncestorRectMaskClipping(Transform origin,
            List<RectMask2D> ancestorRectMasks,
            ref bool ancestorRectMasksDirty,
            bool cacheable)
        {
            RefreshAncestorRectMasks(origin,
                ancestorRectMasks,
                ref ancestorRectMasksDirty,
                cacheable);

            for (var i = 0; i < ancestorRectMasks.Count; ++i)
            {
                var mask = ancestorRectMasks[i];
                if (mask != null && mask.isActiveAndEnabled)
                {
                    mask.PerformClipping();
                }
            }
        }
    }
}

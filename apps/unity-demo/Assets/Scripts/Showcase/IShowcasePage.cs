#nullable enable
using UnityEngine;
using UnityEngine.UI;

namespace Milestro.Demo.Showcase
{
    public interface IShowcasePage
    {
        string PageId { get; }
        string NavTitleKey { get; }
        string InspectorTag { get; }
        RectTransform Root { get; }

        void Build(RectTransform parent, ShowcaseUIFactory ui);
        void BuildInspector(RectTransform inspectorContainer, ShowcaseUIFactory ui);
        void OnShown();
        void OnHidden();
        void RefreshLocalization();
    }

    public abstract class ShowcasePageBase : IShowcasePage
    {
        public abstract string PageId { get; }
        public abstract string NavTitleKey { get; }
        public abstract string InspectorTag { get; }
        public RectTransform Root { get; protected set; } = null!;

        public abstract void Build(RectTransform parent, ShowcaseUIFactory ui);
        public abstract void BuildInspector(RectTransform inspectorContainer, ShowcaseUIFactory ui);

        public virtual void OnShown()
        {
            if (Root != null)
            {
                Root.gameObject.SetActive(true);
            }
        }

        public virtual void OnHidden()
        {
            if (Root != null)
            {
                Root.gameObject.SetActive(false);
            }
        }

        public virtual void RefreshLocalization()
        {
        }

        protected RectTransform CreatePageRoot(RectTransform parent)
        {
            var go = new GameObject($"Page_{PageId}", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = Vector2.zero;

            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 22f;
            layout.padding = new RectOffset(0, 0, 4, 32);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = go.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Root = rect;
            return rect;
        }
    }
}

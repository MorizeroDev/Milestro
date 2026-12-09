#nullable enable
using System;
using System.Collections.Generic;

namespace Milestro.RichTextParser
{
    /// <summary>
    /// Global registry of custom XML tag handlers consulted by <see cref="XmlRichTextParser"/>
    /// after any per-parse <see cref="RichTextParseContext.CustomTagHandlers"/>.
    /// </summary>
    public static class RichTextTagRegistry
    {
        private static readonly object RegistryGate = new object();
        private static readonly Dictionary<string, IXmlTagHandler> HandlersByTag =
            new Dictionary<string, IXmlTagHandler>(StringComparer.OrdinalIgnoreCase);

        public static event Action? Changed;

        public static int Version { get; private set; }

        public static void Register(IXmlTagHandler handler)
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            if (string.IsNullOrWhiteSpace(handler.TagName))
            {
                throw new ArgumentException("Tag handler TagName must not be empty.", nameof(handler));
            }

            var tagName = handler.TagName.Trim();
            lock (RegistryGate)
            {
                HandlersByTag[tagName] = handler;
            }

            NotifyChanged();
        }

        public static bool Unregister(string tagName)
        {
            if (string.IsNullOrWhiteSpace(tagName))
            {
                return false;
            }

            bool removed;
            lock (RegistryGate)
            {
                removed = HandlersByTag.Remove(tagName.Trim());
            }

            if (removed)
            {
                NotifyChanged();
            }

            return removed;
        }

        public static void Clear()
        {
            bool hadAny;
            lock (RegistryGate)
            {
                hadAny = HandlersByTag.Count > 0;
                HandlersByTag.Clear();
            }

            if (hadAny)
            {
                NotifyChanged();
            }
        }

        public static bool TryGetHandler(string tagName, out IXmlTagHandler? handler)
        {
            handler = null;
            if (string.IsNullOrWhiteSpace(tagName))
            {
                return false;
            }

            lock (RegistryGate)
            {
                return HandlersByTag.TryGetValue(tagName.Trim(), out handler);
            }
        }

        public static IReadOnlyList<IXmlTagHandler> Handlers
        {
            get
            {
                lock (RegistryGate)
                {
                    var snapshot = new List<IXmlTagHandler>(HandlersByTag.Values);
                    snapshot.Sort((left, right) => string.Compare(left.TagName, right.TagName, StringComparison.OrdinalIgnoreCase));
                    return snapshot;
                }
            }
        }

        private static void NotifyChanged()
        {
            unchecked
            {
                Version++;
            }

            Changed?.Invoke();
        }
    }
}

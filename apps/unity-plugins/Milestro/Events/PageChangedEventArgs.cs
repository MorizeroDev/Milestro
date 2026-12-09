using System;
using UnityEngine.Scripting;

namespace Milestro.Events
{
    [Serializable]
    [Preserve]
    public sealed class PageChangedEventArgs
    {
        public PageChangedEventArgs(int currentPage, int pageCount)
        {
            CurrentPage = currentPage;
            PageCount = pageCount;
        }

        public int CurrentPage { get; }
        public int PageCount { get; }
    }
}

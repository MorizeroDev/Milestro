namespace Milestro.Model
{
    /// <summary>
    /// CSS <c>word-break</c> mode, including BudouX phrase segmentation (<see cref="AutoPhrase"/>).
    /// </summary>
    public enum WordBreak
    {
        Normal = 0,
        BreakAll = 1,
        KeepAll = 2,
        AutoPhrase = 3,
    }
}

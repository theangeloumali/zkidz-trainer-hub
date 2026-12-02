namespace Hub.Core;

public sealed record CheatGroup(string Name, IReadOnlyList<CheatDefinition> Cheats);

public static class CheatLayout
{
    /// <summary>Groups in first-seen order, each placed in the column that is shortest so far.</summary>
    public static IReadOnlyList<IReadOnlyList<CheatGroup>> Columns(IReadOnlyList<CheatDefinition> definitions, int columnCount)
    {
        var groups = definitions.GroupBy(definition => definition.Group).Select(group => new CheatGroup(group.Key, group.ToList())).ToList();
        var columns = Enumerable.Range(0, Math.Min(columnCount, groups.Count)).Select(_ => new List<CheatGroup>()).ToList();
        foreach (var group in groups) columns.MinBy(column => column.Sum(placed => placed.Cheats.Count))!.Add(group);
        return columns;
    }
}

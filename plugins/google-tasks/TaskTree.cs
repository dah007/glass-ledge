namespace GlassLedge.Plugins.GoogleTasks;

/// <summary>
/// Turns the flat list the Tasks API returns into the order the widget draws: each top-level task followed
/// by its subtasks, siblings in Google's own order (<see cref="TaskItem.Position"/>), the same order the
/// Google Tasks app shows.
/// </summary>
internal static class TaskTree
{
    /// <summary>
    /// Orders <paramref name="tasks"/> for display.
    /// <para>
    /// With <paramref name="showCompleted"/> off, completed tasks are left out, and so are the subtasks of a
    /// completed parent (Google hides those too). A subtask whose parent isn't in the list at all (it can
    /// happen while a parent is being deleted elsewhere) is shown at the top level rather than lost.
    /// </para>
    /// </summary>
    internal static IReadOnlyList<TaskRowModel> Flatten(IEnumerable<TaskItem> tasks, bool showCompleted)
    {
        ArgumentNullException.ThrowIfNull(tasks);

        var all = tasks.ToList();
        var ids = all.Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
        var children = all
            .Where(t => t.ParentId is not null && ids.Contains(t.ParentId))
            .GroupBy(t => t.ParentId!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => Sorted(g), StringComparer.Ordinal);
        var roots = Sorted(all.Where(t => t.ParentId is null || !ids.Contains(t.ParentId)));

        var rows = new List<TaskRowModel>();
        foreach (var root in roots)
        {
            if (!showCompleted && root.IsCompleted)
            {
                continue;
            }

            rows.Add(new TaskRowModel(root, 0));
            if (children.TryGetValue(root.Id, out var kids))
            {
                rows.AddRange(kids.Where(k => showCompleted || !k.IsCompleted).Select(k => new TaskRowModel(k, 1)));
            }
        }

        return rows;
    }

    /// <summary>How many tasks in the list are still to do. Shown in the header.</summary>
    internal static int CountOpen(IEnumerable<TaskItem> tasks) => tasks.Count(t => !t.IsCompleted);

    private static List<TaskItem> Sorted(IEnumerable<TaskItem> tasks) =>
        tasks.OrderBy(t => t.Position, StringComparer.Ordinal).ThenBy(t => t.Id, StringComparer.Ordinal).ToList();
}

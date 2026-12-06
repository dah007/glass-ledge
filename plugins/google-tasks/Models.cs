namespace GlassLedge.Plugins.GoogleTasks;

/// <summary>One of the person's task lists ("My Tasks" and any others they made).</summary>
/// <param name="Id">Google's id for the list. Opaque; only ever passed back to the API.</param>
/// <param name="Title">The list's name, as shown in Google Tasks.</param>
internal sealed record TaskListInfo(string Id, string Title);

/// <summary>
/// One task, as much of it as the widget shows or edits. Immutable: an edit makes a copy with
/// <c>with</c>, and the copy is what gets sent to Google.
/// </summary>
/// <param name="Id">Google's id for the task.</param>
/// <param name="Title">The task's text. Google allows an empty title; the widget shows those as "(untitled)".</param>
/// <param name="Notes">The free-text details, or null for none.</param>
/// <param name="IsCompleted">True once checked off.</param>
/// <param name="Due">
/// The due date. Google Tasks stores only a date (the time part of its timestamp is always midnight UTC
/// and is documented as discarded), so a <see cref="DateOnly"/> is the honest type.
/// </param>
/// <param name="ParentId">The parent task's id for a subtask, or null for a top-level task.</param>
/// <param name="Position">
/// Google's sort key among siblings: a string that orders correctly when compared ordinally.
/// </param>
internal sealed record TaskItem(
    string Id,
    string Title,
    string? Notes,
    bool IsCompleted,
    DateOnly? Due,
    string? ParentId,
    string Position);

/// <summary>A task placed in the order the widget draws it, with how far it is indented.</summary>
/// <param name="Task">The task.</param>
/// <param name="Depth">0 for a top-level task, 1 for a subtask.</param>
internal sealed record TaskRowModel(TaskItem Task, int Depth);

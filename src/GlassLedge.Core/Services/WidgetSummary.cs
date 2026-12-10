using System.Globalization;
using GlassLedge.Core.Models;

namespace GlassLedge.Core.Services;

/// <summary>
/// The short descriptions the GlassLedge manager window shows for a pane (a widget, in code): its size in words, one line
/// about where it comes from, and its colour. Kept here, away from WPF, so they can be unit tested.
/// </summary>
public static class WidgetSummary
{
    /// <summary>The size as the menus and the manager name it.</summary>
    public static string SizeLabel(WidgetSize size) => size switch
    {
        WidgetSize.Small => "Small",
        WidgetSize.Medium => "Medium",
        WidgetSize.Large => "Large",
        WidgetSize.ExtraLarge => "Extra large",
        _ => size.ToString(),
    };

    /// <summary>The line under a folder widget's name in the list: its folder, size, and whether it's collapsed.</summary>
    public static string Describe(FolderWindowSettings widget)
    {
        ArgumentNullException.ThrowIfNull(widget);

        var line = $"{widget.FolderPath} · {SizeLabel(widget.Size)}";
        return widget.IsCollapsed ? line + " · collapsed" : line;
    }

    /// <summary>The line under a plugin widget's name: which plugin it is, and its size when the plugin has sizes.</summary>
    public static string DescribePlugin(string pluginName, WidgetSize? size)
    {
        var line = $"{pluginName} plugin";
        return size is { } chosen ? $"{line} · {SizeLabel(chosen)}" : line;
    }

    /// <summary>
    /// The line under the manager's "Panes" heading, e.g. "3 folder panes · 1 plugin pane", saying so
    /// when every pane is hidden from the desktop.
    /// </summary>
    public static string CountLine(int folderWidgets, int pluginWidgets, bool hidden)
    {
        if (folderWidgets + pluginWidgets == 0)
        {
            return "No panes yet";
        }

        var parts = new List<string>();
        if (folderWidgets > 0)
        {
            parts.Add(folderWidgets == 1 ? "1 folder pane" : $"{folderWidgets} folder panes");
        }

        if (pluginWidgets > 0)
        {
            parts.Add(pluginWidgets == 1 ? "1 plugin pane" : $"{pluginWidgets} plugin panes");
        }

        if (hidden)
        {
            parts.Add("all hidden");
        }

        return string.Join(" · ", parts);
    }

    /// <summary>
    /// The widget's colour in words: "Glass, follows Windows" for no custom colour (or one that can't be read,
    /// which the widget treats the same way), otherwise the colour and how opaque its glass is, e.g. "#2B3080 at 72%".
    /// </summary>
    public static string DescribeColor(string? backgroundColor)
    {
        if (!ColorMath.TryParseHex(backgroundColor, out var argb, out _))
        {
            return "Glass, follows Windows";
        }

        var percent = (int)Math.Round((argb >> 24) * 100 / 255.0);
        return string.Create(CultureInfo.InvariantCulture, $"{ColorMath.ToRgbHex(argb)} at {percent}%");
    }
}

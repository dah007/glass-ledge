namespace GlassLedge.PluginSdk;

/// <summary>Facts about this version of the plugin contract.</summary>
public static class PluginApiInfo
{
    /// <summary>
    /// The contract's version: what a plugin puts in <c>apiVersion</c> in plugin.json, and what GlassLedge's
    /// GraphQL <c>apiVersion</c> field returns. Version 2 is the GraphQL API with plugins as separate programs.
    /// </summary>
    public const int Version = 2;

    /// <summary>Environment variable holding the GraphQL endpoint, for example <c>http://127.0.0.1:51234/graphql</c>.</summary>
    public const string ApiUrlVariable = "GLASSLEDGE_API_URL";

    /// <summary>Environment variable holding this widget's secret token. Send it as <c>Authorization: Bearer &lt;token&gt;</c>.</summary>
    public const string TokenVariable = "GLASSLEDGE_TOKEN";

    /// <summary>Environment variable holding the id of the widget this copy of the program draws.</summary>
    public const string WidgetIdVariable = "GLASSLEDGE_WIDGET_ID";

    /// <summary>Environment variable holding the plugin's id from plugin.json.</summary>
    public const string PluginIdVariable = "GLASSLEDGE_PLUGIN_ID";
}

using System.Text.Json;
using System.Text.RegularExpressions;
using GlassLedge.Core.Models;

namespace GlassLedge.Core.Services;

/// <summary>The outcome of reading a plugin.json: a manifest, or every reason it was refused.</summary>
public sealed record PluginManifestResult(PluginManifest? Manifest, IReadOnlyList<string> Errors)
{
    public bool IsValid => Manifest is not null;
}

/// <summary>
/// Reads and checks plugin.json. Comments and trailing commas are allowed. Nothing here starts the plugin, so
/// it is safe to call for plugins that are switched off. All the rules are listed in docs/plugins/manifest.md.
/// </summary>
public static partial class PluginManifestReader
{
    /// <summary>
    /// The plugin contract this version of GlassLedge understands: version 2, a separate program that talks
    /// to GlassLedge over its GraphQL API (docs/plugins/graphql-api.md).
    /// </summary>
    public const int SupportedApiVersion = 2;

    /// <summary>
    /// The oldest contract still loaded. Version 1 (a .dll loaded into GlassLedge's own process) was dropped
    /// when plugins became separate programs, so a version 1 plugin is refused with a plain explanation.
    /// </summary>
    public const int MinimumApiVersion = 2;

    /// <summary>The file a plugin folder must contain.</summary>
    public const string FileName = "plugin.json";

    public const double MinWidth = 120;
    public const double MaxWidth = 1000;
    public const double MinHeight = 24;
    public const double MaxHeight = 420;

    /// <summary>The size used when plugin.json has no "size".</summary>
    public static PluginSize DefaultSize { get; } = new(320, 40);

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex IdPattern();

    public static PluginManifestResult Parse(string json)
    {
        var errors = new List<string>();

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip,
            });
        }
        catch (JsonException ex)
        {
            return new PluginManifestResult(null, [$"{FileName} isn't valid JSON: {ex.Message}"]);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return new PluginManifestResult(null, [$"{FileName} must be a JSON object."]);
            }

            var id = ReadString(root, "id", required: true, errors);
            var name = ReadString(root, "name", required: true, errors);
            var version = ReadString(root, "version", required: true, errors);
            var description = ReadString(root, "description", required: false, errors);
            var author = ReadString(root, "author", required: false, errors);
            var executable = ReadString(root, "executable", required: true, errors);

            if (id is not null && !IdPattern().IsMatch(id))
            {
                errors.Add("\"id\" may only use lower-case letters, digits and single hyphens (for example \"search-box\").");
            }

            if (executable is not null && !IsPlainExeName(executable))
            {
                errors.Add("\"executable\" must be the name of an .exe file in the plugin's folder, with no path.");
            }

            var apiVersion = 0;
            if (!root.TryGetProperty("apiVersion", out var apiElement) || !apiElement.TryGetInt32(out apiVersion))
            {
                errors.Add("\"apiVersion\" is required and must be a whole number.");
            }
            else if (apiVersion < 1)
            {
                errors.Add("\"apiVersion\" must be 1 or more.");
            }
            else if (apiVersion < MinimumApiVersion)
            {
                errors.Add($"This plugin was written for plugin API version {apiVersion}, which ran inside GlassLedge. GlassLedge now runs plugins as separate programs (API version {SupportedApiVersion}); ask the plugin's author for an update.");
            }
            else if (apiVersion > SupportedApiVersion)
            {
                errors.Add($"This plugin needs plugin API version {apiVersion}, but this GlassLedge understands up to {SupportedApiVersion}. Update GlassLedge.");
            }

            var size = ReadSize(root, errors);
            var chrome = ReadChrome(root, errors);
            var sizes = ReadSizes(root, errors);

            if (errors.Count > 0)
            {
                return new PluginManifestResult(null, errors);
            }

            return new PluginManifestResult(
                new PluginManifest(id!, name!, version!, description, author, apiVersion, executable!, size, chrome, sizes),
                []);
        }
    }

    private static string? ReadString(JsonElement root, string property, bool required, List<string> errors)
    {
        if (!root.TryGetProperty(property, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            if (required)
            {
                errors.Add($"\"{property}\" is required.");
            }

            return null;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            errors.Add($"\"{property}\" must be text.");
            return null;
        }

        var text = element.GetString()?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            if (required)
            {
                errors.Add($"\"{property}\" can't be empty.");
            }

            return null;
        }

        return text;
    }

    private static PluginSize? ReadSizeObject(JsonElement element, string label, List<string> errors)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty("width", out var widthElement) || !widthElement.TryGetDouble(out var width)
            || !element.TryGetProperty("height", out var heightElement) || !heightElement.TryGetDouble(out var height))
        {
            errors.Add($"\"{label}\" must look like {{ \"width\": 320, \"height\": 40 }}.");
            return null;
        }

        if (width < MinWidth || width > MaxWidth)
        {
            errors.Add($"\"{label}.width\" must be between {MinWidth} and {MaxWidth}.");
        }

        if (height < MinHeight || height > MaxHeight)
        {
            errors.Add($"\"{label}.height\" must be between {MinHeight} and {MaxHeight}.");
        }

        return new PluginSize(width, height);
    }

    private static PluginSize? ReadSize(JsonElement root, List<string> errors) =>
        root.TryGetProperty("size", out var element) && element.ValueKind != JsonValueKind.Null
            ? ReadSizeObject(element, "size", errors)
            : null;

    private static readonly (string Key, WidgetSize Tier)[] SizeTiers =
    [
        ("small", WidgetSize.Small),
        ("medium", WidgetSize.Medium),
        ("large", WidgetSize.Large),
        ("extraLarge", WidgetSize.ExtraLarge),
    ];

    private static IReadOnlyDictionary<WidgetSize, PluginSize>? ReadSizes(JsonElement root, List<string> errors)
    {
        if (!root.TryGetProperty("sizes", out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add("\"sizes\" must be an object with any of \"small\", \"medium\", \"large\" and \"extraLarge\".");
            return null;
        }

        // Any subset of the tiers: a tier left out uses GlassLedge's own default (PluginSizes.DefaultTiers).
        var result = new Dictionary<WidgetSize, PluginSize>();
        foreach (var property in element.EnumerateObject())
        {
            var match = Array.FindIndex(SizeTiers, tier => tier.Key == property.Name);
            if (match < 0)
            {
                errors.Add($"\"sizes\" has an unknown tier \"{property.Name}\". Use \"small\", \"medium\", \"large\" or \"extraLarge\".");
                continue;
            }

            var size = ReadSizeObject(property.Value, $"sizes.{property.Name}", errors);
            if (size is not null)
            {
                result[SizeTiers[match].Tier] = size;
            }
        }

        if (result.Count == 0 && errors.Count == 0)
        {
            errors.Add("\"sizes\" must list at least one tier, or be left out.");
        }

        return result;
    }

    private static PluginChrome ReadChrome(JsonElement root, List<string> errors)
    {
        if (!root.TryGetProperty("chrome", out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return PluginChrome.Glass;
        }

        if (element.ValueKind == JsonValueKind.String)
        {
            switch (element.GetString())
            {
                case "glass": return PluginChrome.Glass;
                case "none": return PluginChrome.None;
            }
        }

        errors.Add("\"chrome\" must be \"glass\" or \"none\".");
        return PluginChrome.Glass;
    }

    private static bool IsPlainExeName(string executable) =>
        executable.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
        && executable.IndexOfAny(['/', '\\', ':']) < 0
        && !executable.Contains("..", StringComparison.Ordinal);
}

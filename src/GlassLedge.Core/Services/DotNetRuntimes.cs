using System.Text.Json;

namespace GlassLedge.Core.Services;

/// <summary>A shared .NET runtime ("framework") a program needs, from its <c>.runtimeconfig.json</c>.</summary>
/// <param name="Name">The framework's name, such as <c>Microsoft.WindowsDesktop.App</c>.</param>
/// <param name="Version">The lowest version the program asks for.</param>
/// <param name="RollForward">The program's roll-forward rule (<c>Minor</c> unless it says otherwise).</param>
public sealed record DotNetFramework(string Name, Version Version, string RollForward = DotNetRuntimes.DefaultRollForward)
{
    /// <summary>The name a person knows it by, as on Microsoft's download page.</summary>
    public string DisplayName => DotNetRuntimes.DisplayNameFor(Name, Version);

    /// <summary>Microsoft's link to the newest Windows x64 installer for this runtime's major.minor version.</summary>
    public Uri InstallerUri => DotNetRuntimes.InstallerUriFor(Name, Version);
}

/// <summary>
/// Checks that a .NET program's shared runtimes are installed, before GlassLedge starts it. GlassLedge and its .NET
/// plugins are framework-dependent: they don't carry .NET, they use the copy Windows has. The installer makes sure
/// GlassLedge's own runtimes are there; this catches a plugin that needs one that isn't (a newer .NET, or a
/// machine where .NET was removed), so the person is told what to install instead of seeing the plugin fail.
/// </summary>
/// <remarks>
/// This mirrors the parts of the .NET host's own rules that matter here: a framework is found in
/// <c>&lt;dotnet root&gt;\shared\&lt;name&gt;\&lt;version&gt;</c>, and the version must satisfy the roll-forward rule.
/// A program with no runtimeconfig (not .NET, or self-contained) needs nothing.
/// </remarks>
public static class DotNetRuntimes
{
    /// <summary>The .NET host's default roll-forward rule: same major version, same or newer minor.</summary>
    public const string DefaultRollForward = "Minor";

    /// <summary>The exit code the .NET host returns when a framework the program needs isn't installed (0x80008096).</summary>
    public const int FrameworkMissingExitCode = unchecked((int)0x80008096);

    /// <summary>
    /// The frameworks a program needs, from its runtimeconfig.json text. Empty for a self-contained program
    /// (<c>includedFrameworks</c>) or one that names none. Throws <see cref="JsonException"/> for text that isn't JSON.
    /// </summary>
    public static IReadOnlyList<DotNetFramework> RequiredFrameworks(string runtimeConfigJson)
    {
        ArgumentNullException.ThrowIfNull(runtimeConfigJson);
        using var document = JsonDocument.Parse(runtimeConfigJson, new JsonDocumentOptions
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip,
        });

        if (!document.RootElement.TryGetProperty("runtimeOptions", out var options) || options.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        var rollForward = options.TryGetProperty("rollForward", out var roll) && roll.ValueKind == JsonValueKind.String
            ? roll.GetString()!
            : DefaultRollForward;

        var found = new List<DotNetFramework>();
        if (options.TryGetProperty("framework", out var single))
        {
            AddFramework(single, rollForward, found);
        }

        if (options.TryGetProperty("frameworks", out var many) && many.ValueKind == JsonValueKind.Array)
        {
            foreach (var framework in many.EnumerateArray())
            {
                AddFramework(framework, rollForward, found);
            }
        }

        return found;
    }

    /// <summary>
    /// True when one of <paramref name="installed"/> satisfies <paramref name="required"/> under its roll-forward
    /// rule. Pre-release versions are ignored, as the .NET host ignores them unless asked.
    /// </summary>
    public static bool IsSatisfiedBy(DotNetFramework required, IEnumerable<Version> installed)
    {
        ArgumentNullException.ThrowIfNull(required);
        ArgumentNullException.ThrowIfNull(installed);
        var want = required.Version;
        return installed.Any(have => required.RollForward.ToUpperInvariant() switch
        {
            "DISABLE" => Normalize(have) == Normalize(want),
            "LATESTPATCH" => have.Major == want.Major && have.Minor == want.Minor && Normalize(have) >= Normalize(want),
            "MAJOR" or "LATESTMAJOR" => Normalize(have) >= Normalize(want),
            _ => have.Major == want.Major && Normalize(have) >= Normalize(want), // Minor, LatestMinor
        });
    }

    /// <summary>
    /// The first framework the program needs that none of <paramref name="dotnetRoots"/> has, or null when all are
    /// installed. <paramref name="installedVersions"/> lists the versions of one framework under one root; the
    /// default reads the folders in <c>shared\&lt;name&gt;</c>.
    /// </summary>
    public static DotNetFramework? FirstMissing(
        IEnumerable<DotNetFramework> required,
        IReadOnlyCollection<string> dotnetRoots,
        Func<string, string, IEnumerable<Version>>? installedVersions = null)
    {
        ArgumentNullException.ThrowIfNull(required);
        ArgumentNullException.ThrowIfNull(dotnetRoots);
        installedVersions ??= InstalledVersions;
        return required.FirstOrDefault(framework =>
            !IsSatisfiedBy(framework, dotnetRoots.SelectMany(root => installedVersions(root, framework.Name))));
    }

    /// <summary>
    /// The first framework a program needs that isn't installed, reading <c>&lt;name&gt;.runtimeconfig.json</c> next
    /// to its executable. Null when everything is there, or when there's no runtimeconfig to read (the program
    /// isn't .NET, or carries its own). An unreadable runtimeconfig counts as nothing missing: the .NET host will
    /// report the problem better than a guess here.
    /// </summary>
    public static DotNetFramework? FirstMissingFor(string executablePath, IReadOnlyCollection<string> dotnetRoots)
    {
        ArgumentNullException.ThrowIfNull(executablePath);
        var config = Path.ChangeExtension(executablePath, ".runtimeconfig.json");
        try
        {
            return File.Exists(config) ? FirstMissing(RequiredFrameworks(File.ReadAllText(config)), dotnetRoots) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>The versions of a framework under a .NET root: the version-named folders in <c>shared\&lt;name&gt;</c>.</summary>
    public static IEnumerable<Version> InstalledVersions(string dotnetRoot, string frameworkName)
    {
        var folder = Path.Combine(dotnetRoot, "shared", frameworkName);
        if (!Directory.Exists(folder))
        {
            return [];
        }

        try
        {
            return Directory.EnumerateDirectories(folder)
                .Select(Path.GetFileName)
                .Select(name => Version.TryParse(name, out var version) ? version : null) // "11.0.0-preview.1" doesn't parse: skipped
                .OfType<Version>()
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>The name of a runtime as Microsoft's download page shows it, such as ".NET Desktop Runtime 10.0".</summary>
    public static string DisplayNameFor(string frameworkName, Version version)
    {
        var product = frameworkName switch
        {
            "Microsoft.WindowsDesktop.App" => ".NET Desktop Runtime",
            "Microsoft.AspNetCore.App" => "ASP.NET Core Runtime",
            "Microsoft.NETCore.App" => ".NET Runtime",
            _ => frameworkName,
        };
        return $"{product} {version.Major}.{version.Minor}";
    }

    /// <summary>
    /// Microsoft's permanent link to the newest Windows x64 installer of a runtime, for its major.minor version.
    /// The Desktop Runtime installer also installs the base .NET Runtime. An unknown framework gets the download page.
    /// </summary>
    public static Uri InstallerUriFor(string frameworkName, Version version)
    {
        var channel = $"{version.Major}.{version.Minor}";
        var file = frameworkName switch
        {
            "Microsoft.WindowsDesktop.App" => "windowsdesktop-runtime-win-x64.exe",
            "Microsoft.AspNetCore.App" => "aspnetcore-runtime-win-x64.exe",
            "Microsoft.NETCore.App" => "dotnet-runtime-win-x64.exe",
            _ => null,
        };
        return new Uri(file is null
            ? $"https://dotnet.microsoft.com/download/dotnet/{channel}"
            : $"https://aka.ms/dotnet/{channel}/{file}");
    }

    private static void AddFramework(JsonElement framework, string rollForward, List<DotNetFramework> found)
    {
        if (framework.ValueKind == JsonValueKind.Object
            && framework.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String
            && framework.TryGetProperty("version", out var text) && text.ValueKind == JsonValueKind.String
            && Version.TryParse(text.GetString()!.Split('-')[0], out var version))
        {
            found.Add(new DotNetFramework(name.GetString()!, version, rollForward));
        }
    }

    // Version treats a missing build number as -1, so "10.0" < "10.0.0"; compare on three parts.
    private static Version Normalize(Version version) =>
        new(version.Major, version.Minor, Math.Max(version.Build, 0));
}

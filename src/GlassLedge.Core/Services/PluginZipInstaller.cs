using System.IO.Compression;
using GlassLedge.Core.Models;

namespace GlassLedge.Core.Services;

/// <summary>The outcome of unpacking a plugin .zip: the manifest and its staged folder, or every reason it was refused.</summary>
public sealed record PluginInstallResult(PluginManifest? Manifest, string? StagingFolder, IReadOnlyList<string> Errors)
{
    public bool IsValid => Manifest is not null;
}

/// <summary>
/// Unpacks a plugin .zip into a staging folder under the plugins root and checks it. Nothing here runs plugin
/// code: it only inspects the zip, the files it contains and plugin.json. Moving a valid staged plugin into
/// place is a separate step, so a refused package never leaves a half-installed plugin behind.
/// </summary>
public static class PluginZipInstaller
{
    /// <summary>The folder under the plugins root that holds packages being unpacked or waiting to be installed.</summary>
    public const string StagingFolderName = ".staging";

    /// <summary>
    /// Unpacks <paramref name="zipPath"/> and checks its plugin.json. On success the plugin's files sit directly in
    /// <c>Path.Combine(pluginsRoot, StagingFolderName, manifest.Id)</c>, with any single top-level folder from the zip
    /// stripped away. On failure nothing is left behind in the staging folder.
    /// </summary>
    public static PluginInstallResult ExtractToStaging(string zipPath, string pluginsRoot)
    {
        ZipArchive archive;
        try
        {
            archive = ZipFile.OpenRead(zipPath);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            return Failure($"\"{Path.GetFileName(zipPath)}\" isn't a valid plugin package (couldn't be opened as a zip).");
        }

        using (archive)
        {
            return ExtractFromArchive(archive, pluginsRoot);
        }
    }

    /// <summary>
    /// Moves the staged <paramref name="id"/> folder into <c>pluginsRoot\id</c>, replacing any existing production
    /// copy. Throws <see cref="DirectoryNotFoundException"/> when nothing is staged for that id.
    /// </summary>
    public static void Promote(string pluginsRoot, string id)
    {
        var staged = Path.Combine(pluginsRoot, StagingFolderName, id);
        if (!Directory.Exists(staged))
        {
            throw new DirectoryNotFoundException($"Nothing is staged for plugin \"{id}\".");
        }

        var production = Path.Combine(pluginsRoot, id);
        if (Directory.Exists(production))
        {
            Directory.Delete(production, recursive: true);
        }

        Directory.Move(staged, production);
    }

    /// <summary>
    /// Promotes every plugin waiting in the staging folder, skipping any entry whose name starts with "." (that's
    /// where <see cref="ExtractToStaging"/> keeps its in-progress temp folders; a real plugin id never starts with
    /// "."). A plugin whose files are still locked (typically because it is loaded in the running app) stays staged
    /// and is skipped, so the others still get installed and nothing throws out of here; the next launch tries
    /// again. If the staging folder itself can't be read, this treats it as nothing pending rather than throw.
    /// </summary>
    public static void ApplyPending(string pluginsRoot)
    {
        var stagingRoot = Path.Combine(pluginsRoot, StagingFolderName);
        if (!Directory.Exists(stagingRoot))
        {
            return;
        }

        List<string> folders;
        try
        {
            // Materialize the list first: Promote moves folders out of stagingRoot while we iterate.
            folders = Directory.GetDirectories(stagingRoot).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var folder in folders)
        {
            var name = Path.GetFileName(folder);
            if (name.StartsWith('.'))
            {
                continue;
            }

            try
            {
                Promote(pluginsRoot, name);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Still locked: leave this one staged and carry on with the rest.
            }
        }
    }

    /// <summary>Discards a staged plugin that was never promoted. A no-op when nothing is staged for <paramref name="id"/>.</summary>
    public static void CancelStaged(string pluginsRoot, string id)
    {
        var staged = Path.Combine(pluginsRoot, StagingFolderName, id);
        if (Directory.Exists(staged))
        {
            Directory.Delete(staged, recursive: true);
        }
    }

    private static PluginInstallResult ExtractFromArchive(ZipArchive archive, string pluginsRoot)
    {
        var prefix = FindPluginFolderPrefix(archive, out var findError);
        if (prefix is null)
        {
            return Failure(findError!);
        }

        // Extract into a fresh GUID folder first so a half-written or refused package never touches the final folder.
        // It lives under .staging\.tmp (not directly under .staging) so a leftover from a failed cleanup is never
        // mistaken for a staged plugin: ApplyPending skips any dot-prefixed name, which a real plugin id can't be.
        // GetFullPath matters: the zip-slip check compares against this path, so it must be absolute.
        var tempFolder = Path.GetFullPath(Path.Combine(pluginsRoot, StagingFolderName, ".tmp", Guid.NewGuid().ToString("N")));
        var succeeded = false;
        try
        {
            var extractError = ExtractEntries(archive, prefix, tempFolder);
            if (extractError is not null)
            {
                return Failure(extractError);
            }

            var manifestResult = PluginManifestReader.Parse(File.ReadAllText(Path.Combine(tempFolder, PluginManifestReader.FileName)));
            if (!manifestResult.IsValid)
            {
                return new PluginInstallResult(null, null, manifestResult.Errors);
            }

            var manifest = manifestResult.Manifest!;
            if (!File.Exists(Path.Combine(tempFolder, manifest.Entry)))
            {
                return Failure($"The plugin's entry file \"{manifest.Entry}\" wasn't found in the package.");
            }

            var finalFolder = Path.Combine(pluginsRoot, StagingFolderName, manifest.Id);
            if (Directory.Exists(finalFolder))
            {
                Directory.Delete(finalFolder, recursive: true);
            }

            Directory.Move(tempFolder, finalFolder);
            succeeded = true;
            return new PluginInstallResult(manifest, finalFolder, []);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return Failure($"The plugin package couldn't be unpacked: {ex.Message}");
        }
        finally
        {
            if (!succeeded)
            {
                DeleteQuietly(tempFolder);

                // Keep .staging tidy: drop .tmp once it's empty, rather than leave it sitting next to real
                // staged plugins forever. Non-recursive, so it's a no-op (and throws nothing worth catching
                // beyond what DeleteQuietly's own pattern covers) if another extraction is using it too.
                DeleteIfEmptyQuietly(Path.GetDirectoryName(tempFolder)!);
            }
        }
    }

    /// <summary>
    /// Finds where the plugin's files live in the zip: at the root, or inside exactly one top-level folder. Returns
    /// that folder's path prefix (ending in "/", or "" for the root), or null with <paramref name="error"/> set.
    /// </summary>
    private static string? FindPluginFolderPrefix(ZipArchive archive, out string? error)
    {
        if (archive.Entries.Any(e => NormalizedName(e).Equals(PluginManifestReader.FileName, StringComparison.OrdinalIgnoreCase)))
        {
            error = null;
            return string.Empty;
        }

        var folders = archive.Entries
            .Select(e => NormalizedName(e).Split('/'))
            .Where(parts => parts.Length == 2 && parts[0].Length > 0
                && parts[1].Equals(PluginManifestReader.FileName, StringComparison.OrdinalIgnoreCase))
            .Select(parts => parts[0])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (folders.Count == 1)
        {
            error = null;
            return folders[0] + "/";
        }

        error = folders.Count == 0
            ? $"\"{PluginManifestReader.FileName}\" wasn't found at the root of the package or inside one top-level folder."
            : $"More than one top-level folder in the package contains \"{PluginManifestReader.FileName}\". A package must hold exactly one {PluginManifestReader.FileName}, at the package's root or in one top-level folder.";
        return null;
    }

    /// <summary>
    /// Writes every file under <paramref name="prefix"/> into <paramref name="tempFolder"/>, with the prefix removed.
    /// Returns an error (and stops) if any entry would land outside the temp folder.
    /// </summary>
    private static string? ExtractEntries(ZipArchive archive, string prefix, string tempFolder)
    {
        Directory.CreateDirectory(tempFolder);
        foreach (var entry in archive.Entries)
        {
            // Directory entries end in "/"; they're created implicitly when a file under them is written.
            var name = NormalizedName(entry);
            if (name.EndsWith('/') || !name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var relativePath = name[prefix.Length..];
            var destination = Path.GetFullPath(Path.Combine(tempFolder, relativePath));
            if (!destination.StartsWith(tempFolder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                return $"\"{entry.FullName}\" isn't a safe path inside the plugin package, so the package was refused.";
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            entry.ExtractToFile(destination, overwrite: true);
        }

        return null;
    }

    /// <summary>
    /// The entry's path with "\" treated as "/". Some tools (notably Windows PowerShell 5.1's Compress-Archive) store
    /// backslash separators, which would otherwise hide plugin.json from the layout check.
    /// </summary>
    private static string NormalizedName(ZipArchiveEntry entry) => entry.FullName.Replace('\\', '/');

    private static PluginInstallResult Failure(string error) => new(null, null, [error]);

    /// <summary>
    /// Best-effort cleanup of a temp folder; a leftover one sits under .staging\.tmp, so <see cref="ApplyPending"/>
    /// (which skips dot-prefixed names) never promotes it even if this cleanup fails.
    /// </summary>
    private static void DeleteQuietly(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort: the folder only sits under .staging and is never installed.
        }
    }

    /// <summary>Best-effort, non-recursive delete: only removes <paramref name="folder"/> if it's now empty.</summary>
    private static void DeleteIfEmptyQuietly(string folder)
    {
        try
        {
            if (Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length == 0)
            {
                Directory.Delete(folder);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort: an empty .tmp folder is harmless, and ApplyPending never promotes it anyway.
        }
    }
}

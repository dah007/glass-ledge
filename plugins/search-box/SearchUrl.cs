namespace GlassLedge.Plugins.SearchBox;

/// <summary>The search engine the box sends its query to, picked from the pane's "Search with" menu.</summary>
internal enum SearchProvider
{
    Google,
    Bing,
    Yahoo,
    DuckDuckGo,
}

/// <summary>
/// Turns what someone typed into a web search address. Plain logic with no WPF in it, so it is easy to
/// test (see tests/GlassLedge.Plugins.Tests).
/// </summary>
internal static class SearchUrl
{
    /// <summary>The default engine's address up to the query text (DuckDuckGo, used when no provider is given).</summary>
    internal const string Template = "https://duckduckgo.com/?q=";

    /// <summary>The longest search the box accepts.</summary>
    internal const int MaxLength = 500;

    /// <summary>What the menu and hint call each provider (<see cref="SearchProvider.Yahoo"/> keeps its "!").</summary>
    internal static string DisplayName(SearchProvider provider) => provider == SearchProvider.Yahoo ? "Yahoo!" : provider.ToString();

    /// <summary>Each provider's search address up to the query text. Yahoo's query parameter is "p", not "q".</summary>
    internal static string TemplateFor(SearchProvider provider) => provider switch
    {
        SearchProvider.Google => "https://www.google.com/search?q=",
        SearchProvider.Bing => "https://www.bing.com/search?q=",
        SearchProvider.Yahoo => "https://search.yahoo.com/search?p=",
        _ => Template,
    };

    /// <summary>The address to open for this text with <paramref name="provider"/>, or null when there is
    /// nothing to search for.</summary>
    internal static string? For(string? text, SearchProvider provider = SearchProvider.DuckDuckGo)
    {
        var query = text?.Trim();
        if (string.IsNullOrEmpty(query))
        {
            return null;
        }

        if (query.Length > MaxLength)
        {
            query = query[..MaxLength];
        }

        // Escape so characters like & # ? and spaces can't change what the address means.
        return TemplateFor(provider) + Uri.EscapeDataString(query);
    }
}

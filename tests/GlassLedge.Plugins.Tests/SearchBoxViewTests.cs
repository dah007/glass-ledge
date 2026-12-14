using System.IO;
using System.Windows;
using System.Windows.Controls;
using GlassLedge.Plugins.SearchBox;

namespace GlassLedge.Plugins.Tests;

public sealed class SearchBoxViewTests
{
    [Fact]
    public void Search_OpensTheWebSearchAndClearsTheBox()
    {
        Sta.Run(() =>
        {
            var context = new FakeWidgetContext();
            var view = new SearchBoxView(context);
            view.QueryBox.Text = "hello world";

            view.Search();

            Assert.Equal(SearchUrl.Template + "hello%20world", Assert.Single(context.Opened).AbsoluteUri);
            Assert.Equal("", view.QueryBox.Text);
        });
    }

    [Fact]
    public void Search_WithNothingTypedOpensNothing()
    {
        Sta.Run(() =>
        {
            var context = new FakeWidgetContext();
            var view = new SearchBoxView(context);

            view.Search();

            Assert.Empty(context.Opened);
        });
    }

    [Fact]
    public void ThePlugin_BuildsAnElementThatUsesTheWidgetColours()
    {
        Sta.Run(() =>
        {
            var plugin = new SearchBoxPlugin();

            var body = plugin.CreateBody(new FakeWidgetContext());

            var view = Assert.IsType<SearchBoxView>(body);
            Assert.NotNull(view.QueryBox.Style);
            Assert.NotNull(view.SearchButton.Style);
        });
    }

    [Fact]
    public void TheHint_ShowsOnlyWhileTheBoxIsEmpty()
    {
        Sta.Run(() =>
        {
            var view = new SearchBoxView(new FakeWidgetContext());
            var hint = view.Children.OfType<System.Windows.Controls.TextBlock>().Single();
            Assert.Equal(Visibility.Visible, hint.Visibility);

            view.QueryBox.Text = "x";

            Assert.Equal(Visibility.Collapsed, hint.Visibility);
        });
    }

    [Fact]
    public void TheHint_NamesTheDefaultProvider()
    {
        Sta.Run(() =>
        {
            var view = new SearchBoxView(new FakeWidgetContext());
            var hint = view.Children.OfType<TextBlock>().Single();

            Assert.Equal("Search DuckDuckGo", hint.Text);
        });
    }

    [Fact]
    public void TheMenu_OffersSearchWithTheCurrentProviderChecked()
    {
        Sta.Run(() =>
        {
            var view = new SearchBoxView(new FakeWidgetContext());

            var providerMenu = Assert.Single(view.CreateMenuItems());
            Assert.Equal("Search with", providerMenu.Header);

            var items = providerMenu.Items.OfType<MenuItem>().ToList();
            Assert.Equal(["Google", "Bing", "Yahoo!", "DuckDuckGo"], items.Select(i => (string)i.Header));
            Assert.True(items.Single(i => (string)i.Header == "DuckDuckGo").IsChecked);
            Assert.All(items.Where(i => (string)i.Header != "DuckDuckGo"), i => Assert.False(i.IsChecked));
        });
    }

    [Fact]
    public void PickingAProvider_ChangesTheHintTheSearchAndSavesIt()
    {
        Sta.Run(() =>
        {
            using var dir = new TempFolder();
            var context = new FakeWidgetContext();
            var store = new SearchBoxStore(dir.Path);
            var view = new SearchBoxView(context, store);
            var hint = view.Children.OfType<TextBlock>().Single();

            var googleItem = view.CreateMenuItems().First().Items.OfType<MenuItem>().Single(i => (string)i.Header == "Google");
            googleItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

            Assert.Equal(SearchProvider.Google, view.Settings.Provider);
            Assert.Equal("Search Google", hint.Text);

            view.QueryBox.Text = "cats";
            view.Search();
            Assert.Equal(SearchUrl.TemplateFor(SearchProvider.Google) + "cats", Assert.Single(context.Opened).AbsoluteUri);

            Assert.Equal(SearchProvider.Google, store.Load(context.WidgetId).Provider);
        });
    }

    [Fact]
    public void PickingYahoo_ShowsItsExclamationPointAndUsesItsQueryParameter()
    {
        Sta.Run(() =>
        {
            var context = new FakeWidgetContext();
            var view = new SearchBoxView(context);
            var hint = view.Children.OfType<TextBlock>().Single();

            var yahooItem = view.CreateMenuItems().First().Items.OfType<MenuItem>().Single(i => (string)i.Header == "Yahoo!");
            yahooItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

            Assert.Equal(SearchProvider.Yahoo, view.Settings.Provider);
            Assert.Equal("Search Yahoo!", hint.Text);

            view.QueryBox.Text = "cats";
            view.Search();
            Assert.Equal("https://search.yahoo.com/search?p=cats", Assert.Single(context.Opened).AbsoluteUri);
        });
    }

    private sealed class TempFolder : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "search-box-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}

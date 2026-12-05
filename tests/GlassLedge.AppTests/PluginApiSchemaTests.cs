using System.IO;
using GlassLedge.App.Api;
using HotChocolate.Execution;
using Microsoft.Extensions.DependencyInjection;

namespace GlassLedge.AppTests;

/// <summary>
/// Keeps docs/plugins/graphql-schema.graphql — the schema plugin authors read and generate clients from — the same
/// as the schema GlassLedge actually serves. After a deliberate change, regenerate the file by running this test
/// with GLASSLEDGE_UPDATE_SCHEMA=1, and review the diff.
/// </summary>
public sealed class PluginApiSchemaTests
{
    private const string SchemaFile = "docs/plugins/graphql-schema.graphql";

    [Fact]
    public async Task TheCheckedInSchema_MatchesTheServedSchema()
    {
        var executor = await new ServiceCollection()
            .AddSingleton<IPluginApiHost>(new FakePluginApiHost())
            .AddGraphQLServer()
            .AddPluginApiSchema()
            .BuildRequestExecutorAsync();
        var served = Normalize(executor.Schema.ToString());
        var path = Path.Combine(RepoRoot(), SchemaFile);

        if (Environment.GetEnvironmentVariable("GLASSLEDGE_UPDATE_SCHEMA") == "1")
        {
            File.WriteAllText(path, served);
        }

        Assert.True(File.Exists(path), $"{SchemaFile} is missing. Run this test with GLASSLEDGE_UPDATE_SCHEMA=1 to create it.");
        Assert.Equal(Normalize(File.ReadAllText(path)), served);
    }

    [Fact]
    public async Task TheSchema_HasTheFourBaseOperations()
    {
        var executor = await new ServiceCollection()
            .AddSingleton<IPluginApiHost>(new FakePluginApiHost())
            .AddGraphQLServer()
            .AddPluginApiSchema()
            .BuildRequestExecutorAsync();
        var schema = executor.Schema;

        Assert.Contains(schema.QueryType.Fields, field => field.Name == "menu");
        Assert.Contains(schema.QueryType.Fields, field => field.Name == "sizes");
        Assert.Contains(schema.QueryType.Fields, field => field.Name == "position");
        Assert.Contains(schema.MutationType!.Fields, field => field.Name == "mergeMenu");
        Assert.Contains(schema.SubscriptionType!.Fields, field => field.Name == "widgetEvents");
    }

    private static string Normalize(string text) => text.Replace("\r\n", "\n").TrimEnd() + "\n";

    private static string RepoRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "GlassLedge.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Couldn't find the repository root (GlassLedge.slnx).");
    }
}

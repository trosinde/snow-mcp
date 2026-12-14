using System.Text.Json;
using SnowMcp.Core.Catalog;
using SnowMcp.Core.Session;
using SnowMcp.Core.Tools;

namespace SnowMcp.Tests;

internal static class Fixtures
{
    public static string Dir => Path.Combine(AppContext.BaseDirectory, "Fixtures", "Catalog");

    public static string Read(string name) => File.ReadAllText(Path.Combine(Dir, name));

    public const string Catalog1 = "c0000000000000000000000000000001";
    public const string Catalog2 = "c0000000000000000000000000000002";
    public const string Hardware = "d0000000000000000000000000000001";
    public const string Laptop = "e0000000000000000000000000000001";

    public static SnowSettings Settings(string portal = "sp") =>
        SnowSettings.Empty with { Instance = new Uri("https://snow.example.local/"), PortalPath = portal };

    /// <summary>A fake that answers like the sn_sc API with the fixtures.</summary>
    public static FakeSnowApi Api() => new FakeSnowApi()
        .On($"/api/sn_sc/servicecatalog/catalogs/{Catalog2}/categories", """{"result":[]}""")
        .On($"/api/sn_sc/servicecatalog/catalogs/{Catalog1}/categories", "categories-top.json")
        .On("/api/sn_sc/servicecatalog/catalogs", "catalogs.json")
        .On($"/api/sn_sc/servicecatalog/categories/{Hardware}", "category.json")
        .On($"/api/sn_sc/servicecatalog/items/{Laptop}", "item-detail.json")
        .On("/api/sn_sc/servicecatalog/items?", "items-search.json");
}

internal sealed class FakeSnowApi : ISnowApi
{
    private readonly List<(string Prefix, int Status, string Body)> _routes = [];

    public List<string> Calls { get; } = [];

    public List<(string Path, string Body)> Posts { get; } = [];

    /// <summary>Thrown by the next POST instead of an answer.</summary>
    public Exception? PostFailure { get; set; }

    public SessionException? Failure { get; set; }

    /// <param name="bodyOrFixture">A fixture file name ending in <c>.json</c>, or the body itself.</param>
    public FakeSnowApi On(string prefix, string bodyOrFixture, int status = 200)
    {
        var body = bodyOrFixture.EndsWith(".json", StringComparison.Ordinal) ? Fixtures.Read(bodyOrFixture) : bodyOrFixture;
        // A later route for the same prefix replaces the earlier one.
        _routes.RemoveAll(r => r.Prefix == prefix);
        _routes.Add((prefix, status, body));
        return this;
    }

    public Task<SnowApiResponse> GetAsync(string pathAndQuery, CancellationToken cancellationToken)
    {
        lock (Calls)
        {
            Calls.Add(pathAndQuery);
        }

        if (Failure is not null)
        {
            throw Failure;
        }

        // Longest matching prefix wins, so specific routes beat general ones.
        var route = _routes.Where(r => pathAndQuery.StartsWith(r.Prefix, StringComparison.Ordinal)).OrderByDescending(r => r.Prefix.Length).FirstOrDefault();
        return Task.FromResult(route.Prefix is null
            ? new SnowApiResponse(404, "application/json", """{"error":{"message":"No Record found"}}""")
            : new SnowApiResponse(route.Status, "application/json", route.Body));
    }

    public Task<SnowApiResponse> PostAsync(string path, string jsonBody, CancellationToken cancellationToken)
    {
        lock (Calls)
        {
            Posts.Add((path, jsonBody));
        }

        if (PostFailure is not null)
        {
            throw PostFailure;
        }

        var route = _routes.Where(r => ("POST " + path).StartsWith(r.Prefix, StringComparison.Ordinal)).OrderByDescending(r => r.Prefix.Length).FirstOrDefault();
        return Task.FromResult(route.Prefix is null
            ? new SnowApiResponse(404, "application/json", """{"error":{"message":"No Record found"}}""")
            : new SnowApiResponse(route.Status, "application/json", route.Body));
    }
}

internal sealed class ListToolLog : IToolLog
{
    public List<(string Tool, string? Failure, int Results, string? SysId)> Lines { get; } = [];

    public List<string?> Clients { get; } = [];

    public List<(string? Detail, string? Rule)> Details { get; } = [];

    public void Write(string tool, string? failure, int results, TimeSpan duration, string? sysId, string? client = null, string? detail = null, string? rule = null)
    {
        Lines.Add((tool, failure, results, sysId));
        Clients.Add(client);
        Details.Add((detail, rule));
    }
}

internal sealed class ListCache : ICatalogCacheWriter
{
    public List<CacheBatch> Batches { get; } = [];

    public void Store(CacheBatch batch) => Batches.Add(batch);

    public System.Text.Json.Nodes.JsonObject? Snapshot() => null;
}

internal static class Args
{
    public static Dictionary<string, JsonElement> Of(object values) =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(values))!;
}

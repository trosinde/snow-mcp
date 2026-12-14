using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SnowMcp.Core.Catalog;

/// <summary>What one tool call loaded: catalog metadata only, never form variables or session values.</summary>
public sealed record CacheBatch(IReadOnlyList<CatalogInfo> Catalogs, IReadOnlyList<CategoryInfo> Categories, IReadOnlyList<ItemSummary> Items)
{
    public static CacheBatch Of(IReadOnlyList<CatalogInfo>? catalogs = null, IReadOnlyList<CategoryInfo>? categories = null, IReadOnlyList<ItemSummary>? items = null) =>
        new(catalogs ?? [], categories ?? [], items ?? []);
}

public interface ICatalogCacheWriter
{
    /// <summary>Merges the batch into the cache. Never throws for I/O or a damaged file.</summary>
    void Store(CacheBatch batch);

    /// <summary>The cache as stored, or null; used to place items for the permission check.</summary>
    JsonObject? Snapshot();
}

/// <summary>
/// Local catalog cache (design D7): <c>catalog-cache&lt;suffix&gt;.json</c> in the data folder. Read, merge by
/// <c>sys_id</c> and write through a temp file under a named mutex, so parallel server processes keep each other's
/// entries. A file that does not parse is moved to <c>.bad</c> and the cache starts empty.
/// </summary>
public sealed class CatalogCache(string file, TimeProvider time, Action<string>? onError = null) : ICatalogCacheWriter
{
    public const int MaxItems = 20_000;
    private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(10);

    public static CatalogCache For(AppPaths paths, TimeProvider time, Action<string>? onError = null)
    {
        ArgumentNullException.ThrowIfNull(paths);
        return new(Path.Combine(paths.DataDirectory, $"catalog-cache{paths.InstanceSuffix}.json"), time, onError);
    }

    public string File => file;

    /// <summary>Mutex name from the file path, so tests with own data folders do not block each other.</summary>
    public string MutexName
    {
        get
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(file).ToUpperInvariant()));
            return $@"Local\SnowMcp.Cache.{Convert.ToHexString(hash, 0, 8)}";
        }
    }

    public void Store(CacheBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (batch.Catalogs.Count + batch.Categories.Count + batch.Items.Count == 0)
        {
            return;
        }

        Locked(() =>
        {
            var root = Load();
            Merge(root, batch, time.GetUtcNow().ToString("O", System.Globalization.CultureInfo.InvariantCulture));
            Save(root);
        }, "Catalog cache is locked by another process; entries not stored.", "Catalog cache not written");
    }

    /// <summary>Empties every section (the instance changed); false when the file could not be written.</summary>
    public bool Clear() =>
        Locked(() => Save(Empty()), "Catalog cache is locked by another process; not emptied.", "Catalog cache not emptied");

    /// <summary>Runs <paramref name="work"/> under the cache mutex; I/O failures go to the error callback.</summary>
    private bool Locked(Action work, string lockedText, string failedText)
    {
        try
        {
            using var mutex = new Mutex(false, MutexName);
            var owned = false;
            try
            {
                try
                {
                    owned = mutex.WaitOne(LockTimeout);
                }
                catch (AbandonedMutexException)
                {
                    // The previous writer died; the temp-file write keeps the file itself whole.
                    owned = true;
                }

                if (!owned)
                {
                    onError?.Invoke(lockedText);
                    return false;
                }

                work();
                return true;
            }
            finally
            {
                if (owned)
                {
                    mutex.ReleaseMutex();
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WaitHandleCannotBeOpenedException or InvalidOperationException or FormatException)
        {
            onError?.Invoke($"{failedText}: {ex.Message}");
            return false;
        }
    }

    public JsonObject? Snapshot()
    {
        try
        {
            return Load();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The cache as stored, or an empty one; for the Manager and tests.</summary>
    public JsonObject Load()
    {
        if (!System.IO.File.Exists(file))
        {
            return Empty();
        }

        try
        {
            if (JsonNode.Parse(System.IO.File.ReadAllText(file)) is JsonObject root
                && root["catalogs"] is JsonObject && root["categories"] is JsonObject && root["items"] is JsonObject)
            {
                return root;
            }
        }
        catch (JsonException)
        {
        }

        onError?.Invoke("Catalog cache was damaged and is rebuilt.");
        System.IO.File.Move(file, file + ".bad", overwrite: true);
        return Empty();
    }

    private static JsonObject Empty() => new()
    {
        ["version"] = 1,
        ["catalogs"] = new JsonObject(),
        ["categories"] = new JsonObject(),
        ["items"] = new JsonObject(),
    };

    private static void Merge(JsonObject root, CacheBatch batch, string now)
    {
        var catalogs = (JsonObject)root["catalogs"]!;
        foreach (var c in batch.Catalogs)
        {
            catalogs[c.SysId] = new JsonObject { ["title"] = c.Title, ["description"] = c.Description, ["loaded_at"] = now };
        }

        var categories = (JsonObject)root["categories"]!;
        foreach (var c in batch.Categories)
        {
            var old = categories[c.SysId] as JsonObject;
            categories[c.SysId] = new JsonObject
            {
                ["title"] = c.Title ?? old?["title"]?.GetValue<string>(),
                ["description"] = c.Description ?? old?["description"]?.GetValue<string>(),
                ["parent"] = c.ParentId ?? old?["parent"]?.GetValue<string>(),
                ["catalog"] = c.CatalogId ?? old?["catalog"]?.GetValue<string>(),
                ["loaded_at"] = now,
            };
            foreach (var sub in c.Subcategories.Where(s => !categories.ContainsKey(s.SysId)))
            {
                categories[sub.SysId] = new JsonObject { ["title"] = sub.Title, ["parent"] = c.SysId, ["catalog"] = c.CatalogId, ["loaded_at"] = now };
            }
        }

        var items = (JsonObject)root["items"]!;
        foreach (var i in batch.Items)
        {
            var old = items[i.SysId] as JsonObject;
            items[i.SysId] = new JsonObject
            {
                ["name"] = i.Name ?? old?["name"]?.GetValue<string>(),
                ["short_description"] = i.ShortDescription ?? old?["short_description"]?.GetValue<string>(),
                ["catalogs"] = Ids(i.Catalogs, old?["catalogs"]),
                ["categories"] = Ids(i.Categories, old?["categories"]),
                ["price"] = i.Price,
                ["loaded_at"] = now,
            };
        }

        if (items.Count > MaxItems)
        {
            var drop = items
                .Select(kv => (kv.Key, At: kv.Value?["loaded_at"]?.GetValue<string>() ?? ""))
                .OrderBy(x => x.At, StringComparer.Ordinal)
                .Take(items.Count - MaxItems)
                .Select(x => x.Key)
                .ToList();
            foreach (var key in drop)
            {
                items.Remove(key);
            }
        }
    }

    private static JsonArray Ids(IReadOnlyList<Ref> fresh, JsonNode? old)
    {
        var ids = new SortedSet<string>(fresh.Select(r => r.SysId), StringComparer.Ordinal);
        if (old is JsonArray a)
        {
            foreach (var n in a)
            {
                if (n?.GetValue<string>() is { } s)
                {
                    ids.Add(s);
                }
            }
        }

        return new JsonArray(ids.Select(s => (JsonNode?)JsonValue.Create(s)).ToArray());
    }

    private void Save(JsonObject root)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        var temp = $"{file}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";
        try
        {
            System.IO.File.WriteAllText(temp, root.ToJsonString());
            System.IO.File.Move(temp, file, overwrite: true);
        }
        finally
        {
            if (System.IO.File.Exists(temp))
            {
                System.IO.File.Delete(temp);
            }
        }
    }
}

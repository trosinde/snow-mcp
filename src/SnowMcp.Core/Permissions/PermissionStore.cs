using System.Text.Json;
using System.Text.Json.Nodes;

namespace SnowMcp.Core.Permissions;

/// <summary>The rules as loaded: <see cref="Settings"/>, or <see cref="Damaged"/> when the file is not valid JSON.</summary>
public sealed record PermissionLoad(PermissionSettings Settings, bool Damaged);

/// <summary>
/// <c>permissions.json</c> next to the settings file (design D2). Read on every call with write time and length as
/// cache key; written through a temp file.
/// </summary>
public sealed class PermissionStore(string file)
{
    public const string DamagedText =
        @"The permissions file %APPDATA%\SnowMcp\permissions.json is damaged. Open Snow MCP Manager to fix it.";

    private readonly Lock _gate = new();
    private (DateTime Time, long Length, PermissionLoad Load)? _cached;

    public static PermissionStore For(AppPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        return new(Path.Combine(Path.GetDirectoryName(paths.SettingsFile)!, "permissions.json"));
    }

    public string File => file;

    public PermissionLoad Load()
    {
        var info = new FileInfo(file);
        if (!info.Exists)
        {
            return new PermissionLoad(new PermissionSettings(), false);
        }

        lock (_gate)
        {
            if (_cached is { } c && c.Time == info.LastWriteTimeUtc && c.Length == info.Length)
            {
                return c.Load with { Settings = c.Load.Settings.Clone() };
            }
        }

        PermissionLoad load;
        try
        {
            load = new PermissionLoad(Parse(System.IO.File.ReadAllText(file)), false);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            load = new PermissionLoad(new PermissionSettings(), true);
        }
        catch (IOException)
        {
            // Being replaced right now: treat as damaged for this call, the next call reads it again.
            return new PermissionLoad(new PermissionSettings(), true);
        }

        lock (_gate)
        {
            _cached = (info.LastWriteTimeUtc, info.Length, load);
        }

        return load with { Settings = load.Settings.Clone() };
    }

    public static PermissionSettings Parse(string json)
    {
        var root = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })
            as JsonObject ?? throw new JsonException("Not an object.");
        var settings = new PermissionSettings
        {
            PeopleLookup = Tool(root["peopleLookup"]),
            Approvals = Tool(root["approvals"]),
        };
        ReadLevel(root["catalogs"], Level.Catalog, settings);
        ReadLevel(root["categories"], Level.Category, settings);
        ReadLevel(root["items"], Level.Item, settings);
        return settings;
    }

    public void Save(PermissionSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var root = new JsonObject
        {
            ["version"] = 1,
            ["catalogs"] = Write(settings.Catalogs),
            ["categories"] = Write(settings.Categories),
            ["items"] = Write(settings.Items),
            ["peopleLookup"] = settings.PeopleLookup.ToString(),
            ["approvals"] = settings.Approvals.ToString(),
        };
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        var temp = $"{file}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";
        try
        {
            System.IO.File.WriteAllText(temp, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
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

    private static JsonObject Write(Dictionary<string, LevelRule> rules)
    {
        var o = new JsonObject();
        foreach (var (id, rule) in rules.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            var r = new JsonObject();
            if (rule.Read is { } read)
            {
                r["read"] = read.ToString();
            }

            if (rule.Order is { } order)
            {
                r["order"] = order.ToString();
            }

            o[id] = r;
        }

        return o;
    }

    private static void ReadLevel(JsonNode? node, Level level, PermissionSettings settings)
    {
        if (node is not JsonObject entries)
        {
            return;
        }

        foreach (var (id, value) in entries)
        {
            if (value is not JsonObject rule || !Catalog.SysIds.IsValid(id))
            {
                continue;
            }

            settings.Set(level, id, new LevelRule(Value(rule["read"]), Value(rule["order"])));
        }
    }

    private static Access? Value(JsonNode? node) =>
        node is JsonValue v && v.TryGetValue<string>(out var s) && s.Length > 0 && char.IsLetter(s[0]) && Enum.TryParse<Access>(s, ignoreCase: false, out var a) && Enum.IsDefined(a)
            ? a
            : null;

    private static Access Tool(JsonNode? node) => Value(node) == Access.Blocked ? Access.Blocked : Access.Allowed;
}

using System.Text.Encodings.Web;
using System.Text.Json;
using SnowMcp.Core.Catalog;
using SnowMcp.Core.Permissions;
using SnowMcp.Core.Session;

namespace SnowMcp.Core.Tools;

public sealed record ToolCallResult(string Text, bool IsError);

/// <summary>
/// Single entry for every tool call (design D9): checks the instance and the arguments, runs the handler, maps
/// failures to one sentence and writes the log record. The permission change adds its Read check here.
/// </summary>
public sealed class ToolExecutor(
    Func<SnowSettings> settings,
    ISnowApi api,
    ICatalogCacheWriter cache,
    IToolLog log,
    Func<PermissionLoad>? permissions = null,
    TimeProvider? time = null,
    Approval.IApprovalGate? approvals = null,
    Func<bool>? paused = null)
{
    private readonly Func<PermissionLoad> _permissions = permissions ?? (() => new PermissionLoad(new PermissionSettings(), false));

    private static readonly JsonSerializerOptions Output = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public static string UnknownTool(string name) => $"Unknown tool: {name}.";

    public static IReadOnlyList<ToolDefinition> Tools { get; } = [.. CatalogTools.All, .. OrderTools.All, .. RequestTools.All, .. ApprovalTools.All];

    public static ToolDefinition? Find(string name) => Tools.FirstOrDefault(t => t.Name == name);

    /// <summary>Tools to list: all, except those whose People lookup or Approvals setting is Blocked.</summary>
    public IReadOnlyList<ToolDefinition> VisibleTools()
    {
        var load = _permissions();
        return Tools.Where(t => ToolSetting(t.Name) is not { } setting || load.Damaged || setting(load.Settings) != Access.Blocked).ToList();
    }

    public static string ToolBlocked(string tool) => $"{tool} is blocked in Snow MCP Manager.";

    /// <summary>The setting that controls a tool, or null for catalog tools.</summary>
    private static Func<PermissionSettings, Access>? ToolSetting(string tool) => tool switch
    {
        "snow_find_user" => s => s.PeopleLookup,
        "snow_list_my_approvals" => s => s.Approvals,
        _ => null,
    };

    public Task<ToolCallResult> ExecuteAsync(string toolName, IReadOnlyDictionary<string, JsonElement>? arguments, CancellationToken ct = default) =>
        ExecuteAsync(toolName, arguments, null, ct);

    public async Task<ToolCallResult> ExecuteAsync(string toolName, IReadOnlyDictionary<string, JsonElement>? arguments, string? client, CancellationToken ct = default)
    {
        var started = _time.GetTimestamp();
        ToolInvocation? call = null;
        var tool = Find(toolName);
        if (tool is null)
        {
            return Done(toolName, UnknownTool(toolName), 0, null);
        }

        var args = new ToolArgs(arguments);
        try
        {
            args.RejectUnknown(tool.ArgumentNames);
            if (paused?.Invoke() == true)
            {
                return Done(tool.Name, PauseSwitch.PausedText, 0, null, ToolResult.Denied);
            }

            var current = settings();
            if (current.Instance is null)
            {
                return Done(tool.Name, SessionErrors.NoInstance, 0, null);
            }

            var rules = _permissions();
            if (rules.Damaged)
            {
                return Done(tool.Name, PermissionStore.DamagedText, 0, null);
            }

            if (ToolSetting(tool.Name) is { } setting && setting(rules.Settings) == Access.Blocked)
            {
                return Done(tool.Name, ToolBlocked(tool.Name), 0, null, ToolResult.Blocked);
            }

            var catalog = new CatalogClient(api);
            call = new ToolInvocation
            {
                Args = args,
                Settings = current,
                Catalog = catalog,
                Api = api,
                Approvals = approvals,
                Cache = cache,
                Filter = new ReadFilter(rules.Settings, CatalogTree.FromCache(cache.Snapshot()), catalog, cache),
                Client = client,
                CancellationToken = ct,
                Time = _time,
            };
            var output = await tool.Handler(call).ConfigureAwait(false);
            log.Write(Record(tool.Name, call.LogResult ?? ToolResult.Ok, null, output.Results, call.LogSysId));
            return new ToolCallResult(output.Json.ToJsonString(Output), false);
        }
        catch (ToolArgumentException ex)
        {
            return Done(tool.Name, ex.Message, 0, null);
        }
        catch (ArgumentException ex) when (ex.Message.StartsWith(SysIds.BadSysId, StringComparison.Ordinal))
        {
            return Done(tool.Name, SysIds.BadSysId, 0, null);
        }
        catch (SessionException ex)
        {
            return Done(tool.Name, ex.Message, 0, call?.LogSysId);
        }

        ToolCallResult Done(string name, string error, int results, string? sysId, ToolResult? result = null)
        {
            log.Write(Record(name, result ?? call?.LogResult ?? ToolResult.Error, error, results, sysId));
            return new ToolCallResult(error, true);
        }

        ToolCallRecord Record(string name, ToolResult result, string? error, int results, string? sysId) => new()
        {
            Time = _time.GetUtcNow().UtcDateTime,
            Tool = name,
            Client = client,
            Result = result,
            Error = error,
            Results = results,
            Ms = (long)_time.GetElapsedTime(started).TotalMilliseconds,
            SysId = sysId,
            Rule = call?.LogRule,
            Asked = call?.LogAsked ?? false,
            Request = call?.LogRequest,
            RequestSysId = call?.LogRequestSysId,
        };
    }
}

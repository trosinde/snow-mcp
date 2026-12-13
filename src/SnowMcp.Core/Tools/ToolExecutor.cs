using System.Text.Encodings.Web;
using System.Text.Json;
using SnowMcp.Core.Catalog;
using SnowMcp.Core.Session;

namespace SnowMcp.Core.Tools;

public sealed record ToolCallResult(string Text, bool IsError);

/// <summary>
/// Single entry for every tool call (design D9): checks the instance and the arguments, runs the handler, maps
/// failures to one sentence and writes the log line. The permission change adds its Read check here.
/// </summary>
public sealed class ToolExecutor(Func<SnowSettings> settings, ISnowApi api, ICatalogCacheWriter cache, IToolLog log, TimeProvider? time = null)
{
    private static readonly JsonSerializerOptions Output = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public static string UnknownTool(string name) => $"Unknown tool: {name}.";

    public static IReadOnlyList<ToolDefinition> Tools => CatalogTools.All;

    public async Task<ToolCallResult> ExecuteAsync(string toolName, IReadOnlyDictionary<string, JsonElement>? arguments, CancellationToken ct = default)
    {
        var started = _time.GetTimestamp();
        var tool = CatalogTools.Find(toolName);
        if (tool is null)
        {
            return Done(toolName, UnknownTool(toolName), 0, null);
        }

        var args = new ToolArgs(arguments);
        ToolInvocation? call = null;
        try
        {
            args.RejectUnknown(tool.ArgumentNames);
            var current = settings();
            if (current.Instance is null)
            {
                return Done(tool.Name, SessionErrors.NoInstance, 0, null);
            }

            call = new ToolInvocation
            {
                Args = args,
                Settings = current,
                Catalog = new CatalogClient(api),
                Cache = cache,
                CancellationToken = ct,
            };
            var output = await tool.Handler(call).ConfigureAwait(false);
            log.Write(tool.Name, null, output.Results, _time.GetElapsedTime(started), call.LogSysId);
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

        ToolCallResult Done(string name, string error, int results, string? sysId)
        {
            log.Write(name, error, results, _time.GetElapsedTime(started), sysId);
            return new ToolCallResult(error, true);
        }
    }
}

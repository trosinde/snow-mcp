using System.Text.Json;
using System.Text.Json.Nodes;
using SnowMcp.Core.Catalog;
using SnowMcp.Core.Session;

namespace SnowMcp.Core.Tools;

/// <summary>Wrong tool input; the message goes to the assistant as it is.</summary>
public sealed class ToolArgumentException : Exception
{
    public ToolArgumentException()
    {
    }

    public ToolArgumentException(string message)
        : base(message)
    {
    }

    public ToolArgumentException(string message, Exception inner)
        : base(message, inner)
    {
    }
}

/// <summary>Context of one tool call.</summary>
public sealed class ToolInvocation
{
    public required ToolArgs Args { get; init; }

    public required SnowSettings Settings { get; init; }

    public required CatalogClient Catalog { get; init; }

    public required ICatalogCacheWriter Cache { get; init; }

    public required ReadFilter Filter { get; init; }

    /// <summary>Name of the MCP client (clientInfo.name), for approval titles and the log.</summary>
    public string? Client { get; init; }

    public CancellationToken CancellationToken { get; init; }

    /// <summary>Set by the handler: <c>sys_id</c> for the log line.</summary>
    public string? LogSysId { get; set; }
}

/// <summary>Answer of a handler: JSON text and the number of results for the log.</summary>
public sealed record ToolOutput(JsonObject Json, int Results);

public sealed record ToolDefinition(string Name, string Title, string Description, JsonObject InputSchema, Func<ToolInvocation, Task<ToolOutput>> Handler)
{
    public JsonElement InputSchemaElement => JsonSerializer.SerializeToElement(InputSchema);

    public IReadOnlyCollection<string> ArgumentNames =>
        InputSchema["properties"] is JsonObject p ? p.Select(kv => kv.Key).ToList() : [];
}

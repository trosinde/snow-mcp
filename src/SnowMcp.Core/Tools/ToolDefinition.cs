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

    /// <summary>The session path itself, for the order and request clients.</summary>
    public required ISnowApi Api { get; init; }

    /// <summary>Snow MCP Manager approvals; null where none can be asked (then Ask is refused).</summary>
    public Approval.IApprovalGate? Approvals { get; init; }

    public required ICatalogCacheWriter Cache { get; init; }

    public required ReadFilter Filter { get; init; }

    /// <summary>Name of the MCP client (clientInfo.name), for approval titles and the log.</summary>
    public string? Client { get; init; }

    public CancellationToken CancellationToken { get; init; }

    /// <summary>Clock of the executor, for ages and delegation windows.</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>Set by the handler: <c>sys_id</c> for the log record.</summary>
    public string? LogSysId { get; set; }

    /// <summary>Set by the order handler: result for the log record; null means ok, or error on failure.</summary>
    public ToolResult? LogResult { get; set; }

    /// <summary>Set by the order handler: true when the call went through the approval window.</summary>
    public bool LogAsked { get; set; }

    /// <summary>Set by the order handler: REQ number of the placed order.</summary>
    public string? LogRequest { get; set; }

    /// <summary>Set by the order handler: <c>sys_id</c> of the placed request.</summary>
    public string? LogRequestSysId { get; set; }

    /// <summary>Set by the order handler: the order rule text for the log record.</summary>
    public string? LogRule { get; set; }
}

/// <summary>Answer of a handler: JSON text and the number of results for the log.</summary>
public sealed record ToolOutput(JsonObject Json, int Results);

public sealed record ToolDefinition(string Name, string Title, string Description, JsonObject InputSchema, Func<ToolInvocation, Task<ToolOutput>> Handler)
{
    /// <summary>False only for <c>snow_order_item</c> (design D7 of add-ordering-and-requests).</summary>
    public bool ReadOnly { get; init; } = true;

    public JsonElement InputSchemaElement => JsonSerializer.SerializeToElement(InputSchema);

    public IReadOnlyCollection<string> ArgumentNames =>
        InputSchema["properties"] is JsonObject p ? p.Select(kv => kv.Key).ToList() : [];
}

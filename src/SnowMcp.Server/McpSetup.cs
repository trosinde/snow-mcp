using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using SnowMcp.Core;
using SnowMcp.Core.Tools;

namespace SnowMcp.Server;

/// <summary>Maps the Core tools onto the MCP SDK's low-level handlers (design D1), as in AzDO-mcp.</summary>
internal static class McpSetup
{
    public const string Title = "ServiceNow (Snow MCP Manager)";

    public static McpServerOptions CreateOptions(ToolExecutor executor) => new()
    {
        ServerInfo = new Implementation { Name = ProductInfo.ServerName, Title = Title, Version = ProductInfo.Version },
        Capabilities = new ServerCapabilities { Tools = new ToolsCapability() },
        ServerInstructions = ServerInstructions.Text,
        Handlers = new McpServerHandlers
        {
            ListToolsHandler = (_, _) => ValueTask.FromResult(new ListToolsResult
            {
                Tools = executor.VisibleTools().Select(ToProtocol).ToList(),
            }),
            CallToolHandler = async (request, ct) =>
            {
                var p = request.Params ?? throw new ArgumentException("Parameters missing.");
                var args = p.Arguments?.ToDictionary(kv => kv.Key, kv => kv.Value);
                var result = await executor.ExecuteAsync(p.Name, args, request.Server.ClientInfo?.Name, ct).ConfigureAwait(false);
                return new CallToolResult
                {
                    Content = [new TextContentBlock { Text = result.Text }],
                    IsError = result.IsError,
                };
            },
        },
    };

    public static Tool ToProtocol(ToolDefinition t) => new()
    {
        Name = t.Name,
        Title = t.Title,
        Description = t.Description,
        InputSchema = t.InputSchemaElement,
        Annotations = new ToolAnnotations
        {
            Title = t.Title,
            ReadOnlyHint = t.ReadOnly,
            DestructiveHint = false,
            IdempotentHint = t.ReadOnly,
            OpenWorldHint = true,
        },
    };
}

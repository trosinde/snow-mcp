using SnowMcp.Core;
using SnowMcp.Core.Session;
using SnowMcp.Server;

// stdout will belong to the MCP transport, so diagnostics go to stderr only.
Console.SetError(new StreamWriter(Console.OpenStandardError(), new System.Text.UTF8Encoding(false)) { AutoFlush = true });

if (args.Contains("--version"))
{
    Console.Error.WriteLine($"{ProductInfo.ServerName} {ProductInfo.Version}");
    return 0;
}

var command = args.FirstOrDefault();
if (command is "service" or "check" or "--stdio" or "approval-demo" && !OperatingSystem.IsWindows())
{
    Console.Error.WriteLine("The session service needs Windows (Microsoft Edge, named pipe).");
    return 3;
}

if (OperatingSystem.IsWindows())
{
    var paths = AppPaths.FromEnvironment();
    switch (command)
    {
        case "service":
            return await SessionService.RunAsync(paths);
        case "approval-demo":
            return await ApprovalDemo.RunAsync(paths);
        case "--stdio":
            return await StdioServer.RunAsync(paths);
        case "check":
            return await CheckCommand.RunAsync(paths, new NamedPipeConnector(UserPipes.SessionPipe(paths)), new ServiceStarter(), Console.Error, CancellationToken.None);
    }
}

Console.Error.WriteLine($"""
    {ProductInfo.ServerName} {ProductInfo.Version} – MCP server for the ServiceNow service catalog

    Usage:  snow-mcp.exe --stdio    MCP server (started by the MCP client)
            snow-mcp.exe check      check the connection to ServiceNow
            snow-mcp.exe service    session service (started by snow-mcp.exe itself)
            snow-mcp.exe approval-demo   sample approval request to Snow MCP Manager (no order)

    The server is started by an MCP client (Claude Code, GitHub Copilot, OpenCode).
    {ProductInfo.ProductName} will manage the connection.
    """);
return 2;

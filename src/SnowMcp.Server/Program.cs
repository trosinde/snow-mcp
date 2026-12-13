using SnowMcp.Core;

// Skeleton (change setup-repository): no MCP transport yet. stdout will belong to the MCP transport,
// so diagnostics go to stderr only.
Console.SetError(new StreamWriter(Console.OpenStandardError(), new System.Text.UTF8Encoding(false)) { AutoFlush = true });

if (args.Contains("--version"))
{
    Console.Error.WriteLine($"{ProductInfo.ServerName} {ProductInfo.Version}");
    return 0;
}

Console.Error.WriteLine($"""
    {ProductInfo.ServerName} {ProductInfo.Version} – MCP server for the ServiceNow service catalog

    Not implemented yet. {ProductInfo.ProductName} will manage the connection and the client setup.
    """);
return 2;

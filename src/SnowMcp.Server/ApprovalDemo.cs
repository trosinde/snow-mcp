using System.Runtime.Versioning;
using SnowMcp.Core;
using SnowMcp.Core.Approval;
using SnowMcp.Core.Session;

namespace SnowMcp.Server;

/// <summary>
/// <c>snow-mcp.exe approval-demo</c>: one sample request with placeholder data to the Manager (spec order-approval).
/// No ServiceNow call; the test trigger until ordering exists.
/// </summary>
internal static class ApprovalDemo
{
    public const string SampleItemId = "00000000000000000000000000000000";

    public static ApprovalRequest Sample() => new()
    {
        Client = "Approval demo",
        Tool = "snow_order_item",
        ItemSysId = SampleItemId,
        ItemName = "Sample item",
        ItemUrl = $"https://snow.example.local/sp?id=sc_cat_item&sys_id={SampleItemId}",
        CatalogPath = "Service Catalog / Sample category",
        Rule = "Ask, set on the item",
        Person = "Max Muster",
        Price = "0.00 (sample)",
        Values = [new FormValue("Comment", "Approval demo – nothing is ordered.")],
    };

    public static async Task<int> RunAsync(IApprovalGate gate, TextWriter error, CancellationToken cancellationToken)
    {
        var outcome = await gate.RequestAsync(Sample(), cancellationToken).ConfigureAwait(false);
        await error.WriteLineAsync(ApprovalTexts.Of(outcome, gate.Timeout)).ConfigureAwait(false);
        return outcome == ApprovalOutcome.Approved ? 0 : 1;
    }

    [SupportedOSPlatform("windows")]
    public static async Task<int> RunAsync(AppPaths paths)
    {
        var timeout = SnowSettings.Load(paths.SettingsFile).Timing.Approval;
        await using var gate = new ApprovalGate(new NamedPipeConnector(UserPipes.ManagerPipe(paths)), timeout, version: ProductInfo.Version);
        return await RunAsync(gate, Console.Error, CancellationToken.None).ConfigureAwait(false);
    }
}

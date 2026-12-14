using SnowMcp.Core.Session;

namespace SnowMcp.Core.Catalog;

/// <summary>Links into the ServiceNow portal (docs/planning.md, "Open in ServiceNow").</summary>
public static class SnowLinks
{
    public static string? Item(SnowSettings settings, string sysId) => Build(settings, "sc_cat_item", sysId);

    public static string? Category(SnowSettings settings, string sysId) => Build(settings, "sc_category", sysId);

    public static string? Request(SnowSettings settings, string sysId) => Build(settings, "ticket&table=sc_request", sysId);

    public static string? Approval(SnowSettings settings, string sysId) => Build(settings, "approval&table=sysapproval_approver", sysId);

    private static string? Build(SnowSettings settings, string page, string sysId)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.PortalUrl is { } portal
            ? $"{portal.AbsoluteUri}?id={page}&sys_id={Uri.EscapeDataString(sysId)}"
            : null;
    }
}

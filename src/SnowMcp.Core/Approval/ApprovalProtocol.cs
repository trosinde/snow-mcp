using System.Globalization;

namespace SnowMcp.Core.Approval;

public sealed record FormValue(string Label, string Value);

/// <summary>One order that waits for the user (design D6). Never carries a session value.</summary>
public sealed record ApprovalRequest
{
    public string RequestId { get; init; } = Guid.NewGuid().ToString("N");

    public string Client { get; init; } = "";

    public string Tool { get; init; } = "";

    public string ItemSysId { get; init; } = "";

    public string ItemName { get; init; } = "";

    public string? ItemUrl { get; init; }

    /// <summary>e.g. "Service Catalog / Software &amp; licenses".</summary>
    public string CatalogPath { get; init; } = "";

    /// <summary>e.g. "Ask, inherited from the category Software".</summary>
    public string Rule { get; init; } = "";

    public string Person { get; init; } = "";

    public string? Price { get; init; }

    public IReadOnlyList<FormValue> Values { get; init; } = [];

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset ExpiresAt { get; init; }
}

public enum ApprovalOutcome
{
    Approved,
    Denied,
    TimedOut,
    ManagerUnavailable,
}

/// <summary>Texts for the assistant, quoted in the spec order-approval.</summary>
public static class ApprovalTexts
{
    public const string Approved = "Approved.";
    public const string Denied = "Denied by the user.";
    public const string NoManager = "Snow MCP Manager is not running – approval not possible.";

    public static string TimedOut(TimeSpan timeout) =>
        timeout == TimeSpan.FromMinutes(2)
            ? "No answer – denied after 2 minutes."
            : string.Create(CultureInfo.InvariantCulture, $"No answer – denied after {timeout.TotalSeconds:0} seconds.");

    public static string Of(ApprovalOutcome outcome, TimeSpan timeout) => outcome switch
    {
        ApprovalOutcome.Approved => Approved,
        ApprovalOutcome.Denied => Denied,
        ApprovalOutcome.TimedOut => TimedOut(timeout),
        _ => NoManager,
    };
}

public static class ApprovalMessageTypes
{
    public const string Register = "register";
    public const string ApproveRequest = "approve-request";
    public const string ApproveCancel = "approve-cancel";
    public const string ApproveResponse = "approve-response";
    public const string Show = "show";
}

/// <summary>One line on the Manager pipe; only the fields of its type are set.</summary>
public sealed record ApprovalMessage
{
    public string Type { get; init; } = "";

    public string? RequestId { get; init; }

    public bool? Approved { get; init; }

    public string? Client { get; init; }

    public int? ProcessId { get; init; }

    public string? Version { get; init; }

    public ApprovalRequest? Request { get; init; }
}

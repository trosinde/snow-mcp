using System.Globalization;
using SnowMcp.Core.Approval;

namespace SnowMcp.Manager.Core.Approval;

/// <summary>Texts of one approval window (spec order-approval), without WPF.</summary>
public sealed class ApprovalViewModel(ApprovalRequest request, TimeProvider time)
{
    public const string Header = "Snow MCP – Approval";
    public const string Badge = "Ask · Order";
    public const string OrderedAs = "You, through your sign-in";

    public static IReadOnlyList<string> WhatHappens { get; } =
    [
        "A real request is created in ServiceNow (REQ number returned to the assistant).",
        "Approvals in ServiceNow still apply.",
        "The order is written to the log.",
    ];

    public ApprovalRequest Request => request;

    public string Tool => request.Tool;

    public string TitleBefore => $"{request.Client} wants to order «";

    public string ItemName => request.ItemName;

    public string? ItemUrl => request.ItemUrl;

    public string TitleAfter => $"» for {request.Person}";

    public string Title => TitleBefore + ItemName + TitleAfter;

    public IReadOnlyList<(string Label, string Value)> Rows =>
    [
        ("Catalog", request.CatalogPath),
        ("Rule", request.Rule),
        ("Ordered as", OrderedAs),
        ("Price", request.Price ?? "–"),
    ];

    public IReadOnlyList<FormValue> Values => request.Values;

    public TimeSpan Left
    {
        get
        {
            var left = request.ExpiresAt - time.GetUtcNow();
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    public bool Expired => Left == TimeSpan.Zero;

    /// <summary>e.g. "Denied in 1:42".</summary>
    public string Countdown => string.Create(CultureInfo.InvariantCulture, $"Denied in {(int)Left.TotalMinutes}:{Left.Seconds:00}");
}

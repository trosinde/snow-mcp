## Context

AzDO MCP (`trosinde/AzDO-mcp`) is the template: `README.md` from the user's view, `docs/manual/NN-*.md` with
`images/`, `docs/assets/` for the README, `tools/Screenshots` that renders the real WPF views with placeholder data,
the workflow `screenshots.yml`, and `build/Build-Manual.ps1` + `build/ManualBuilder` for HTML and PDF. Snow MCP has
the same Manager structure (pages "Connection", "Catalog & permissions", "Log", "MCP clients", approval window) but
no PATs and no connection wizard: sign-in runs through the session service's Edge.

## Goals / Non-Goals

**Goals:** a manual a user can follow from download to the first order; a README that explains the product in one
screen; pictures that always match the real views and never show real data; a manual build that the release
workflow can call.

**Non-Goals:** the "Getting started" deck; translations; screenshots of the Windows tray menu; changing any product
behaviour or text.

## Decisions

### D1 Chapters follow AzDO, content follows the specs
Same eleven chapters as AzDO, adapted: "Connections and projects" becomes "Connection and sign-in", "Permissions
and approvals" becomes "Catalog and permissions". UI texts and messages are quoted from the specs in
`openspec/specs` and from the code constants (`ConnectionPageViewModel`, `SignInView`, `CatalogPageViewModel`,
`LogPageViewModel`, `ApprovalViewModel`, `SessionErrors`, `OrderTools`, `ApprovalGate`), never paraphrased.

### D2 Screenshots from the real views, without pipes, Edge or network
`tools/Screenshots` builds the view models as `App.xaml.cs` does, but on a temporary profile (`AppPaths` with own
data and settings folders) and with an in-memory `FakeSnow` that implements `ISnowApi` and `ISessionControl`. So the
real `MainWindow`, views and approval window render real bindings; no session service, Edge, Manager pipe or
ServiceNow call is involved. Data: `https://snow.example.local`, "Max Muster", `REQ0010001`, `sys_id`s
`a000…0001` style. The temporary profile path is replaced by `C:\Users\max.muster` in every rendered text.

Alternative considered: referencing the test project's fakes (`FakeSnowApi`, fixtures) as AzDO does with
`FakeAzdo.cs`. Rejected: they are `internal`, tied to the test fixtures and would make test changes break the docs.

### D3 Tray menu not rendered
The tray menu of Snow MCP is a Windows Forms `ContextMenuStrip` with "Open" and "Exit", not a WPF view. It is
described in text only.

### D4 Manual build copied, PDF in the release
`Build-Manual.ps1` and `ManualBuilder` are copied and renamed (`SnowMcp-Manual.html/.pdf`). As in AzDO MCP,
`Build-Release.ps1` builds the PDF before signing and packaging, copies it into the pack folder (so setup and portable
ZIP contain it) and as `SnowMcp-Manual-<version>.pdf` into the release output, where `release.yml` requires it. CI
builds the HTML (no Edge needed) as a step of `Build and test (Windows)`, so the check names stay.

### D6 Approval window rows
Rendering the approval window showed that its rows were empty: `ApprovalViewModel.Rows` returned value tuples, whose
fields WPF cannot bind. They become `FormValue` records (`Label`, `Value`), the same type as the form values.

### D5 Pictures are committed from the workflow artifact
WPF renders only on Windows. The workflow uploads the PNGs; they are inspected and committed by hand. File names are
fixed so links in the manual and README keep working.

## Risks / Trade-offs

- Pictures go stale when a view changes → the workflow runs on every PR that touches the Manager; the PR author
  commits the new artifact.
- The tray menu is not pictured; its two entries are described in the text.

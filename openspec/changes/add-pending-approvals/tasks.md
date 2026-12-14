# Tasks

## 1. Client

- [x] 1.1 `SinceFilter` (D3): date, UTC time, refusals (syntax, `^`, invalid dates like `2026-02-30`) – verify: `ApprovalToolTests.Since_goes_into_the_query`, `ApprovalToolTests.Since_refused`
- [x] 1.2 `ApprovalClient` delegations and approval query (D1): active window, open start/end, ended delegation, no delegations without `^ORapproverIN` – verify: `ApprovalToolTests` asserts the exact encoded queries with fixtures `delegations.json`, `pending-approvals.json`
- [x] 1.3 Details (D2): RITM fields, form values without masked and empty, `sc_request` fields, 403 keeps the entry, at most 5 GETs per page – verify: `ApprovalToolTests` with fixtures `approval-ritms.json`, `approval-options.json`, `approval-requests.json`

## 2. Tool

- [x] 2.1 `snow_list_my_approvals` (D4): fields, `age_days`, `on_behalf_of`, `url`, paging, hidden item, no POST, not cached, log count only – verify: `ApprovalToolTests` (one test per spec scenario)
- [x] 2.2 Executor list, `SnowLinks.Approval`, server instructions, Approvals Blocked hides and refuses – verify: `ApprovalToolTests.Blocked_setting_hides_and_refuses`, `ApprovalToolTests.Read_only_and_listed`, `CatalogServerTests.Server_name_and_eight_tools_only_ordering_writes`, `CatalogReadTests.Eight_tools_with_closed_schemas`, `McpProcessTests` (eight tools)

## 3. Docs and checks

- [x] 3.1 `docs/development.md` tool table; `docs/planning.md` status and final-test list (one own and one delegated approval, `since` of today, link opens Approve/Reject) – verify: owner reads them at the final manual test
- [x] 3.2 Full run – verify: `dotnet test --solution SnowMcp.slnx`, `openspec validate --all --strict`, CI green on Windows and Linux, `git diff main -- Directory.Packages.props` empty

## Workflow follow-up

- Final manual test: `snow_list_my_approvals` on the real instance, with and without `since`.
- After merge: `openspec archive add-pending-approvals`.

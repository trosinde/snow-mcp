# Tasks

## 1. Client

- [ ] 1.1 `SinceFilter` (D3): date, UTC time, refusals (syntax, `^`, invalid dates like `2026-02-30`) – verify: `ApprovalToolTests.Since_*`
- [ ] 1.2 `ApprovalClient` delegations and approval query (D1): active window, open start/end, ended delegation, no delegations without `^ORapproverIN` – verify: `ApprovalToolTests` asserts the exact encoded queries with fixtures `delegations.json`, `pending-approvals.json`
- [ ] 1.3 Details (D2): RITM fields, form values without masked and empty, `sc_request` fields, 403 keeps the entry, at most 4 GETs – verify: `ApprovalToolTests` with fixtures `approval-ritms.json`, `approval-options.json`, `approval-requests.json`

## 2. Tool

- [ ] 2.1 `snow_list_my_approvals` (D4): fields, `age_days`, `on_behalf_of`, `url`, paging, hidden item, no POST, not cached, log count only – verify: `ApprovalToolTests` (one test per spec scenario)
- [ ] 2.2 Executor list, `SnowLinks.Approval`, server instructions, Approvals Blocked hides and refuses – verify: `ApprovalToolTests.Blocked_*`, `McpSetupTests` and `McpProcessTests` expect eight tools

## 3. Docs and checks

- [ ] 3.1 `docs/development.md` tool table; `docs/planning.md` status and final-test list (one own and one delegated approval, `since` of today, link opens Approve/Reject) – verify: owner reads them at the final manual test
- [ ] 3.2 Full run – verify: `dotnet test --solution SnowMcp.slnx`, `openspec validate --all --strict`, CI green on Windows and Linux, `git diff main -- Directory.Packages.props` empty

## Workflow follow-up

- Final manual test: `snow_list_my_approvals` on the real instance, with and without `since`.
- After merge: `openspec archive add-pending-approvals`.

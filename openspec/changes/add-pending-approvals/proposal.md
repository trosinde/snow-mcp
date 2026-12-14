## Why

The assistant shall present the approvals waiting for the user in ServiceNow, for example in a morning routine
(docs/planning.md, "Approvals"). Spike 3 showed that the approvals, the catalog details behind them and the
portal link are readable with the browser session. The setting "Approvals" and its switch in the Manager already
exist; the tool is still missing.

## What Changes

- New read-only tool `snow_list_my_approvals`: the user's pending approvals (state requested), including those
  delegated to the user, newest first, with paging and an optional filter `since`.
- Per entry: what is to be approved, age, due date and a link that opens the approval with Approve and Reject.
  Catalog approvals carry item, for whom, opened by, short description, price and the readable form values.
- Approving and rejecting stay in ServiceNow; the tool changes nothing.
- The tool follows the existing "Approvals" setting; its text in `catalog-permissions` no longer says the tools
  come later.
- Server instructions name the tool and the morning routine.

## Capabilities

### New Capabilities
- `pending-approvals`: list the user's pending approvals with details and links.

### Modified Capabilities
- `catalog-permissions`: requirement "Tool settings" names both tools instead of "come with later changes".

## Impact

- `SnowMcp.Core`: `ApprovalClient` (catalog), `ApprovalTools`, `SnowLinks.Approval`, executor tool list,
  server instructions. No new packages.
- Tests: `ApprovalToolTests` with fixtures; tool count in `McpSetupTests` and `McpProcessTests` goes from 7 to 8.
- Docs: `docs/development.md` tool table, `docs/planning.md` status and final-test list.
- No Manager change: the setting and its switch exist since `add-catalog-permissions`.

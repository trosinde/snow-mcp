# Proposal

## Why

The assistant can find and read catalog items, and the user can set who may order what, but nothing can be ordered
yet and the assistant cannot follow up on a request. Ordering with the user's own sign-in, under the rules and the
approval window built in `add-catalog-permissions`, is the main purpose of Snow MCP. Reference variables (for
example "Manager" or "Requested for") need a person's `sys_id`, so a people lookup is needed for the forms.

## What Changes

- New tool `snow_order_item`: orders one item with its form variables through `order_now` (quantity 1, no cart).
  - The variables are checked against the item's form before anything is sent: unknown names, missing mandatory
    values, invalid choices, dates, numbers and `sys_id`s.
  - The Read and Order rules apply. Blocked is refused with the reason; Ask opens the approval window; Allowed
    orders at once.
  - The answer holds the REQ number, the request `sys_id` and its link. Approvals inside ServiceNow still apply.
  - An order is never sent twice: a call that loses its answer is not repeated and tells the assistant to check
    the request list first.
- New tool `snow_find_user`: finds active people by name or e-mail (at most 10) for reference variables. Governed by
  the "People lookup" setting.
- New tools `snow_get_request` (one own request with its items and their approvals, by REQ or RITM number or
  `sys_id`) and `snow_list_my_requests` (own requests, open by default, paged).
- The session path gets POST for `order_now` only; every other call stays GET.
- Request and people values may be used in an encoded query only after a strict format check.
- The tool log records orders (item, outcome, REQ number, client), never form values or people found.
- `docs/planning.md`: decisions of this change (quantity 1, ordering for others through the item's own variables).

## Capabilities

### New Capabilities
- `catalog-ordering`: `snow_order_item` with variable checks, rule enforcement, approval and its answer.
- `my-requests`: `snow_get_request` and `snow_list_my_requests`.
- `people-lookup`: `snow_find_user`.

### Modified Capabilities
- `catalog-read`: the tool list of the server, POST for ordering in "Calls only through the session service", and
  the strict-format exception in "Tool input is data".

## Impact

- `src/SnowMcp.Core`:
  - `Catalog/`: `ISnowApi.PostAsync`, order client, variable check, request and people clients.
  - `Session/`: `SessionSnowApi.PostAsync` without the reconnect retry once the request was sent.
  - `Tools/`: four new tools, approval gate use in the executor, log fields.
- `src/SnowMcp.Server`: creates the approval gate for `--stdio` and passes it to the executor.
- No Manager change: the approval window from `add-catalog-permissions` is used as it is.
- No new package.
- Docs: `docs/development.md` tool table, `docs/planning.md` final-test list.

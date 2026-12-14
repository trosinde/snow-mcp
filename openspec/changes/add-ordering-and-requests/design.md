# Design

## Context

- `catalog-read` gives three read tools over `ISnowApi.GetAsync`; `ToolExecutor` resolves Read with `ReadFilter`
  and the tool settings, and already maps `snow_find_user` to "People lookup".
- `add-catalog-permissions` built Order resolution (`PermissionResolver.Item` with `OrderRuleText`), the
  `ApprovalGate` (server side of the Manager pipe) and the approval window. Nothing calls the gate except
  `approval-demo`.
- The session service already allows GET and POST below `/api/` and runs both inside Edge with `X-UserToken`
  (spike 1: `order_now` with body `{"sysparm_quantity":1,"variables":{…}}` returns `number`, `sys_id`,
  `request_id`, `table`).
- `SessionSnowApi.GetAsync` reconnects once and repeats the call when the pipe broke. That is safe for GET, not for
  an order.
- Spike 3 used the dynamic filter `DYNAMIC90d1921e5f510100a9ad2572f2b477fe` ("me") in encoded queries.

## Goals / Non-Goals

**Goals:**
- Order one item with checked variables under the rules, with approval for Ask, never twice.
- Follow own requests (one in detail, a paged list).
- Find people for reference variables.

**Non-Goals:**
- No cart, no quantity, no attachments, no cancelling or changing a request.
- No `snow_list_my_approvals` (next change).
- No Manager change and no log page.

## Decisions

**D1 POST without retry.** `ISnowApi` gets `PostAsync(path, jsonBody, ct)`. `SessionSnowApi.PostAsync` connects
(and may start the service) like GET, but when the pipe breaks after the request was written it throws
`OrderOutcomeUnknownException`; it reconnects and retries only when the connect itself failed before anything was
sent. The tool turns that exception into the "may have been placed" text. `FakeSnowApi` records POSTs with body.

**D2 Order flow** (`OrderTool`):
1. Check `sys_id`; load the item (`CatalogClient.ItemAsync`) for name, price, variables and categories.
2. Place the item, loading unknown categories even without a category Read rule (at most 10 loads, as in
   `ReadFilter`), because Order depends on the place. Read Blocked → not-found text.
3. `VariableCheck` against the form (D3). Problems → one message, no window.
4. Resolve Order. Blocked → refused with `OrderRuleText`. Ask → approval request (D4). Allowed → go on.
5. `POST order_now` with `{"sysparm_quantity":"1","variables":{name: string}}`; all values sent as strings
   (booleans `true`/`false`).
6. Answer from `result.request_number` or `result.number`, `result.request_id` or `result.sys_id`.

**D3 Variable check.** A pure function over `ItemDetail.Variables` (flattened through containers with readable
fields): input variables only; names compared case-sensitively; problems collected in form order, unknown names
last. Types as in the spec; `lookup_select_box` and `lookup_multiple_choice` are checked against their choices only
when ServiceNow returned choices, else as text. `masked` is refused as not supported (passwords do not belong in an
assistant). Mandatory attachment or mandatory unreadable container → "cannot be ordered here".

**D4 Approval request.** Built from the item and checked values:
- `CatalogPath`: catalog title and category titles of the first known chain from `CatalogTree`, joined with ` / `;
  `Place in the catalog unknown` when none.
- `Rule`: `OrderRuleText`.
- `Person`: name of the `requested_for` value or of a `sys_user` reference named `requested_for`, else `you`.
- `Values`: label and display value; choice labels from the form; `sys_user` references resolved with
  `GET /api/now/table/sys_user/<sys_id>?sysparm_fields=name` (at most 5 lookups, failures shown as the `sys_id`).
  This display lookup is not the people-lookup tool and ignores its setting: it shows values the assistant already
  sent.
- The gate is created once per server process (`ApprovalGate` over `NamedPipeConnector(UserPipes.ManagerPipe)`,
  timeout from `SessionTiming.Approval`), passed to `ToolExecutor` as `IApprovalGate`, and given the client name.

**D5 Request queries.** Encoded queries are built from constants plus checked values only:
- mine: `requested_forDYNAMIC<me>^ORopened_byDYNAMIC<me>` (`^OR` binds to the condition before it).
- one by number: `number=<REQ…>^` + mine on `sc_request`; RITM: `number=<RITM…>^request.requested_forDYNAMIC<me>^ORrequest.opened_byDYNAMIC<me>` on `sc_req_item`, then the request by its `sys_id`.
- one by `sys_id`: `sys_id=<id>^` + mine.
- list: mine + `^active=true` unless `include_closed`, `^ORDERBYDESCopened_at`, `sysparm_limit`, `sysparm_offset`.
- items: `sc_req_item?sysparm_query=request=<sys_id>` (at most 20), approvals:
  `sysapproval_approver?sysparm_query=sysapproval=<ritm sys_id>` with `sysparm_display_value=true` and fixed
  `sysparm_fields`.
- Item names of a request are filtered through `ReadFilter.CanSeeItem` with the raw `cat_item` `sys_id`
  (`sysparm_display_value=all` gives both).

**D6 People query.** `sys_user?sysparm_query=active=true^nameLIKE<q>^ORemailSTARTSWITH<q>&sysparm_fields=sys_id,name,email,department&sysparm_display_value=true&sysparm_limit=10`. The character check (no `^`, `=`, `,`) keeps the value a
single condition value. Results are not cached.

**D7 Tool metadata.** `ToolDefinition` gets `ReadOnly` (default true); `snow_order_item` sets false, and the MCP
mapping sends `ReadOnlyHint`, `DestructiveHint = false`, `IdempotentHint = false`, `OpenWorldHint = true` for it.
Server instructions add: order only when the user asked for it, show what will be ordered first, and never retry an
order whose outcome is unknown.

**D8 Log.** `ToolLog.Write` gets an optional `detail` (for orders `ordered REQ…`, `denied`, `timed out`, `blocked`,
`refused`) and `rule`. The handler sets them through `ToolInvocation`. Values and people never reach the log.

## Risks / Trade-offs

- [Order placed but answer lost] → no retry (D1), text points to `snow_list_my_requests`.
- [Assistant orders something the user did not intend] → default Order Blocked, Ask window, instructions (D7).
- [Variable types the check does not know] → sent as text; ServiceNow checks again and its error is passed on.
- [Dot-walked dynamic filter for RITM not accepted by the instance] → fallback query by RITM number alone, then the
  ownership check on its request; checked in the final manual test.
- [Prompt injection through catalog texts or ServiceNow error messages] → returned as data only; the server
  instructions say so; nothing from a response becomes a path or a query.

## Migration Plan

None: new tools only; existing rule files stay valid. Rollback is the previous release.

## Open Questions

- Does `order_now` on the instance need `sysparm_requested_for` when the form has no `requested_for` variable?
  Spike 1 ordered without it; checked in the final manual test.

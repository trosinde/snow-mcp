## Context

Spike 3 (docs/spikes/03-pending-approvals.md) read the user's pending approvals inside Edge: `sysapproval_approver`
with the "me" filter, raw `document_id` to `sc_req_item`, variables from `sc_item_option_mtom`, portal link
`?id=approval&table=sysapproval_approver&sys_id=`. Open from the spike: the direction of `sys_user_delegate`.
The setting "Approvals" (`permissions.json`, Manager switch, executor mapping `snow_list_my_approvals`) exists
since `add-catalog-permissions`. All calls are GET through the session service, like `RequestClient`.

## Goals / Non-Goals

**Goals:** one read-only tool that lists what waits for the user, with enough detail to decide, and a link to
decide in ServiceNow; a `since` filter for a morning routine run by the assistant.

**Non-Goals:** approving or rejecting; a scheduler or notification in the Manager; details of non-catalog
approvals (change, other tables) beyond the display text of the approved record.

## Decisions

### D1 Delegators first, then one approval query
1. `GET sys_user_delegate?sysparm_query=delegate<Me>^approvals=true`, fields `user,starts,ends`, raw values,
   limit 50. Keep rows whose `starts`/`ends` enclose now (empty = open); compare in UTC.
2. `GET sysapproval_approver?sysparm_query=state=requested^approver<Me>^ORapproverIN<ids>[^sys_created_on>=<since>]^ORDERBYDESCsys_created_on`,
   fields `sys_id,approver,source_table,document_id,sysapproval,sys_created_on,due_date`,
   `sysparm_display_value=all` (raw `document_id` and display text in one answer, unlike the spike's two calls).
`<Me>` is `RequestClient.Me`; `<ids>` are `sys_id`s checked by `SysIds`. `on_behalf_of` is set when the raw
`approver` is one of the delegators. Without delegations the `^ORapproverIN` part is left out.

Alternative: query `approver` only with "me" and ignore delegations. Rejected: the spike saw that delegated
approvals are not covered by the "me" filter.

### D2 Details in two batched calls
For the listed page: `GET sc_req_item?sysparm_query=sys_idIN<ids>` (fields `sys_id,number,cat_item,requested_for,opened_by,short_description,price`)
and `GET sc_item_option_mtom?sysparm_query=request_itemIN<ids>^ORDERBYsc_item_option.order` (fields
`request_item,sc_item_option.item_option_new.question_text,sc_item_option.item_option_new.type,sc_item_option.value`,
display values). `sc_request` entries get one `sc_request?sysparm_query=sys_idIN<ids>` call. A failed detail call
(403, missing table) leaves details out and keeps the list; a failed approval or delegation call fails the tool
with the usual session text. At most 5 GETs per page (delegations, approvals, RITMs, form values, requests).

Masked fields (type 25) and empty values are left out. Hidden items: `call.Filter.CanSeeItem(cat_item)` exactly as
in `RequestTools` (item rules and the places known from the cache). No extra catalog call per item: an approval is
about another person's request, and the link stays so the user can decide in ServiceNow.

### D3 `since`
Accept `YYYY-MM-DD` or `YYYY-MM-DDThh:mm:ssZ` by regex plus `DateTime.TryParseExact` (invariant, UTC); write it
into the query as `yyyy-MM-dd HH:mm:ss`. Assumption: the Table API compares date-time literals in UTC (not yet seen on the instance);
checked again at the final manual test (planning list). Nothing else from the caller enters the query.

### D4 Answer
```json
{ "approvals": [ { "sys_id": "…", "type": "sc_req_item", "document": "RITM0010001", "created": "2026-12-11 07:30:00",
  "age_days": 3, "due_date": "…", "on_behalf_of": "Max Muster", "url": "…", "number": "RITM0010001", "item": "Laptop",
  "requested_for": "Max Muster", "opened_by": "…", "short_description": "…", "price": "…",
  "values": [ { "label": "Model", "value": "14 inch" } ] } ], "next_offset": 20 }
```
`age_days` = whole days since `sys_created_on` (UTC) by the executor's `TimeProvider`. `next_offset` as in
`snow_list_my_requests`. Result count for the log = entries.

### D5 Code layout
`Catalog/ApprovalClient.cs` (queries, records, `SinceFilter`), `Tools/ApprovalTools.cs` (definition, answer),
`SnowLinks.Approval`. The executor's tool list adds `ApprovalTools.All`; `ToolSetting` already maps the tool.
Server instructions: "snow_list_my_approvals lists approvals waiting for the user; approving happens in ServiceNow
through the url." Tool annotations: read-only, idempotent (existing `ToolDefinition.ReadOnly`).

## Risks / Trade-offs

- Delegation direction unverified → `delegate` = user is the documented ServiceNow meaning; final manual test
  lists one delegated approval; if wrong, swap the field in one constant.
- `sys_created_on` literal time zone → final manual test with `since` of today.
- Approval of a non-catalog record shows only `document` → enough to decide whether to open the link.
- Many approvals → paging; morning routine uses `since`.

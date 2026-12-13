# Spike 3: Read my pending approvals

Date: 2026-12-13 · Status: **done** · Predecessor: [Spike 1](01-browser-session-access.md)

Goal: the MCP server can list the approvals waiting for **me** in ServiceNow, so a morning routine of the assistant can present them. Read-only: this spike approves, rejects or changes nothing.

## Questions
| # | Question | Decides |
|---|---|---|
| Q1 | Can I read my pending approvals with the browser session? `GET /api/now/table/sysapproval_approver?sysparm_query=approverDYNAMIC90d1921e5f510100a9ad2572f2b477fe^state=requested` (`DYNAMIC…` = "me", the same filter as in spike 1) | Whether the tool is possible |
| Q2 | Which fields does an entry give, and can the approved record be read too? `sysparm_display_value=true`, fields `sys_id, state, sys_created_on, due_date, source_table, document_id, sysapproval, approval_source` | Content of the tool answer |
| Q3 | For catalog approvals (`source_table` = `sc_req_item` or `sc_request`): can I read item name, requested for, opened by, short description, price and variables of the approved record? `GET /api/now/table/<source_table>/<document_id>`, variables via `/api/sn_sc/servicecatalog/items/<cat_item>` or `sc_item_option_mtom` | Whether the assistant can say *what* is to be approved |
| Q4 | Do approvals delegated to me show up? Check `sys_user_delegate` (own delegations) and whether delegated approvals appear in Q1 or need `approver IN (me, delegators)` | Completeness |
| Q5 | Which portal link opens the approval? Try `/<portal>?id=approval&table=sysapproval_approver&sys_id=<sys_id>` and the classic `/sysapproval_approver.do?sys_id=<sys_id>` | Link in the tool answer |
| Q6 | How many entries, and how long does the query take? | Paging, morning routine |

## Steps
1. Use the same signed-in session as in spike 1 or 2 (cookies + `X-UserToken`, never printed).
2. Run Q1 with `sysparm_limit=50`. Print count and, per entry, only `source_table`, `state`, age in days and whether `due_date` is set.
3. Q2 for the first 3 entries: print the field **names** that are filled, no values.
4. Q3 for up to 3 catalog approvals: print which of item name, requested for, opened by, short description, price, variables were readable (yes/no).
5. Q4: count of own delegations (`/api/now/table/sys_user_delegate?sysparm_query=delegate=javascript:gs.getUserID()`, or with the `DYNAMIC` filter on `delegate`) and whether a delegated approval appears in Q1.
6. Q5: open both link forms for one approval in the browser; note which one shows the approval with Approve/Reject.
7. Q6: count and response time of step 2.

## Evaluation
| Result | Consequence |
|---|---|
| Q1 OK | Tool `snow_list_my_approvals` as planned |
| Q1 403 | ACL blocks the table for the user → check `/api/now/table/sysapproval_approver` via the portal widget data or the "My approvals" portal page; else drop the tool and raise it with the ServiceNow team |
| Q3 OK | Answer shows what is to be approved (item, for whom, price, form values) |
| Q3 403 | Answer shows only number and short description from `sysapproval` display value |
| Q4 delegated missing | Query `approver IN (me, delegators)` |
| Q5 | Store the working link form per instance |
| Q6 > 50 or slow | Paging and a "since" filter for the morning routine |

## Results
| Question | Result | Note |
|---|---|---|
| Q1 | **OK** | Status 200 as `fetch` inside Edge (outside Edge not possible, see spike 2 Q1). 1 pending approval for me, `source_table` = `sc_req_item`, state Requested, `due_date` set. |
| Q2 | **OK** | Filled fields: `sys_id, sys_created_on, sysapproval, due_date, state, document_id, source_table`. `approval_source` was empty. With `sysparm_display_value=true` `document_id` is display text; read the raw `document_id` (sys_id) in a second call. |
| Q3 | **OK** | Raw `document_id` → `sc_req_item/<id>`: item, requested for, opened by, short description and price readable. Variables via `sc_item_option_mtom`: status 200, 10 entries. |
| Q4 | **Partly clear** | `sys_user_delegate` readable (200, 9 rows; direction delegate/delegator not checked). Without the approver filter 50 (= the limit) pending approvals are visible, so the "me" filter is needed and delegated ones must be checked separately: use `approver IN (me, delegators)`. |
| Q5 | **Portal link** | `/sp?id=approval&table=sysapproval_approver&sys_id=<id>` shows Approve and Reject. The classic `/sysapproval_approver.do?...` redirects to the Next Experience frame and was empty on load. Not tested: other portal names. |
| Q6 | **Fast** | 1 entry, 171 ms for the list query. |

**Consequence:** tool `snow_list_my_approvals` is possible as planned, running inside the browser (pipe service).

Run it with the Copilot prompt [`.github/prompts/spike-03.prompt.md`](../../.github/prompts/spike-03.prompt.md).

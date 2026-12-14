# Tasks

## 1. POST path

- [x] 1.1 `ISnowApi.PostAsync`, `SessionSnowApi.PostAsync` without retry after send (D1), `FakeSnowApi` POST recording – verify: `SessionSnowApiTests.Post_is_not_repeated_after_the_pipe_broke`, `SessionSnowApiTests.Post_reconnects_when_nothing_was_sent`

## 2. Ordering

- [x] 2.1 `VariableCheck` (D3) for every type in the spec, problems in one message, attachment and container refusals – verify: `VariableCheckTests` (one test per spec scenario plus each type)
- [x] 2.2 Order client: body, answer parsing, ServiceNow error text (500 characters) – verify: `OrderClientTests` with fixtures `order-now.json` and `order-now-400.json`
- [x] 2.3 `snow_order_item` flow (D2): Read, check, Order rule, Ask through `IApprovalGate` (D4, fake gate), answer and log (D8) – verify: `OrderToolTests` (default blocked text, Allowed orders once, Ask approved orders, denied/timeout/no Manager order nothing, pipe break text, values not in log, approval request fields and person `you` / Max Muster)
- [x] 2.4 Server creates the gate for `--stdio`, passes the client name; tool metadata (D7) and instructions – verify: `McpSetupTests.Server_name_and_seven_tools_only_ordering_writes` (seven tools, only `snow_order_item` not read-only, instructions text)

## 3. Requests and people

- [x] 3.1 Request clients and `snow_get_request` (REQ, RITM, `sys_id`, not-yours text, hidden items) – verify: `RequestToolTests` with fixtures `sc-request.json`, `sc-req-item.json`, `approvals.json`; asserts the exact encoded queries
- [x] 3.2 `snow_list_my_requests` (open by default, `include_closed`, paging, links) – verify: `RequestToolTests`
- [x] 3.3 `snow_find_user` (character check, query, at most 10, not cached, log without term, People lookup Blocked) – verify: `PeopleToolTests`

## 4. Docs and checks

- [x] 4.1 `docs/development.md` tool table and ordering notes; `docs/planning.md` decisions and final-test list (order with Allowed and with Ask, request status, people lookup, RITM query, `sysparm_requested_for`) – verify: owner reads them at the final manual test
- [ ] 4.2 Full run – verify: `dotnet test --solution SnowMcp.slnx`, `openspec validate --all --strict`, CI green on Windows and Linux, `git diff main -- Directory.Packages.props` empty

## Workflow follow-up

- Final manual test (docs/planning.md): one real order with Ask and `Order`, one denied, `snow_get_request` on it, `snow_find_user` for a colleague.
- After merge: `openspec archive add-ordering-and-requests`.

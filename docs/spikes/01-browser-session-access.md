# Spike 1: REST access with the browser session (done)

Date: 2026-12-13 · Result: **confirmed inside the browser context**

## Question
Can an MCP server use the user's normal SSO sign-in (no API key, no OAuth client from an admin) to read the service catalog and order items?

## Hypothesis
ServiceNow REST accepts **session cookie + `X-UserToken`** (the anti-CSRF token `g_ck` of the signed-in browser session) instead of Basic/OAuth. Then the MCP can use the official APIs instead of scraping forms.

## How it ran
`fetch` calls inside the signed-in session on `https://<instance>.service-now.com/sp`, executed through the intranet scraper (Edge profile with SSO). `g_ck` came from `window.g_ck`. Cookies and token were never printed. Read tests as in [Test-SnowAccess.ps1](Test-SnowAccess.ps1).

## Results
| Test | Status | Result |
|---|---|---|
| 0 No auth (control) | 401 | "User is not authenticated" – instance is not open |
| 1 Current user (`/api/now/ui/user/current_user`) | 200 | OK |
| 2 Catalogs (`/api/sn_sc/servicecatalog/catalogs`) | 200 | OK |
| 3 Item search "software" | 200 | OK |
| 4 Item search "onboarding" | 200 | OK |
| 5 Own requests (`sc_req_item`) | 200 | OK |
| 6 Own incidents | 200 | OK |

Findings:
- Item search: `/api/sn_sc/servicecatalog/items?sysparm_text=<term>`.
- Item details and variables: `/api/sn_sc/servicecatalog/items/<sys_id>` returns name, type, mandatory flag and choice values. Reference variables expect a `sys_id` (users resolvable via `/api/now/table/sys_user`).
- Container variables (e.g. onboarding items) hide their input fields; these need a deeper read.
- **Ordering works:** `POST /api/sn_sc/servicecatalog/items/<sys_id>/order_now` with session and `X-UserToken`, no cart needed. Body `{"sysparm_quantity":1,"variables":{...}}`. Response: `sys_id`, `number` (REQ…), `request_id`, `table: sc_request`. A real request was created during the spike.
- Status can be read via `GET /api/now/table/sc_request/<sys_id>` and `sc_req_item?sysparm_query=request=<sys_id>`. Approvals: `sysapproval_approver` filtered by `sysapproval=<RITM sys_id>`.

## Not yet tested
- Session outside the browser (other process, user agent) → [Spike 2](02-session-outside-browser.md).
- Session lifetime and `g_ck` rotation → Spike 2.
- Cancelling a request.
- Approval by IT security / ServiceNow platform team.

## Note on the intranet scraper
Its service was first not listening on its pipe although ten adapter processes ran; restarting fixed it. The first call after start failed with "Execution context was destroyed" (SSO redirect); `waitStrategy: "load"` with `preWaitMs: 8000` worked.

# Messages and troubleshooting

Messages appear in three places: on the page “Connection” (“Last result” and below “Connect & load catalog”), in the answer of the assistant (it passes on the server's text), and in the column “Error” of the call details on the page “Log”. Values in angle brackets are filled in.

## Connection and sign-in

| Message | Cause | Fix |
|---|---|---|
| “No ServiceNow instance configured. Set instanceUrl in %APPDATA%\SnowMcp\settings.json.” | No instance set | Enter it on the page “Connection” and click “Connect & load catalog”. |
| “Enter the URL as https://<host>, without a path.” | The URL has a path, query, `http://` or a typo | Enter only `https://` and the host, e.g. `https://snow.example.local`. |
| “Portal path: 1 to 40 letters, digits, - or _.” | Invalid portal path | Enter only the path, e.g. `sp`, without slashes. |
| “Settings not saved: <cause>” | `settings.json` is not valid JSON or cannot be written | Fix or delete `%APPDATA%\SnowMcp\settings.json`, then connect again. |
| “Connected to <host>.” | Success | – |
| “ServiceNow answered <status> for the current user.” | ServiceNow refused the test call, e.g. 401 or 403 | “Sign in again”; check in your normal browser that you can open the portal. |
| “Microsoft Edge not found” (pill “Edge not found”) | Microsoft Edge is not installed | Install Edge (your IT). |
| “Sign-in to <host> did not finish within 2 minutes.” | The company sign-in waited for a confirmation (MFA) that did not come, or the sign-in page could not load | Try again and confirm in the Edge window when it appears. Check that the instance opens in your normal browser. If it persists: “Sign out & forget session” and try again. |
| “Snow MCP session service did not answer within 15 s: <cause>” | The session service did not start, e.g. blocked by AppLocker/WDAC or by an antivirus | Check that `snow-mcp.exe` may run ([Installation](03-installation.md#applocker-and-wdac)). Look into `%LOCALAPPDATA%\SnowMcpData\logs\service-<date>.log`. |
| “Edge session could not be removed: <cause>” | “Sign out & forget session” could not delete the Edge profile, e.g. a file is in use | Wait a moment and try again; if it persists, exit the Manager and the AI clients and delete `%LOCALAPPDATA%\SnowMcpData\EdgeProfile`. |
| “Only GET and POST below /api/ on the configured instance are allowed.” | Internal guard of the session service | Report it as a bug. |
| “Catalog cache could not be emptied.” | The cache file was locked during an instance change | Click “Refresh” on “Catalog & permissions”. |

## Rules and approval

| Message | Cause | Fix |
|---|---|---|
| “Ordering <item> is blocked in Snow MCP Manager (<rule>).” | The effective Order rule of the item is Blocked, e.g. “Blocked, default” | Intended. To allow it, set the item or its category to “Ask” (or the item to “Allowed”) and “Save”. |
| “<tool> is blocked in Snow MCP Manager.” | “People lookup” or “Approvals” is Blocked | Set it to “Allowed” on “Catalog & permissions” and “Save”. |
| “Denied by the user.” | You chose “Deny”, closed the window, or exited the Manager | – |
| “No answer – denied after 2 minutes.” | Nobody answered the approval window in time | Ask the assistant to order again and answer the window. |
| “Snow MCP Manager is not running – approval not possible.” | The item needs “Ask”, but the Manager is not running | Start Snow MCP Manager from the Start menu, then ask the assistant to try again. |
| “The permissions file %APPDATA%\SnowMcp\permissions.json is damaged. Open Snow MCP Manager to fix it.” | `permissions.json` cannot be read; every call is refused | Open “Catalog & permissions”, set the rules again and “Save”. |
| “Catalog item <sys_id> not found or not visible to you.” | The item does not exist, you may not see it in ServiceNow, or it is hidden by your rules (Read Blocked) | Check the item in the portal and your Read rules. |
| “Category <sys_id> not found or not visible to you.” / “Catalog <sys_id> not found or not visible to you.” | as above for categories and catalogs | as above |

## Ordering

| Message | Cause | Fix |
|---|---|---|
| “Variables not valid: <problems>” | The form values do not fit the form, e.g. “model (Model) is mandatory.” or “model: "15" is not one of 14, 16.” | The assistant corrects the values (it gets the full list) and orders again. |
| “<item> cannot be ordered here: <reason>. Order it in ServiceNow: <url>” | The form needs an attachment, a masked (password) field, or has mandatory fields Snow MCP cannot read | Order it in the portal through the link. |
| “ServiceNow refused the order (HTTP <status>): <message>” | ServiceNow did not accept the order, e.g. a server-side check of the form | Read ServiceNow's message; often a value the portal would also reject. |
| “No answer from the session service. The order may have been placed – check snow_list_my_requests before ordering again.” | The connection broke after the order was sent | Ask “Which of my requests are open?” before ordering again. Snow MCP never repeats an order by itself. |
| “Request <number> not found or not yours.” | The request does not exist or is neither requested by you nor for you | Check the number. |

## Arguments

These go to the assistant, which usually corrects the call itself:

| Message | Meaning |
|---|---|
| “query must have 2 to 100 characters.” | Search text too short or too long |
| “query must have 2 to 80 characters.” / “query may contain letters, digits, spaces and . - ' @ _ only.” | People search |
| “limit must be between 1 and 50.” / “offset must be 0 or more.” | Paging |
| “request must be a REQ or RITM number or a sys_id.” | `snow_get_request` |
| “since must be a date like 2026-12-14 or a UTC time like 2026-12-14T08:00:00Z.” | `snow_list_my_approvals` |
| “variables must be an object of variable names and values.” | `snow_order_item` |
| “Unknown argument: <name>.” | An argument the tool does not have |
| “ServiceNow answered <status> for <what>: <message>” / “ServiceNow did not answer with JSON for <what>.” | ServiceNow returned an error or a page instead of data, e.g. a maintenance page |

## Common problems

**The client says the server does not start.** Check the path in the client's entry (page “MCP clients”, status “set up”), and that `snow-mcp.exe` may run (AppLocker/WDAC). Run `snow-mcp.exe check` in a terminal from the program folder; it prints “Connected to <host>.” or the error.

**The first call takes long.** The session service starts Edge and signs in; that can take some seconds, plus your time for an MFA confirmation. Later calls are fast until Edge closes after 10 minutes without calls.

**An Edge window appears.** The company sign-in asks for a confirmation. Confirm it; the window hides again. The pill on “Connection” reads “Waiting for confirmation” meanwhile.

**The assistant cannot find an item that is in the portal.** Check “Catalog & permissions” with “Show: Hidden (Read blocked)”: the item, its category or its catalog may be hidden. Also check the portal path on “Connection” if the links open the wrong page.

**An order did not ask me.** The item's effective Order is “Allowed” (an override on the item). Look at the column “Effective” and the tooltip.

**Edge processes after exit.** Edge of Snow MCP closes 10 minutes after the last call and with the session service, 30 s after the last client. Leftovers of a crash are ended on the next start. Your own Edge windows are never touched.

**Start from scratch.** “Sign out & forget session” on “Connection” removes the stored sign-in; the next call signs in again.

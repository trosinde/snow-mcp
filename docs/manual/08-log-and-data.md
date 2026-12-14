# Log and data

## The page “Log”

“Every tool call of the last 30 days, with its rule and result.” Newest first, updated live while the page is shown.

![Log page: tool calls with result and rule, details of an order with its REQ number](images/log.png)

| Column | Content |
|---|---|
| “Time” | Local time of the call |
| “Client” | The AI client, e.g. “Claude Code” (“–” if unknown) |
| “Tool” | e.g. `snow_order_item` |
| “Result” | see below; “(asked)” when the call went through the approval window |
| “Rule” | The Order rule of an order, e.g. “Ask, inherited from the category Software” |
| “Duration” | e.g. “41.2 s” (an order with Ask includes your time to decide) |

Results:

| Result | Meaning |
|---|---|
| “OK” | The tool ran |
| “ordered REQ0010001” | An order was placed; the REQ number |
| “denied” | You chose “Deny” or closed the approval window |
| “timed out” | No answer in the approval window within 2 minutes |
| “blocked” | Order Blocked, or the tool is blocked (People lookup, Approvals) |
| “refused” | The form was not valid, the item cannot be ordered here, or ServiceNow refused the order |
| “error” | Anything else: bad argument, no instance, Manager not running, sign-in failed, outcome unknown |

The search field (“Tool, client, REQ or sys_id”) and the result filter (“All results”, “OK”, “Ordered”, “Asked”, “Denied”, “Timed out”, “Blocked”, “Refused”, “Error”) work together.

Select a call to see its details on the right: time, client, tool, result, rule, number of results, duration, the error text and, where they apply, the item and the request as links into ServiceNow.

“Export” saves the rows shown (with filter and search) as CSV, e.g. `snow-mcp-log-20261214.csv`, and reports “<n> entries exported.”

## What is logged – and what never

Each tool call adds one line to `%LOCALAPPDATA%\SnowMcpData\logs\calls-<yyyyMMdd>.jsonl` (UTC date): time, tool, client, result, error text, number of results, duration, and only where they apply the `sys_id` of the item or request, the rule, whether it was asked, and the REQ number with its `sys_id`.

**Never logged:** “Cookies, tokens, search terms, form values and people are never logged.” Approvals and requests appear only as counts or by number. The name shown on the page “Connection” is never written anywhere.

## Retention

Log files older than 30 days are deleted – by the MCP server at its start and by the Manager at its start and once a day. The 30 days are fixed. Everything stays local on your computer; nothing is sent anywhere.

## Where your data is

| Folder / file | Content | Kept on update / uninstall |
|---|---|---|
| `%APPDATA%\SnowMcp\settings.json` | instance URL and portal path | yes |
| `%APPDATA%\SnowMcp\permissions.json` | your Read and Order rules, People lookup, Approvals | yes |
| `%APPDATA%\SnowMcp\update.json` | update source (optional) | yes |
| `%LOCALAPPDATA%\SnowMcpData\EdgeProfile\` | the Edge profile of the session service with the ServiceNow session cookies | yes (delete with “Sign out & forget session”) |
| `%LOCALAPPDATA%\SnowMcpData\catalog-cache.json` | names and places of loaded catalogs, categories and items (at most 20 000 items) | yes |
| `%LOCALAPPDATA%\SnowMcpData\logs\calls-*.jsonl` | the tool call log | yes, 30 days |
| `%LOCALAPPDATA%\SnowMcpData\logs\service-*.log` | the session service's own log: operation, method, path without query, status, duration, and for a failed call its error text | yes, 30 days |
| `%LOCALAPPDATA%\SnowMcp\` | the program | replaced on update, removed on uninstall |

The **session** – ServiceNow's cookies and the page token – exists only inside the Edge profile of the session service and, for the token, only in the memory of that Edge. Snow MCP never reads, copies, logs or returns it. It is never in a log, the cache, the settings, a tool answer, an error message or a client configuration.

The **catalog cache** holds catalog metadata only: no forms, no form values, no people, no requests, no approvals. A damaged cache file is moved aside to `.bad` and rebuilt.

Snow MCP has no telemetry. The Manager talks only to your ServiceNow (through the session service) and to your update source, if you configured one.

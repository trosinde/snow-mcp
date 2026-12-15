# Overview

## What Snow MCP Manager does

Snow MCP Manager lets your AI assistant work with the **ServiceNow service catalog** for you: find the right catalog item, read its form, order it with the values you agreed on, follow your requests and list the approvals that wait for you. Typical uses are software licences, onboarding, hardware and access requests.

You ask in plain language, for example:

```text
I need Microsoft Visio for the process diagrams of the onboarding project. Find the item and order it for me.
```

The assistant searches the catalog, reads the form, asks you for missing values and orders the item. Whether it may order at all is your decision: per catalog, category and item you set **Read** and **Order** rules. By default the assistant may read the catalog but order **nothing**.

What Snow MCP Manager does not do: cancel or change requests, approve or reject anything, or touch incidents, changes or anything else outside the service catalog. Pending approvals are only listed; you decide them in ServiceNow.

## How it works

![Catalog & permissions with the approval window in front](../assets/hero.png)

Snow MCP Manager has three parts. All run as your normal Windows user, without admin rights.

| Part | Program | Task |
|---|---|---|
| **Manager** | `SnowMcp.Manager.exe` | Tray app with the main window: connection and sign-in, catalog rules, log, MCP clients. Shows the approval window when the assistant wants to order an item set to “Ask”. |
| **MCP server** | `snow-mcp.exe --stdio` | Started by your AI client (one process per client). Offers the tools, checks your rules and calls ServiceNow through the session service. |
| **Session service** | `snow-mcp.exe service` | One background process per Windows user. Owns one hidden Microsoft Edge with its own profile and sends every ServiceNow call from inside the signed-in ServiceNow page. Started automatically by the first call; ends 30 s after the last client. |

There is **no API key, no password and no OAuth client**. ServiceNow accepts your session only from inside the browser, so Snow MCP uses its own hidden Edge, which signs in with your company sign-in like any browser does. If the company sign-in asks for a confirmation (MFA), the Edge window appears once; after that it runs hidden again. The session cookies stay inside that Edge profile; Snow MCP never reads them.

A call from the assistant goes like this:

1. The AI client starts `snow-mcp.exe --stdio` and calls a tool, e.g. `snow_order_item`.
2. The server checks the arguments and your rules in `permissions.json`.
3. For an order set to “Ask”, the Manager shows the approval window; you choose “Order” or “Deny”.
4. The server sends the ServiceNow call to the session service, which runs it inside Edge.
5. The answer goes back to the assistant; the call is written to the log.

## The main window

The navigation on the left has four pages:

| Page | What you do there |
|---|---|
| “Connection” | Enter the instance once, see and control the sign-in, see the catalog cache ([Connection and sign-in](04-connection-and-sign-in.md)) |
| “Catalog & permissions” | Browse the catalog and set Read and Order per catalog, category and item ([Catalog and permissions](05-catalog-and-permissions.md)) |
| “Log” | Every tool call of the last 30 days with its rule and result ([Log and data](08-log-and-data.md)) |
| “MCP clients” | Add the server to your AI assistant ([MCP clients](06-mcp-clients.md)) |

The window opens on “Connection” as long as no instance is set, otherwise on “Catalog & permissions”. The footer shows the version and the update status.

Closing the window only hides it: the Manager keeps running in the notification area of the taskbar (petrol square with a snowflake), so approval windows can still appear. Starting the Manager a second time only brings the running window to the front.

### Tray icon and menu

The icon shows the state at a glance:

| Icon | Meaning |
|---|---|
| Petrol square, no dot | Signed in, or Edge closed until the next call – all fine |
| Yellow dot | An approval window is open, or the company sign-in waits for your confirmation in Edge |
| Red dot | No instance set up, or Microsoft Edge not found |
| Grey with pause bars | All server instances stopped |

A click on the icon opens the menu, a double-click the main window. The menu shows:

- the header with the sign-in state and the number of active AI clients,
- the instance with its sign-in state – a click opens “Connection”,
- “Open manager”,
- “Open approvals (N)” – brings the open approval windows to the front, or opens the “Log” when none is open,
- “ServiceNow approvals (N) ↗” – the approvals waiting for you in ServiceNow, your own and delegated ones; a click opens your approval list in the portal. The number is read once an hour and when you open the menu; “(–)” means it could not be read yet,
- “Sign in again” – as on “Connection”,
- “Stop all server instances” – every tool call of every AI client is denied with “Paused by the user.” until you choose “Resume all server instances”,
- “Start with Windows” – the Manager starts in the tray when you sign in to Windows. The setup turns it on,
- “Exit” – ends the Manager and denies all open approval requests.

When the company sign-in asks for a confirmation, or Edge is missing, a notification appears once; a click opens “Connection”.

## Terms

| Term | Meaning |
|---|---|
| Instance | Your ServiceNow, e.g. `https://snow.example.local` |
| Portal path | The Service Portal of the instance, default `sp`; used for every link that opens an item, request or approval in your browser |
| Catalog item | Something you can order, e.g. “Microsoft Visio Standard”; it has a form with variables |
| Request | What an order creates in ServiceNow: a `REQ…` number with one requested item (`RITM…`) |
| `sys_id` | ServiceNow's 32-character id of a record; the tools use it to address items, categories and requests |
| Read | Whether the assistant may see a catalog, category or item: “Allowed” or “Blocked” |
| Order | Whether the assistant may order an item: “Allowed”, “Ask” or “Blocked” |
| Ask | Each order needs your approval in a window; no answer within 2 minutes means denied |
| MCP | Model Context Protocol, the standard through which AI clients use tools |

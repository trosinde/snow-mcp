# Connection and sign-in

The page “Connection” sets your ServiceNow instance once and shows how Snow MCP is signed in. It has three cards: “Instance”, “Sign-in” and “Catalog cache”.

## First start

On the first start no instance is set. The window opens on “Connection”, the URL field shows the hint `https://<instance>.service-now.com` and the sign-in card shows “Not configured”.

![Connection page on the first start: no instance, status Not configured](images/connection-not-configured.png)

## Enter the instance

1. In “ServiceNow URL”, enter the address of your instance, e.g. `https://snow.example.local` – only `https://` and the host name (a port is allowed), no path.
2. In “Portal path”, keep `sp` unless your company's Service Portal has another path (the part after the host in the portal address, e.g. `esc` for `https://snow.example.local/esc`). It is used only for the links that open items, requests and approvals in your browser.
3. Click “Connect & load catalog”.

The Manager then

- checks the input: wrong input shows “Enter the URL as https://<host>, without a path.” or “Portal path: 1 to 40 letters, digits, - or _.” and nothing is saved,
- writes `instanceUrl` and `portalPath` into `%APPDATA%\SnowMcp\settings.json` (comments and other entries in the file stay),
- tests the sign-in (see below) and shows “Connected to snow.example.local.”,
- loads the catalogs and their top-level categories – not the items. Items follow when you open a category on “Catalog & permissions” or when a search finds them.

If you change to another instance host, the local catalog cache is emptied first; your permission rules stay.

## How the sign-in works

![Connection page signed in: user, Edge, service and catalog cache](images/connection.png)

There is no password and no API key to enter. The first ServiceNow call starts the **session service**, which opens the instance in its own hidden Edge, with its own profile folder (`%LOCALAPPDATA%\SnowMcpData\EdgeProfile`). Your company sign-in (single sign-on) usually completes without any input; then no window appears at all.

**MFA:** if the company sign-in asks for a confirmation, the Edge window appears once. Confirm there as in any browser; after that it runs hidden again. While the window waits, the status reads “Waiting for confirmation”. If the sign-in does not finish within 2 minutes, the call fails with “Sign-in to snow.example.local did not finish within 2 minutes.” and the window closes.

The sign-in is kept in that Edge profile, so later calls – also after a restart of the computer – usually need no confirmation until your company's session expires. An expired session is renewed silently and the call repeated once.

Edge closes 10 minutes after the last call and starts again on the next call. The session service ends 30 seconds after the last MCP server disconnected. No Edge process is left behind: Edge runs tied to the service, and leftovers of a crash are ended on the next start.

## The card “Sign-in”

The pill at the top right shows the state of the session service:

| Pill | Meaning |
|---|---|
| “Signed in” | Edge runs hidden and is signed in |
| “Waiting for confirmation” | The Edge window is shown for the sign-in confirmation (MFA) |
| “Edge closed” | The service runs, Edge is closed (idle); it starts on the next call |
| “Edge not found” | Microsoft Edge is not installed |
| “Not running” | No session service is running; the next call starts it |
| “Not configured” | No instance is set |

The rows:

| Row | Content |
|---|---|
| “User” | Your name after a test, e.g. “Max Muster · from the Edge session”; “Not tested yet” before. Shown only here, never saved or logged. |
| “How” | “Hidden Edge window, company sign-in, no click needed” |
| “Session stored” | “In the Edge profile of Snow MCP · cookies never leave Edge” |
| “Edge” | e.g. “Running hidden · closes after 10 min without calls”, “Closed · starts on the next call”, “Window shown for the sign-in confirmation” |
| “Service” | e.g. “Running for snow.example.local · 2 connections”, or “Not running · starts with the first call” |
| “Last result” | Time and result of the last action, e.g. “09:14 · Connected to snow.example.local.” |

The status is refreshed every 5 seconds while the page is shown. Asking for the status never starts the service.

### Buttons

| Button | What it does |
|---|---|
| “Test connection” | Reads your user in ServiceNow through the session service (starts it if needed). Result in “Last result”, your name in “User”. |
| “Sign in again” | Closes Edge at once and tests again; Edge starts with the stored session. Use it when calls fail after a sign-in problem. |
| “Sign out & forget session” | Asks “Sign out and remove the Edge session of Snow MCP? Running calls fail; the next call signs in again.” With “Sign out”, the session service closes Edge and deletes its Edge profile, so the stored session of Snow MCP is gone. “Last result” reads “Signed out. The Edge session was removed.” |

“Sign out & forget session” does **not** end your session on the ServiceNow server (it expires there by itself), and it does not touch your normal Edge profile, your Windows or company account, the catalog cache, the log, your rules or `settings.json`. The next call signs in from scratch; MFA may ask once.

## The card “Catalog cache”

Shows how many catalogs, categories and items Snow MCP has stored locally (“catalogs”, “categories”, “items loaded”) and the time of the last load of this Manager (“last refresh”). “Refresh” reloads the catalogs and their top-level categories.

The cache holds names and places only (no forms, no people, no requests). It is needed so that your rules can place an item in its category. It is never the full catalog: items are loaded page by page when needed.

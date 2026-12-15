# Catalog and permissions

On the page “Catalog & permissions” you decide what the assistant may **see** (Read) and what it may **order** (Order), per catalog, category and item. The rules are stored in `%APPDATA%\SnowMcp\permissions.json`; every MCP server reads them on each call.

![Catalog & permissions: tree with Read and Order rules, overrides and the effective result](images/catalog.png)

## The defaults

Without any rule:

- **Read: Allowed** – the assistant may search and read the whole catalog that you can see in the portal.
- **Order: Blocked** – the assistant may order **nothing**.

So right after the installation the assistant can help you find items and fill forms, but cannot order. You open ordering step by step.

## The values

| Value | Read | Order |
|---|---|---|
| “Allowed” | The assistant sees it | The assistant orders right away, without asking |
| “Ask” | – | Each order opens an approval window; you choose “Order” or “Deny”. No answer within 2 minutes means denied. |
| “Blocked” | Invisible to the assistant, also in search results | The assistant may not order; the call is refused with the reason |
| “Inherit” | No own rule; the level above applies | No own rule; the level above applies |

Where a value can be set:

| Level | Read | Order |
|---|---|---|
| “All catalogs” (first row) | fixed: Allowed | fixed: Blocked |
| Catalog | Allowed, Blocked | – (not settable) |
| Category | Allowed, Blocked | Blocked, Ask |
| Item | Allowed, Blocked | Blocked, Ask, Allowed |

“Allowed” for Order exists only on a single item. A whole category can never be ordered without your confirmation; at most you set it to “Ask”.

## How rules combine

- **Inheritance:** catalog → category → subcategory → item. The deepest level that is set applies. An item without an own rule takes its category's rule – also an item that is added to the category later.
- **Several categories:** an item in several categories gets the strictest result of all paths (Blocked over Ask over Allowed).
- **Read blocks Order:** an item that is hidden (Read Blocked, also through its catalog or category) can never be ordered, whatever its Order rule says.
- **Unknown place:** Snow MCP knows an item's category from the catalog cache and from earlier answers. If an item's place is unknown and any category has Read Blocked, the item is treated as hidden unless it has its own Read rule – better hidden than shown by mistake.

The column “Effective” shows the result per row: “read only”, “order with approval”, “order directly” or “hidden from the assistant”. Hover over it to see the reason, e.g. “Ask, inherited from the category Software”. Inherited values are shown faded; rows with an own rule on an item show “override”.

Example from the picture:

| Row | Rule | Effective |
|---|---|---|
| “Software” (category) | Order “Ask” | its items: order with approval |
| “Microsoft Visio Standard” (in Software / Office) | inherit | order with approval (“Ask, inherited from the category Software”) |
| “Adobe Acrobat Pro” | Read “Blocked” | hidden from the assistant |
| “Snagit” | Order “Allowed” | order directly |
| “Hardware” (category) | inherit | read only (Order Blocked by default) |
| “Technical Catalog” | Read “Blocked” | everything in it hidden |

## Working with the page

- **Tree:** the table “Catalog / category / item” starts with “All catalogs”, then your catalogs with their top-level categories. Click the arrow of a category to open it: its subcategories and the first 50 items are loaded. “Load 50 more · <n> not loaded” loads the next page.
- **Links:** every category and item name opens it in the portal in your default browser (`https://<instance>/<portal>?id=sc_cat_item&sys_id=<sys_id>`).
- **Search:** type into “Search in ServiceNow, e.g. visio, onboarding, license” and press Enter or “Search”. The search runs in ServiceNow, so it also finds items that were never loaded; the hits appear in “Search results” with their rules, and you can set rules right there. Esc clears the search.
- **Show:** filters the loaded rows: “All”, “Orderable only”, “Overrides only”, “Hidden (Read blocked)”. Matching rows are shown with their parents.
- **Refresh:** reloads the catalogs and their top-level categories.
- **Cache line:** “Cache: <n> catalogs · <n> categories · <n> items loaded · refreshed <hh:mm>”.

![Search for “visio” with its hits and their rules](images/catalog-search.png)

## Tool settings

Below the tree are two settings for tools that do not belong to a catalog item. Both are read-only tools, so there is no “Ask”:

| Setting | Tool | Values | Default |
|---|---|---|---|
| “People lookup” | `snow_find_user` (find a person for a form field such as “Requested for”) | Allowed, Blocked | Allowed |
| “Approvals” | `snow_list_my_approvals` (list approvals waiting for you) | Allowed, Blocked | Allowed |

Blocked hides the tool from the assistant; a call is refused with e.g. “snow_find_user is blocked in Snow MCP Manager.”

## Save and unsaved changes

Changes take effect only after **“Save”**. Running MCP servers use the new rules on their next call; no restart is needed.

If you leave the page or close the window with unsaved changes, the Manager asks “Save changes to the permissions?” with “Save”, “Discard” and “Cancel”.

If `permissions.json` is damaged (e.g. edited by hand), every tool call is refused with “The permissions file %APPDATA%\SnowMcp\permissions.json is damaged. Open Snow MCP Manager to fix it.” and the page shows the same message. Set your rules again and save; this writes a valid file.

## The approval window (Ask)

When the assistant orders an item whose effective Order is “Ask”, the Manager shows an approval window at the bottom right of the screen, near the tray. It does not take the focus away from your work.

![Approval window: Claude Code wants to order Microsoft Visio Standard for Max Muster](images/approval.png)

It shows:

- the header “Snow MCP – Approval” with the countdown, e.g. “Denied in 1:42”,
- the badge “Ask · Order” and the tool `snow_order_item`,
- the title “<client> wants to order «<item>» for <person>”; the item name opens the item in ServiceNow,
- “Catalog” (where the item is), “Rule” (e.g. “Ask, inherited from the category Software”), “Ordered as” (“You, through your sign-in”) and “Price”,
- “Form values”: every value the assistant filled in,
- “What happens”: “A real request is created in ServiceNow (REQ number returned to the assistant).”, “Approvals in ServiceNow still apply.”, “The order is written to the log.”

Choose **“Order”** to place exactly this order, or **“Deny”**. Closing the window or Esc counts as Deny. Without an answer within 2 minutes the order is denied. The assistant then gets “Denied by the user.” or “No answer – denied after 2 minutes.”

There is no “Always allow”: the window decides only this one call. To let the assistant order an item without asking, set its Order to “Allowed” on this page.

Several requests get windows of their own, stacked from the bottom right. The Manager must be running for “Ask”: if it is not, the order is refused with “Snow MCP Manager is not running – approval not possible.” Start the Manager and ask the assistant to try again. With “Start with Windows” in the tray menu (on after setup) the Manager is always there. “Exit” in the tray menu denies all open requests.

Try the window without ordering anything (from the program folder):

```powershell
snow-mcp.exe approval-demo
```

It sends a sample request (“Sample item” for “Max Muster”) to the Manager and prints “Approved.” or the outcome.

## Approvals inside ServiceNow

Your rules in Snow MCP come **in addition** to the approvals of ServiceNow. An order placed by the assistant goes through the same approval flow in ServiceNow as an order from the portal (e.g. your manager approves a licence). The answer to the assistant says “Approvals in ServiceNow may still be needed.”

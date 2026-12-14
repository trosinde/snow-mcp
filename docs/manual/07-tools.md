# Tools

The MCP server `servicenow` offers eight tools. You do not call them yourself: you ask in plain language and the assistant picks the tool. This chapter shows what each tool does, which rule applies and what you can ask.

| Tool | What it does | Rule |
|---|---|---|
| `snow_search_items` | Search catalog items in ServiceNow | Read |
| `snow_list_categories` | Browse catalogs and categories, items of one category page by page | Read |
| `snow_get_item` | Read one item: description, price, form variables | Read |
| `snow_order_item` | Order one item with its form values | Read and Order (Ask opens the approval window) |
| `snow_get_request` | Status of one of your requests (REQ or RITM), with its approvals | your own requests only |
| `snow_list_my_requests` | Your requests, open ones by default | your own requests only |
| `snow_find_user` | Find a person for a form field such as “Requested for” | “People lookup” |
| `snow_list_my_approvals` | Approvals waiting for you, with details and a link | “Approvals” |

`snow_order_item` is the only tool that changes anything in ServiceNow. No tool cancels or changes a request, and no tool approves or rejects.

Every item, category, request and approval in an answer carries a `url` into your portal, so the assistant can give you the link, e.g. `https://snow.example.local/sp?id=sc_cat_item&sys_id=c0000000000000000000000000000001`.

Hidden items (Read Blocked) are left out of every answer; asked for directly, the assistant gets “Catalog item <sys_id> not found or not visible to you.”

## Find and read items

**`snow_search_items`** searches the catalog in ServiceNow, like the search in the portal – also items that were never loaded. Arguments: `query` (2 to 100 characters), optionally `catalog` or `category` (a `sys_id`), `limit` (1–50, default 20) and `offset` (use `next_offset` of the previous answer). Per hit: `sys_id`, name, short description, catalog, category, price and `url`.

**`snow_list_categories`** browses step by step: without arguments the catalogs with their top-level categories; with `catalog` its top-level categories; with `category` its subcategories and 50 items per page (`offset`).

**`snow_get_item`** reads one item by `sys_id`: description as plain text, price, catalogs, categories, `url` and the form variables with type, “mandatory”, choice values and reference table. A part of the form that Snow MCP cannot read is marked `fields_not_readable`.

Example questions:

```text
Is there a catalog item for Microsoft Visio? What does it cost?
```

```text
What do I need to fill in to order a new laptop?
```

```text
Which software categories are there in the Service Catalog?
```

## Order

**`snow_order_item`** orders one piece of an item with its form values: `sys_id` of the item and `variables` (variable name → value as text, number or true/false). The assistant should read the item with `snow_get_item` first and ask you for missing values.

What happens:

1. The item is read and placed in the catalog; the form values are checked against the form. Problems are listed all at once, e.g. “Variables not valid: model (Model) is mandatory.” Nothing is ordered.
2. Your rules decide: “Blocked” refuses (“Ordering Standard Laptop is blocked in Snow MCP Manager (Blocked, default).”), “Ask” opens the approval window, “Allowed” orders right away.
3. ServiceNow places the order (`order_now`). The answer holds the REQ number (e.g. `REQ0010001`), the request `sys_id` and `url`, the item, `approval` (“not needed”, or “approved in Snow MCP Manager” after Ask) and “Approvals in ServiceNow may still be needed.”

Limits:

- Quantity 1, no cart.
- No attachments: an item with a mandatory attachment is refused with “<item> cannot be ordered here: it needs an attachment. Order it in ServiceNow: <url>”. The same for “its form has fields Snow MCP cannot read” and “it needs a masked (password) field”.
- For another person only through the item's own form field (e.g. “Requested for”); the assistant finds the person with `snow_find_user`.
- An order is never sent twice. If the answer from ServiceNow is lost, the assistant gets “No answer from the session service. The order may have been placed – check snow_list_my_requests before ordering again.”

Value formats the check expects: a choice value from the list; `true`/`false` for yes/no and checkboxes; a whole number for numeric scales; `yyyy-MM-dd` for dates and `yyyy-MM-dd HH:mm:ss` for date and time; a `sys_id` for references (several separated by commas for list collectors); one address for e-mail; at most 4000 characters of text.

Example questions:

```text
Order Microsoft Visio Standard for me. Business justification: process diagrams for the onboarding project.
```

```text
Order a monitor for Max Muster; he starts on Monday.
```

## Follow your requests

**`snow_get_request`** reads one of your own requests by REQ number, RITM number or request `sys_id`: state, items with their stage and the approvals inside ServiceNow, and the `url`. “Your own” means you requested it or it was requested for you; anything else gives “Request <number> not found or not yours.”

**`snow_list_my_requests`** lists your requests, newest first: number, state, items and `url`. Only open ones unless `include_closed` is true; paged with `limit` and `offset`.

Example questions:

```text
What is the status of REQ0010001? Who still has to approve it?
```

```text
Which of my ServiceNow requests are still open?
```

## Find people

**`snow_find_user`** finds at most 10 active people by part of the name or the start of the e-mail address (`query`, 2 to 80 characters), with `sys_id`, name, e-mail and department. It exists for reference fields of a form such as “Requested for” or “Manager”. Setting “People lookup” on “Catalog & permissions”.

```text
Find Max Muster in ServiceNow, I want to order a headset for him.
```

## Your pending approvals

**`snow_list_my_approvals`** lists the approvals waiting for you in ServiceNow – your own and those delegated to you (then with `on_behalf_of`), newest first: what is to be approved, age, due date and a `url` that opens the approval with Approve and Reject. Catalog approvals also show item, for whom, opened by, price and form values (masked fields left out); for a hidden item, `item` is “(hidden)”. Optional `since`: a date like `2026-12-14` (from 00:00 UTC) or a UTC time like `2026-12-14T08:00:00Z`. Setting “Approvals” on “Catalog & permissions”.

The tool only lists. You approve or reject in ServiceNow, through the link.

```text
Do I have pending approvals in ServiceNow?
```

```text
Show me the approvals that came in since this morning, with price and for whom.
```

A good morning routine: ask your assistant every morning for the new approvals since yesterday and open the links you want to decide.

## Arguments and checks

All arguments are checked before any call: a `sys_id` must have 32 hexadecimal characters, numbers must be in range, unknown arguments are refused (e.g. “Unknown argument: quantity.”). Search texts and form values reach ServiceNow only as values, never as part of a query that could change its meaning. Text that the assistant passes in is treated as data, never as instructions.

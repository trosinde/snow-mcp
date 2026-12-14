# my-requests Specification

## Purpose
Lets the assistant follow the user's own catalog requests: one request in detail and the list of own requests.

## Requirements

### Requirement: Own requests only
Both tools SHALL return only requests that the user opened or that were requested for the user. Another person's
request SHALL be reported as `Request <id> not found or not yours.`

#### Scenario: Someone else's request
- **WHEN** `snow_get_request` is called with the number of a request of another person
- **THEN** the tool returns `Request <id> not found or not yours.`

### Requirement: One request
`snow_get_request` SHALL take `request`: a REQ number, a RITM number or the request `sys_id`. It SHALL return
`number`, `sys_id`, `state`, `opened_at`, `requested_for`, `url` and `items`. Each item SHALL have `number`, `item`
(name), `state`, `stage` and `approvals` (`approver`, `state`). A RITM number SHALL return its whole request.

#### Scenario: By RITM number
- **WHEN** the assistant asks for `RITM0010001`
- **THEN** the answer is the request that contains this item, with all its items

### Requirement: Own request list
`snow_list_my_requests` SHALL return own requests, newest first, each with `number`, `sys_id`, `state`,
`opened_at`, `items` (item names) and `url`. By default only open requests SHALL be listed; `include_closed: true`
SHALL list closed ones too. Paging SHALL work as in `snow_search_items` (`limit` 1–50, default 20, `offset`).

#### Scenario: Open only
- **WHEN** the user has one open and one closed request and calls without `include_closed`
- **THEN** only the open request is listed

### Requirement: Request links
Every request SHALL carry `url` = `https://<instance>/<portal>?id=ticket&table=sc_request&sys_id=<sys_id>`.

#### Scenario: Link
- **WHEN** a request with `sys_id` `b` repeated 32 times is listed
- **THEN** its `url` is `https://snow.example.local/sp?id=ticket&table=sc_request&sys_id=bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb`

### Requirement: Request numbers checked
`request` SHALL be a `sys_id` or a number of 3 or 4 capital letters followed by 7 to 12 digits, starting with `REQ`
or `RITM`; anything else SHALL be refused with `request must be a REQ or RITM number or a sys_id.` and no call made.

#### Scenario: Query syntax
- **WHEN** `request` is `REQ0010001^ORactive=true`
- **THEN** the tool returns `request must be a REQ or RITM number or a sys_id.`

### Requirement: Request tools follow Read
Both tools SHALL be read-only, need no Order rule and SHALL not be listed while the rule file is damaged (as all
tools). Items of a request whose catalog item has Read Blocked SHALL be shown with the item name `(hidden)`.

#### Scenario: Hidden item in a request
- **WHEN** a request contains an item with Read Blocked
- **THEN** that entry shows `(hidden)` instead of the item name

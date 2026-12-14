# pending-approvals Specification

## Purpose
Lets the assistant list the approvals waiting for the user in ServiceNow, with details and a link to decide there.

## Requirements

### Requirement: Pending approvals listed
`snow_list_my_approvals` SHALL return the approvals in `sysapproval_approver` with state requested whose approver is
the user or a person who delegated approvals to the user, newest first. Paging SHALL work as in
`snow_search_items` (`limit` 1–50, default 20, `offset`, `next_offset`). The tool SHALL approve, reject or change
nothing.

#### Scenario: Own approval
- **WHEN** one approval waits for the user
- **THEN** the answer lists it and makes no POST

#### Scenario: Nothing waiting
- **WHEN** no approval waits for the user
- **THEN** the answer is an empty `approvals` list without `next_offset`

### Requirement: Delegated approvals
The tool SHALL read the user's delegations in `sys_user_delegate` (user is the delegate, approvals delegated, today
between start and end; empty start or end counts as open) and include the approvals of those people. Such an entry
SHALL carry `on_behalf_of` with the approver's name; own entries SHALL not carry it.

#### Scenario: Delegation active
- **WHEN** Max Muster delegated approvals to the user until tomorrow and one approval waits for Max Muster
- **THEN** it is listed with `on_behalf_of` `Max Muster`

#### Scenario: Delegation ended
- **WHEN** the delegation ended yesterday
- **THEN** Max Muster's approvals are not listed

### Requirement: Entry fields
Each entry SHALL carry `sys_id`, `type` (the approved table), `document` (number and text of the approved record as
ServiceNow shows it), `created`, `age_days`, `due_date` when set and `url`.

#### Scenario: Age
- **WHEN** an approval was created 3 days and 2 hours ago
- **THEN** its `age_days` is 3

### Requirement: Catalog details
An entry for an `sc_req_item` SHALL also carry `number`, `item`, `requested_for`, `opened_by`, `short_description`,
`price` and `values` (label and shown value of each filled form field, masked fields left out); one for an
`sc_request` SHALL carry `number`, `requested_for`, `opened_by` and `price`. Details that cannot be read SHALL be
left out; the entry stays.

#### Scenario: Item with form values
- **WHEN** an approval is for a RITM of "Laptop" with the field "Model" set to "14 inch"
- **THEN** the entry has `item` `Laptop` and `values` with label `Model` and value `14 inch`

#### Scenario: Details not readable
- **WHEN** reading the RITM is refused with HTTP 403
- **THEN** the entry is listed with its base fields only

### Requirement: Hidden items in approvals
For an item whose catalog item has Read Blocked, `item` SHALL be `(hidden)` and `short_description` and `values`
SHALL be left out; number, people, price and link stay, so the user can still decide in ServiceNow.

#### Scenario: Blocked item
- **WHEN** an approval is for a RITM of an item with Read Blocked
- **THEN** its `item` is `(hidden)` and it has no `values`

### Requirement: Since filter
`since` SHALL be optional: a date `YYYY-MM-DD` (from 00:00 UTC) or a UTC time `YYYY-MM-DDThh:mm:ssZ`; only approvals
created at or after it SHALL be listed. Anything else SHALL be refused with
`since must be a date like 2026-12-14 or a UTC time like 2026-12-14T08:00:00Z.` and no call made.

#### Scenario: Since a date
- **WHEN** `since` is `2026-12-14`
- **THEN** the query holds `sys_created_on>=2026-12-14 00:00:00`

#### Scenario: Query syntax refused
- **WHEN** `since` is `2026-12-14^ORstate=approved`
- **THEN** the tool returns the `since` message and makes no call

### Requirement: Approval links
Every entry SHALL carry `url` = `https://<instance>/<portal>?id=approval&table=sysapproval_approver&sys_id=<sys_id>`,
which shows Approve and Reject in ServiceNow.

#### Scenario: Link
- **WHEN** an approval with `sys_id` `c0000000000000000000000000000001` is listed
- **THEN** its `url` is `https://snow.example.local/sp?id=approval&table=sysapproval_approver&sys_id=c0000000000000000000000000000001`

### Requirement: Approvals setting
`snow_list_my_approvals` SHALL be read-only and follow the setting "Approvals" (`catalog-permissions`): Blocked SHALL
hide the tool and refuse a call with `snow_list_my_approvals is blocked in Snow MCP Manager.`

#### Scenario: Blocked
- **WHEN** `approvals` is `Blocked`
- **THEN** the tool is not listed and a call is refused with that text

### Requirement: Approval data not kept
Approvals, people and form values SHALL never be written to the cache or the log; the log line SHALL hold only the
number of entries.

#### Scenario: Log line
- **WHEN** two approvals are listed
- **THEN** the log line names `snow_list_my_approvals` and 2 entries, and holds no name, number or value

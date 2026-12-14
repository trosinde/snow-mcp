# order-approval Specification

## Purpose
Lets the user confirm or deny each order that resolves to Ask, in a window of Snow MCP Manager, before anything is
sent to ServiceNow.

## Requirements

### Requirement: Approval pipe
Snow MCP Manager SHALL host the per-user pipe `SnowMcp.Manager.<SID><suffix>` (own user only, local only). A server
SHALL connect on its first approval request, send `register` with the MCP client name and its process id, then
`approve-request`; the Manager SHALL answer with `approve-response` (`approved` true or false). A server that ends or
cancels SHALL send `approve-cancel`, and the Manager SHALL close that window.

#### Scenario: Cancelled request closes the window
- **WHEN** the server sends `approve-cancel` for an open request
- **THEN** the Manager closes its approval window

### Requirement: Outcomes
An approval request SHALL end as approved, denied, timed out after 2 minutes, or refused because no Manager answers.
The texts for the assistant SHALL be `Denied by the user.`, `No answer – denied after 2 minutes.` and
`Snow MCP Manager is not running – approval not possible.` A timed-out or cancelled request SHALL never count as
approved.

#### Scenario: No Manager
- **WHEN** an order resolves to Ask and no Manager listens
- **THEN** the call is refused with `Snow MCP Manager is not running – approval not possible.` and nothing is ordered

#### Scenario: Timeout
- **WHEN** the window gets no answer for 2 minutes
- **THEN** the window closes and the server gets `No answer – denied after 2 minutes.`

### Requirement: Approval window content
The window SHALL show the header `Snow MCP – Approval` with the countdown `Denied in m:ss`, the badge `Ask · Order`,
the tool name, the title `<client> wants to order «<item>» for <person>` with the item name as a link to ServiceNow,
and the rows `Catalog`, `Rule`, `Ordered as` (`You, through your sign-in`), `Price`. A box `Form values` SHALL list
label and value of each filled variable.

#### Scenario: Rule shown
- **WHEN** the item resolves to Ask through its category Software
- **THEN** the row `Rule` reads `Ask, inherited from the category Software`

### Requirement: Window actions
The window SHALL offer `Deny` and `Order` only; there SHALL be no "Always allow" option, rules change only on the
"Catalog & permissions" page. Closing the window SHALL count as Deny. Several requests SHALL get their own windows,
stacked near the tray, and SHALL not take the focus away from the user's work.

#### Scenario: Closing denies
- **WHEN** the user closes the window with its close button or Esc
- **THEN** the server gets `Denied by the user.`

### Requirement: What happens text
The window SHALL list under `What happens`: `A real request is created in ServiceNow (REQ number returned to the
assistant).`, `Approvals in ServiceNow still apply.` and `The order is written to the log.`

#### Scenario: Text shown
- **WHEN** an approval window opens
- **THEN** it shows the three lines under `What happens`

### Requirement: Approval demo
`snow-mcp.exe approval-demo` SHALL send one sample request with placeholder data (item `Sample item`, person
`Max Muster`, no real instance data) to the Manager, print `Approved.` or the outcome text to stderr and exit with 0
when approved, otherwise 1. It SHALL make no ServiceNow call.

#### Scenario: Demo denied
- **WHEN** the Manager runs and the user clicks `Deny`
- **THEN** the command prints `Denied by the user.` and exits with 1

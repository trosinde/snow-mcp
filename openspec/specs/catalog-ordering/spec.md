# catalog-ordering Specification

## Purpose
Ordering one catalog item with its form variables for the assistant, under the user's rules and approval.

## Requirements

### Requirement: Order tool
`snow_order_item` SHALL take `sys_id` (the item) and `variables` (an object of variable name to value, values as
strings, numbers or booleans) and order one piece of the item through
`POST /api/sn_sc/servicecatalog/items/<sys_id>/order_now`. It SHALL not use a cart and SHALL not offer a quantity.

#### Scenario: Order placed
- **WHEN** the assistant orders an item whose Order resolves to Allowed with valid variables
- **THEN** one `order_now` call is made and the answer holds `number` (REQ…), `sys_id` of the request and `url`

### Requirement: Order answer
The answer SHALL contain `number`, `sys_id`, `url` (`https://<instance>/<portal>?id=ticket&table=sc_request&sys_id=<sys_id>`),
`item` (name and `url`), `approval` (`not needed`, or `approved in Snow MCP Manager` after Ask) and the note
`Approvals in ServiceNow may still be needed.`

#### Scenario: Link to the request
- **WHEN** an order returns the request `sys_id` `a` repeated 32 times
- **THEN** `url` is `https://snow.example.local/sp?id=ticket&table=sc_request&sys_id=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa`

### Requirement: Variables checked before ordering
Before any rule check that could open a window, the tool SHALL read the item's form and check `variables`. It SHALL
refuse with one message that lists every problem, and SHALL make no `order_now` call, when a name is unknown, a
mandatory input variable is missing or empty, or a value does not fit its type.

#### Scenario: Missing mandatory variable
- **WHEN** the item has the mandatory variable `model` and `variables` is `{}`
- **THEN** the tool returns `Variables not valid: model (Model) is mandatory.` and orders nothing

#### Scenario: Unknown variable
- **WHEN** `variables` contains `colour` and the form has no such variable
- **THEN** the message contains `colour is not a variable of this item.`

### Requirement: Value formats
Values SHALL be checked per type:
- choice types: one of the choice values (`<name>: "<value>" is not one of <values>.`)
- `yes_no` and `checkbox`: `true` or `false`
- `numeric_scale`: a whole number
- `date`: `yyyy-MM-dd`; `date_time`: `yyyy-MM-dd HH:mm:ss`
- `reference` and `requested_for`: a `sys_id`; `list_collector`: `sys_id`s separated by commas
- `email`: one address; any text at most 4000 characters

#### Scenario: Bad choice
- **WHEN** `model` has the choices `14` and `16` and the value is `15`
- **THEN** the message contains `model: "15" is not one of 14, 16.`

### Requirement: Forms that cannot be ordered here
The tool SHALL refuse with `<item> cannot be ordered here: <reason>. Order it in ServiceNow: <url>` when the form has
a mandatory attachment variable or a container whose fields are not readable and that is mandatory.

#### Scenario: Attachment needed
- **WHEN** the form has a mandatory attachment variable
- **THEN** the reason is `it needs an attachment` and nothing is ordered

### Requirement: Rules applied to orders
The Read and Order rules SHALL be resolved for the item as in `catalog-permissions`. Read Blocked SHALL give the
not-found text of `snow_get_item`. Order Blocked SHALL be refused with `Ordering <item> is blocked in Snow MCP
Manager (<rule>).`, where `<rule>` is the order rule text, for example `Blocked, inherited from the category Software`.

#### Scenario: Default refuses
- **WHEN** no rule is set for the item, its categories or its catalog
- **THEN** the tool returns `Ordering <item> is blocked in Snow MCP Manager (Blocked, default).`

### Requirement: Ask opens the approval window
When Order resolves to Ask, the tool SHALL send an approval request to Snow MCP Manager (`order-approval`) with the
MCP client name, the item name and link, the catalog path, the rule text, the person it is for, the price and the
form values with their labels, and SHALL order only after `approved`. Any other outcome SHALL be returned as the
tool error with its text, and nothing SHALL be ordered.

#### Scenario: Denied
- **WHEN** the user clicks `Deny`
- **THEN** the tool returns `Denied by the user.` and makes no `order_now` call

#### Scenario: Approved
- **WHEN** the user clicks `Order`
- **THEN** one `order_now` call is made and `approval` is `approved in Snow MCP Manager`

### Requirement: Form values shown for approval
Form values SHALL be shown with the variable label and, for choices, the choice label. A value of a reference to
`sys_user` (also `requested_for`) SHALL be shown as the person's name when it can be read, else as the `sys_id`.
The person the order is for SHALL be that name of the `requested_for` variable, or `you` when there is none.

#### Scenario: Requested for someone else
- **WHEN** the item has a `requested_for` variable set to the `sys_id` of Max Muster
- **THEN** the approval window title ends with `for Max Muster`

### Requirement: Never ordered twice
An `order_now` call SHALL never be repeated automatically. When the session path breaks after the call was sent,
the tool SHALL return `No answer from the session service. The order may have been placed – check
snow_list_my_requests before ordering again.`

#### Scenario: Pipe breaks during the order
- **WHEN** the session pipe closes after the order was sent and before the answer
- **THEN** the tool returns that text and no second `order_now` call is made

### Requirement: ServiceNow refuses an order
When ServiceNow answers `order_now` with an error status, the tool SHALL return `ServiceNow refused the order
(HTTP <status>): <message>` with the error message of the answer, at most 500 characters, as data.

#### Scenario: Server-side check fails
- **WHEN** `order_now` answers 400 with the message `Mandatory variable missing`
- **THEN** the tool returns `ServiceNow refused the order (HTTP 400): Mandatory variable missing`

### Requirement: Orders logged
Each order call SHALL be logged (`tool-call-log`) with the item `sys_id`, `result` (`ordered`, `denied`,
`timed out`, `blocked`, `refused` or `error`), the order rule, `asked`, the MCP client and, when ordered, `request`
(REQ number) and `request_sys_id`. Form values SHALL never be logged.

#### Scenario: Log without values
- **WHEN** an item is ordered with the comment `Projekt Phoenix`
- **THEN** the record has `result` `ordered` and `request` with the REQ number, and does not contain `Projekt Phoenix`

#### Scenario: Denied order logged
- **WHEN** the user clicks `Deny` in the approval window
- **THEN** the record has `result` `denied`, `asked` `true`, the rule and no `request`

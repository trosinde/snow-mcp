# catalog-permissions Specification

## Purpose
Lets the user decide what the assistant may see and order in the ServiceNow catalog: rules per catalog, category and
item, how they are inherited and combined, and how the MCP tools enforce them.

## Requirements

### Requirement: Rule file
The rules SHALL be stored in `permissions.json` next to the settings file (`%APPDATA%\SnowMcp\`), holding per
catalog, category and item an optional `read` (`Allowed`, `Blocked`) and per category and item an optional `order`,
plus `peopleLookup` and `approvals`. A missing file SHALL mean all defaults. The file SHALL be written through a temp
file, so a reader never sees half a file.

#### Scenario: No file
- **WHEN** `permissions.json` does not exist
- **THEN** Read is Allowed, Order is Blocked, People lookup and Approvals are Allowed everywhere

#### Scenario: Unknown value ignored
- **WHEN** an entry has `"read": "Maybe"`
- **THEN** that entry counts as not set and the level above applies

### Requirement: Allowed values per level
Read SHALL be settable to Allowed or Blocked on a catalog, a category and an item. Order SHALL be settable to Blocked
or Ask on a category and to Blocked, Ask or Allowed on an item; an `order` of Allowed on a category SHALL count as
Ask. Order SHALL not be settable on a catalog. The defaults SHALL be Read Allowed and Order Blocked.

#### Scenario: Category cannot allow ordering
- **WHEN** a category has `"order": "Allowed"`
- **THEN** its items without an own rule resolve to Ask

### Requirement: Inheritance
The effective value SHALL come from the deepest level that is set on the path catalog → category → parent
categories down to the item's category → item. A new item without an own rule SHALL take its category's value.

#### Scenario: Subcategory inherits
- **WHEN** category Software has Order Ask and its subcategory Licences has no rule
- **THEN** an item in Licences without an own rule resolves to Ask, inherited from the category Software

#### Scenario: Item overrides
- **WHEN** category Software has Order Ask and the item Visio has Order Allowed
- **THEN** Visio resolves to Allowed, set on the item

### Requirement: Several categories and Read blocks Order
An item in several categories SHALL get the strictest result of all its paths (Blocked over Ask over Allowed). Read
Blocked SHALL make Order Blocked whatever the Order rules say.

#### Scenario: Strictest path wins
- **WHEN** an item is in Hardware (Order Ask) and in Loan devices (Order Blocked)
- **THEN** the item resolves to Order Blocked

#### Scenario: Hidden item cannot be ordered
- **WHEN** an item has Order Allowed and its catalog has Read Blocked
- **THEN** the item resolves to Read Blocked and Order Blocked

### Requirement: Reason of a result
Each resolved value SHALL carry its reason as a sentence: `Default`, `Set on the item`, `Set on the category`,
`Set on the catalog`, `Inherited from the category <title>`, `Inherited from the catalog <title>` or
`Place in the catalog unknown`.

#### Scenario: Reason for the approval window
- **WHEN** an item resolves to Ask through its category Software
- **THEN** the reason is `Inherited from the category Software`

### Requirement: Read enforced in the tools
Catalogs, categories and items that resolve to Read Blocked SHALL be left out of every answer of `snow_search_items`
and `snow_list_categories`, including the subcategories of a blocked category, without a count or a hint. For such an
item `snow_get_item` SHALL answer `Catalog item <sys_id> not found or not visible to you.`. Paging (`more`,
`next_offset`) SHALL still follow the page ServiceNow returned.

#### Scenario: Blocked item not found in search
- **WHEN** the item Visio has Read Blocked and the assistant searches for `visio`
- **THEN** the answer does not contain Visio

#### Scenario: Blocked category hides its tree
- **WHEN** the category HR cases has Read Blocked
- **THEN** neither HR cases nor its subcategories nor its items appear in `snow_list_categories`

### Requirement: Blocked entries cannot be browsed
`snow_list_categories` for a category that resolves to Read Blocked SHALL answer
`Category <sys_id> not found or not visible to you.`, for such a catalog `Catalog <sys_id> not found or not visible to you.`

#### Scenario: Subcategory of a blocked category
- **WHEN** Hardware has Read Blocked and the assistant browses its subcategory Laptops
- **THEN** the answer is `Category <sys_id of Laptops> not found or not visible to you.`

### Requirement: Unknown place fails closed
When the server cannot place an item's category in the tree (its parent chain is unknown even after loading the
category once), the item has no own Read rule and any category has Read Blocked, the item SHALL be treated as Read
Blocked. Without a known place only the item's own Order rule applies, at most Ask.

#### Scenario: Unplaced item hidden
- **WHEN** a search hit is in a category whose parent is unknown and some category has Read Blocked
- **THEN** the hit is left out

### Requirement: Damaged rule file blocks
When `permissions.json` exists but cannot be read as rules, every tool call SHALL fail with
`The permissions file %APPDATA%\SnowMcp\permissions.json is damaged. Open Snow MCP Manager to fix it.` and make no
ServiceNow call.

#### Scenario: Broken JSON
- **WHEN** `permissions.json` contains `{ "items": `
- **THEN** `snow_search_items` returns that error

### Requirement: Tool settings
`peopleLookup` and `approvals` SHALL each be Allowed or Blocked, default Allowed. A tool whose setting is Blocked SHALL
not be listed and SHALL refuse a call with `<tool> is blocked in Snow MCP Manager.`. People lookup controls
`snow_find_user`, Approvals controls `snow_list_my_approvals`.

#### Scenario: Setting read
- **WHEN** `permissions.json` has `"peopleLookup": "Blocked"`
- **THEN** the resolver reports People lookup as Blocked

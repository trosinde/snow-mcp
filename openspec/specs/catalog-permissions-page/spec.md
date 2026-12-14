# catalog-permissions-page Specification

## Purpose
The Manager page where the user browses the ServiceNow catalog and sets Read and Order per catalog, category and item.

## Requirements

### Requirement: Page header
The page SHALL have the title `Catalog & permissions`, the line `Levels: catalog → category → item. The deepest level
that is set applies.`, the cache figures `Cache: <n> catalogs · <n> categories · <n> items loaded · refreshed <hh:mm>`
and the buttons `Refresh` and `Save`. Without an instance it SHALL show
`No ServiceNow instance configured. Set instanceUrl in %APPDATA%\SnowMcp\settings.json.`

#### Scenario: No instance
- **WHEN** `instanceUrl` is not set
- **THEN** the page shows that sentence and no tree

### Requirement: Tree
The table `Catalog / category / item` SHALL start with the row `All catalogs` (default, Read Allowed, Order Blocked,
not editable), then the catalogs with their top-level categories. Opening a category SHALL load its subcategories and
50 items; `Load 50 more · <n> not loaded` or `Load 50 more` SHALL load the next page. Each row SHALL show its kind and,
where known, counts (`catalog · <n> categories`, `category · <n> items`, `category · not loaded`).

#### Scenario: Large category
- **WHEN** the user opens a category with 134 items
- **THEN** 50 items are shown and `Load 50 more · 84 not loaded`

### Requirement: Rules per row
Each row SHALL have a `Read` and an `Order` choice with only the values allowed on its level plus `Inherit`; an
inherited value SHALL be shown faded. Rows with an own rule SHALL show `override`. The `Effective` column SHALL read
`read only`, `order with approval`, `order directly` or `hidden from the assistant`.

#### Scenario: Category order choices
- **WHEN** the user opens the Order choice of a category
- **THEN** it offers `Inherit`, `Blocked` and `Ask`, not `Allowed`

### Requirement: Links to ServiceNow
Every category and item name SHALL open its portal link in the default browser.

#### Scenario: Open item
- **WHEN** the user clicks an item name
- **THEN** `https://<instance>/<portal>?id=sc_cat_item&sys_id=<sys_id>` opens in the default browser

### Requirement: Search and filter
A search field (`Search in ServiceNow, e.g. visio, onboarding, license`) SHALL search ServiceNow on the server side
and show the hits with their rules; hits go into the cache. The `Show` choice SHALL filter the loaded rows: `All`,
`Orderable only`, `Overrides only`, `Hidden (Read blocked)`.

#### Scenario: Overrides only
- **WHEN** the user chooses `Overrides only`
- **THEN** only rows with an own Read or Order rule (and their parents) are shown

### Requirement: Save and unsaved changes
Changes SHALL take effect only after `Save`, which writes `permissions.json`; running servers SHALL use the new rules
on their next call. Leaving the page or closing the window with unsaved changes SHALL ask
`Save changes to the permissions?` with `Save`, `Discard` and `Cancel`.

#### Scenario: Rule used after save
- **WHEN** the user sets Read Blocked on an item and clicks `Save`
- **THEN** the next `snow_search_items` call no longer returns that item

### Requirement: Tool settings
Below the tree the page SHALL offer `People lookup` and `Approvals`, each `Allowed` or `Blocked`, saved with `Save`.

#### Scenario: Block people lookup
- **WHEN** the user sets `People lookup` to `Blocked` and saves
- **THEN** `permissions.json` has `"peopleLookup": "Blocked"`

### Requirement: Legend
The page SHALL show the legend `Allowed` runs right away, `Ask` approval window, denied after 2 min, `Blocked` not
offered; Read blocked = invisible to the assistant, and faded = inherited.

#### Scenario: Legend visible
- **WHEN** the page opens
- **THEN** the four legend entries are shown above the tree

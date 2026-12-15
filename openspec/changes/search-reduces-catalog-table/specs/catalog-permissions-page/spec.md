## MODIFIED Requirements

### Requirement: Search and filter
A search field (`Search in ServiceNow, e.g. visio, onboarding, license`) SHALL search ServiceNow on the server side;
hits go into the cache. After a search the table SHALL show only the hits with their rules instead of the tree, with a
line stating the number of hits; Esc in the search field SHALL clear the search and show the tree again. The `Show`
choice SHALL filter the rows shown: `All`, `Orderable only`, `Overrides only`, `Hidden (Read blocked)`. `Overrides only`
SHALL also list items with an own rule that are not loaded in the tree.

#### Scenario: Search reduces the table
- **WHEN** the user searches `laptop` and ServiceNow returns two items
- **THEN** the table shows exactly those two items and no catalogs or categories

#### Scenario: Overrides only
- **WHEN** the user chooses `Overrides only`
- **THEN** only rows with an own Read or Order rule (and their parents) are shown, including overridden items whose category was never opened

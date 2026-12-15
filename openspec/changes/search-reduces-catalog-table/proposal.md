# Proposal

## Why

The search showed its hits in a small separate box above the full tree. With rows that already carry an override the
tree stayed long, the hits were easy to miss, and the user saw "nothing" for a search. `Overrides only` listed only
items inside categories that were opened, so an item set to Ask or Allowed was often not shown at all.

## What changes

- After a search the table shows only the hits (with their rules); the `Show` filter applies to them. Esc in the search
  field clears the search and shows the tree again. A line states the number of hits.
- The separate "Search results" box is removed.
- `Overrides only` also lists items with an own rule that the tree has not loaded.

## Impact

- `SnowMcp.Manager.Core`: `CatalogPageViewModel`. `SnowMcp.Manager`: `CatalogPermissionsView.xaml`.
- Spec `catalog-permissions-page`; tests `CatalogPageTests`.

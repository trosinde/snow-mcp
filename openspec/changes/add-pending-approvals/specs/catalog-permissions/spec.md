## MODIFIED Requirements

### Requirement: Tool settings
`peopleLookup` and `approvals` SHALL each be Allowed or Blocked, default Allowed. A tool whose setting is Blocked SHALL
not be listed and SHALL refuse a call with `<tool> is blocked in Snow MCP Manager.`. People lookup controls
`snow_find_user`, Approvals controls `snow_list_my_approvals`.

#### Scenario: Setting read
- **WHEN** `permissions.json` has `"peopleLookup": "Blocked"`
- **THEN** the resolver reports People lookup as Blocked

# people-lookup Specification

## Purpose
Lets the assistant find a person's `sys_id` for reference variables of a catalog form.

## Requirements

### Requirement: Find people
`snow_find_user` SHALL take `query` (2 to 80 characters: letters, digits, spaces, `.`, `-`, `'`, `@`, `_`) and
return at most 10 active people whose name contains it or whose e-mail starts with it, each with `sys_id`, `name`,
`email` and `department`. Other characters SHALL be refused with
`query may contain letters, digits, spaces and . - ' @ _ only.` and no call made.

#### Scenario: By name
- **WHEN** the assistant looks for `Muster`
- **THEN** the answer lists Max Muster with `sys_id`, `name`, `email` and `department`

#### Scenario: Query syntax refused
- **WHEN** `query` is `a^ORactive=false`
- **THEN** the tool returns the character message and makes no call

### Requirement: People lookup setting
`snow_find_user` SHALL follow the setting "People lookup" (`catalog-permissions`): Blocked SHALL hide the tool and
refuse a call with `snow_find_user is blocked in Snow MCP Manager.`

#### Scenario: Blocked
- **WHEN** `peopleLookup` is `Blocked`
- **THEN** the tool is not listed and a call is refused with that text

### Requirement: People data not kept
People found SHALL never be written to the cache or the log; the log line SHALL hold only the number of hits.

#### Scenario: Log line
- **WHEN** the assistant looks for `Muster`
- **THEN** the log line names `snow_find_user` and the number of hits, and does not contain `Muster`

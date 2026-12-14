## MODIFIED Requirements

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

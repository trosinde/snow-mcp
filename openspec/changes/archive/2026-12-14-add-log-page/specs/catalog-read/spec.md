## REMOVED Requirements

### Requirement: Tool call log
**Reason**: The record of a tool call is now a JSON line read by the Manager page "Log"; it is specified with its
fields, result values, parallel writers and retention in the new capability `tool-call-log`.
**Migration**: `server-yyyyMMdd.log` is no longer written; tool calls go to `calls-yyyyMMdd.jsonl`. Old text files
are not read and are deleted by the retention after 30 days. The rule that search terms are not logged stays in
`tool-call-log` ("Nothing private in the log").

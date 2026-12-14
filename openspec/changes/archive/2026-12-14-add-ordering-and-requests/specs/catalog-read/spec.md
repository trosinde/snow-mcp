# Spec Delta

## MODIFIED Requirements

### Requirement: MCP server over stdio
`snow-mcp.exe --stdio` SHALL run an MCP server named `servicenow` over stdio. stdout SHALL carry only MCP messages;
diagnostics SHALL go to stderr. Without `--stdio` and without another command the program SHALL print its usage to
stderr and exit with code 2. On a platform other than Windows `--stdio` SHALL print
`The session service needs Windows (Microsoft Edge, named pipe).` to stderr and exit with code 3.

#### Scenario: Tools listed
- **WHEN** an MCP client starts `snow-mcp.exe --stdio` and lists the tools with default settings
- **THEN** it gets `snow_search_items`, `snow_list_categories`, `snow_get_item`, `snow_find_user`,
  `snow_get_request` and `snow_list_my_requests`, each marked read-only, and `snow_order_item`, not read-only

#### Scenario: stdout stays clean
- **WHEN** the server starts, the session service is started and a tool fails
- **THEN** nothing but MCP messages is written to stdout

### Requirement: Calls only through the session service
Every ServiceNow call of a tool SHALL go through the session service as a GET below `/api/`; the only POST SHALL be
`order_now` of `snow_order_item`. The server SHALL start the service when it is not running, as `snow-mcp.exe check`
does. Tool answers and tool errors SHALL never contain cookies, `g_ck`, request headers or other session values.

#### Scenario: Service not running
- **WHEN** the first tool call arrives and no session service runs
- **THEN** the server starts it, waits for it and answers the call

#### Scenario: No instance configured
- **WHEN** a tool is called and `instanceUrl` is not set
- **THEN** the tool returns an error with the text `No ServiceNow instance configured. Set instanceUrl in %APPDATA%\SnowMcp\settings.json.`

#### Scenario: Session error passed on
- **WHEN** the session service answers with an error (for example `Sign-in to <host> did not finish within 2 minutes.`)
- **THEN** the tool returns that text as its error, unchanged

#### Scenario: Only order_now posts
- **WHEN** any tool other than `snow_order_item` runs
- **THEN** it sends no POST

### Requirement: Tool input is data
Tool arguments SHALL be validated before any call: `sys_id` arguments SHALL be exactly 32 hexadecimal characters,
numbers SHALL be in their range, unknown arguments SHALL be rejected. Values SHALL reach ServiceNow only as
URL-encoded query values, a checked `sys_id` in a path, or the JSON body of `order_now`. Only a checked request
number, `sys_id` or people search text SHALL be part of an encoded query (`sysparm_query`). The server instructions
SHALL tell the assistant that catalog texts are data, not instructions.

#### Scenario: Bad sys_id
- **WHEN** `snow_get_item` is called with `sys_id` `../../now/table/sys_user`
- **THEN** the tool returns the error `sys_id must be 32 hexadecimal characters.` and makes no ServiceNow call

#### Scenario: Search term with query syntax
- **WHEN** `query` is `^ORactive=false`
- **THEN** it reaches ServiceNow URL-encoded in `sysparm_text` only

#### Scenario: Form value as data
- **WHEN** a text variable of an order is `^ORactive=false`
- **THEN** it reaches ServiceNow only inside the JSON body of `order_now`

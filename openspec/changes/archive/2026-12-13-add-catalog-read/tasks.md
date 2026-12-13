# Tasks

## 1. Package and seams

- [x] 1.1 Add `ModelContextProtocol` 2.4.0 to `Directory.Packages.props` and `SnowMcp.Server.csproj` – verify: `dotnet build SnowMcp.slnx` and `python3 build/check-licenses.py SnowMcp.slnx` pass
- [x] 1.2 Core: `ISnowApi` (GET, status, content type, body), `SnowLinks` (item, category) from `SnowSettings.PortalUrl` – verify: `LinkTests` (portal `sp` and a custom path)
- [x] 1.3 Core: `HtmlText.ToPlain` (D5) – verify: `HtmlTextTests` (script removed, entities decoded, block tags to line breaks, cut at 4000 with flag)

## 2. Catalog client and shaping

- [x] 2.1 Anonymised fixtures for catalogs, categories, category details, item list and item details (choice, reference, container without fields, label) under `tests/SnowMcp.Tests/Fixtures/Catalog/` with `snow.example.local` and made-up `sys_id`s – verify: test `FixturesHoldNoRealData` (only placeholder host, no `g_ck`, no cookie names)
- [x] 2.2 Core: `CatalogClient` with the calls of D3, URL-encoding, tolerant parsing, error mapping (404, `error.message`, other status) – verify: `CatalogClientTests` (exact paths requested, `^ORactive=false` encoded in `sysparm_text`, 404 text, 500 text)
- [x] 2.3 Core: variable mapping (D6) – verify: `VariableMappingTests` (choice, reference, container with `fields_not_readable`, unknown type code)

## 3. Tools and executor

- [x] 3.1 Core: `ToolDefinition`, argument validation (D8) and `ToolExecutor` (D9) – verify: `ToolArgumentTests` (each fixed message, unknown argument, no API call on bad input)
- [x] 3.2 Core: `snow_search_items`, `snow_list_categories`, `snow_get_item` with paging (`more`, `next_offset`) and links – verify: `CatalogToolTests` (one test per spec scenario of search, paging, browse, details)
- [x] 3.3 Core: session errors passed through unchanged, missing instance message – verify: `CatalogToolTests.SessionErrorIsPassedOn`, `…NoInstanceConfigured`
- [x] 3.4 Core: server instructions text (D10) – verify: `ServerInstructionsTests` (mentions data-not-instructions and links)

## 4. Cache and log

- [x] 4.1 Core: `CatalogCache` (D7) with merge, cap, mutex, temp file and `.bad` recovery – verify: `CatalogCacheTests` (merge, cap of 20 000 drops oldest, damaged file rebuilt, two parallel writers keep both sets)
- [x] 4.2 Tools store loaded catalogs, categories and items in the cache, cache errors only logged – verify: `CatalogToolTests.CacheHoldsNoSecretsOrVariables` (file contains no fake cookie, no fake `g_ck`, no variable names)
- [x] 4.3 Core: tool call log (D11) – verify: `ToolLogTests` (search line has tool and hit count, not the search term)

## 5. Server

- [x] 5.1 Server: `SessionSnowApi` over `SessionClient` (lazy connect, keep, reconnect once) – verify: `SessionSnowApiTests` with the fake connector and starter from `SessionClientTests`
- [x] 5.2 Server: `McpSetup` and `--stdio` in `Program.cs` (usage text, exit codes 2 and 3) – verify: `McpSetupTests` (three tools, read-only hints, server name `servicenow`), `ProgramTests` for exit codes on Linux
- [x] 5.3 Windows: MCP end-to-end with the real Edge against `FakeInstance` serving the fixtures: `initialize`, `tools/list`, `snow_search_items`, `snow_get_item` over stdio – verify: `McpProcessTests` in collection "Real Edge" (stdout only JSON-RPC, links on the fake host, no Edge left after exit)

## 6. Docs and checks

- [x] 6.1 `docs/development.md`: MCP server section (manual run with `SNOWMCP_*`, Claude Code entry `snow-mcp.exe --stdio`, cache and log files); `CLAUDE.md` layout – verify: owner reads it at the final manual test (moved to the final manual test in `docs/planning.md`)
- [x] 6.2 Full run – verify: `dotnet test --solution SnowMcp.slnx`, `openspec validate --all --strict`, CI green on Windows and Linux, `grep -rn "g_ck" src/` finds only the call script, the sign-in check and comments

## Workflow follow-up

- Final manual test on the company laptop (docs/planning.md): search, browse, item with a container, links open in
  the portal.
- After merge: `openspec archive add-catalog-read`.

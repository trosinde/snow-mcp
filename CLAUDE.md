# Snow MCP Manager

MCP server for the ServiceNow service catalog in .NET 10 plus a WPF tray app. Windows only.
Template for everything (build, CI, repository setup, docs): `trosinde/AzDO-mcp`.

## Start here

- Scope and decisions: `docs/planning.md` (source of truth; on conflict it wins).
- Work spec-driven with OpenSpec: `openspec/`, commands `/opsx:apply`, `/opsx:archive` and others under `.claude/`.
- Current change: `openspec/changes/setup-repository` (repository frame, no ServiceNow code). Task 4.1 replaces this
  file with the full version from the template.

## Hard rules

- The repository is public: no real instance URLs, names, ticket numbers or `sys_id`s. Placeholders:
  `https://snow.example.local`, "Max Muster".
- ServiceNow session cookies and tokens never in files, logs, tests or commits.
- No admin rights, no writes outside the user profile.
- `main` is changed only through pull requests.
- If a rule here conflicts with a spec under `openspec/`: stop and ask.

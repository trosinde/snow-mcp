# Manual images

The pictures in this folder and in [`docs/assets/`](../../assets/) are screenshots of the **real** Snow MCP Manager,
rendered by the dev tool [`tools/Screenshots`](../../../tools/Screenshots/) from the actual WPF views at twice the
size (shown at half size). The tool runs the Manager's pages on a temporary profile with placeholder data only: the
instance `https://snow.example.local`, the person “Max Muster”, the catalogs “Service Catalog” and “Technical
Catalog”, the request `REQ0010001` and `sys_id`s such as `a0000000000000000000000000000001`. ServiceNow and the
session service are simulated in memory; no real instance, person, ticket or session appears.

| Picture | View | Content |
|---|---|---|
| `connection-not-configured.png` | Connection | first start: no instance, status “Not configured” |
| `connection.png` | Connection | instance set, “Signed in”, user, Edge and service rows, catalog cache figures |
| `catalog.png` | Catalog & permissions | catalog tree with Read and Order rules, overrides and the effective result |
| `catalog-search.png` | Catalog & permissions | search “visio” with its hits and their rules |
| `approval.png` | Approval window | Claude Code wants to order an item (rule Ask) |
| `log.png` | Log | tool calls with result and rule, details of an order with its REQ number |
| `clients.png` | MCP clients | one card per tool with status and setup prompt |

README pictures in `docs/assets/`: `hero.png` (Catalog & permissions with the approval window in front),
`feature-connection.png`, `feature-clients.png`, `feature-log.png`.

The tray menu (“Open”, “Exit”) is a Windows menu, not a WPF view, and is therefore not rendered.

## Rendering the pictures again

The tool needs Windows. The workflow [Screenshots](../../../.github/workflows/screenshots.yml) runs it on a GitHub
Windows runner for every pull request that changes the Manager or the tool, and uploads the pictures as artifact
`screenshots`. Commit them from there after checking that they show placeholder data only. Locally on Windows, from
the repository root:

```powershell
dotnet run -c Release -p:Version=0.1.0 --project tools/Screenshots -- .
```

The file names stay the same so the links in the chapters and the README keep working.

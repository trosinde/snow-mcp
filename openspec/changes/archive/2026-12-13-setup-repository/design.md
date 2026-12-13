## Context

Template is `trosinde/AzDO-mcp` (state after `align-with-mcp-family`). Its repository setup, CI and build frame are
proven; the other servers were aligned to it. Snow MCP starts from it instead of growing its own variant.

## Decisions

### D1 Copy, then rename – no rewrite
Every file listed in the proposal is copied from AzDO MCP and only renamed (`AzdoMcp` → `SnowMcp`, `azdo-mcp` →
`snow-mcp`, `AzDO MCP Manager` → `Snow MCP Manager`, `trosinde/AzDO-mcp` → `trosinde/snow-mcp`). Content that only
applies to Azure DevOps (PAT, DPAPI rules, discovery, work item probe) is removed, not adapted. Where AzDO MCP has
something Snow MCP will need later (release, manual, screenshots), it is left out now and comes with its own change.

### D2 Skeleton that builds
The four projects and the test project exist with the target frameworks of the template and no feature code. One
smoke test in `tests/SnowMcp.Tests` keeps `dotnet test` meaningful. `SnowMcp.Manager` is an empty WPF app with a tray
icon placeholder, so the Windows job builds WPF from day one.

### D3 Same check names
The ruleset requires `Build and test (Windows)` and `OpenSpec validate`; the Linux job `Core tests (Linux) and licences`
runs but is not required – exactly as in the template. Keeping the names lets the setup script stay a copy.

### D4 Own certificate
A new certificate `CN=Snow MCP Manager`, independent of the other servers (RSA 3072, SHA-256, 3 years), created by the
setup script on its first run. Only the public part is committed.

### D5 Order of steps
`main` has no ruleset yet. The pull request of this change is merged first, then the owner runs the setup script.
From then on every change goes through a pull request. The PR of the planning documents (#1) is independent of this one.

## Risks

- A copied file still mentions Azure DevOps or PATs → task 5.2 greps for leftovers.
- The setup script needs admin rights → it runs only in a local session of the owner, never in a cloud session.

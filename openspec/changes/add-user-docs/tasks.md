# Tasks

## 1. Screenshots

- [x] 1.1 `tools/Screenshots` (copied from AzDO MCP, adapted): temporary profile, in-memory `FakeSnow`, placeholder catalog, rules and log; renders `connection-not-configured.png`, `connection.png`, `catalog.png`, `catalog-search.png`, `log.png`, `clients.png`, `approval.png` and the README pictures (D2) – verify: `dotnet build tools/Screenshots -c Release` on Linux; workflow `Screenshots` green on the PR
- [x] 1.2 `.github/workflows/screenshots.yml` with paths `src/SnowMcp.Manager/**`, `src/SnowMcp.Manager.Core/**`, `tools/Screenshots/**` – verify: run on the PR uploads artifact `screenshots`
- [x] 1.3 Pictures from the artifact committed after inspecting each one for real data (D5) – verify: manual check of every PNG (only `snow.example.local`, “Max Muster”, `REQ0010001`, placeholder `sys_id`s, `C:\Users\max.muster`)

## 2. Manual

- [x] 2.1 `docs/manual/index.md` and chapters 01–11 in English, UI texts quoted from the specs and code constants (D1) – verify: review against `openspec/specs` and `src/SnowMcp.Manager.Core/ViewModels`; every quoted message found by `grep` in `src/`
- [x] 2.2 `docs/manual/images/README.md` lists every picture – verify: every PNG in `images/` is listed and embedded in a chapter

## 3. Manual build

- [x] 3.1 `build/Build-Manual.ps1` and `build/ManualBuilder` copied and renamed, `Markdig` pinned centrally and referenced only by `ManualBuilder` (D4) – verify: `pwsh ./build/Build-Manual.ps1 -SkipPdf` writes `artifacts/manual/SnowMcp-Manual.html` on Linux; `python3 build/check-licenses.py SnowMcp.slnx` green
- [ ] 3.2 Release workflow builds `SnowMcp-Manual-<version>.pdf` and attaches it – after `add-packaging` (PR #29) is merged; verify: release dry run lists the PDF

## 4. README and developer docs

- [x] 4.1 `README.md` from the user's view with hero picture – verify: rendered on GitHub, links resolve
- [x] 4.2 `docs/development.md` sections "User manual" and "Screenshots", `CLAUDE.md` layout – verify: review
- [x] 4.3 `openspec validate --all --strict` – verify: command green

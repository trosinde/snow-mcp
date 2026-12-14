# user-docs Specification

## Purpose
The user documentation: README from the user's view, the user manual with screenshots rendered from the real Manager views with placeholder data, and its build into the release.

## Requirements

### Requirement: README from the user's view
`README.md` SHALL describe Snow MCP Manager for users: what it does, a hero screenshot, installation (setup and
portable ZIP), first steps, example questions, a security and privacy summary, and links to the manual and to
`docs/development.md` for developers.

#### Scenario: New user reads the README
- **WHEN** a user opens the repository page
- **THEN** the README shows the hero picture, the install steps and a link to `docs/manual/index.md`

### Requirement: Manual chapters
`docs/manual/` SHALL hold `index.md` and the chapters overview, requirements, installation, connection and sign-in,
catalog and permissions, MCP clients, tools, log and data, messages and troubleshooting, update and uninstall, and
reference, in English. UI texts and messages SHALL be quoted exactly as the program shows them.

#### Scenario: Message looked up
- **WHEN** the assistant reports `Snow MCP Manager is not running – approval not possible.`
- **THEN** the chapter "Messages and troubleshooting" lists this text with cause and fix

### Requirement: Screenshots from the real views
`tools/Screenshots` SHALL render the real Manager views – Connection (not configured and signed in), Catalog &
permissions, Log, MCP clients and the approval window – to `docs/manual/images/` and `docs/assets/`, and the workflow
`Screenshots` SHALL run it on Windows and upload the pictures.

#### Scenario: Manager view changed
- **WHEN** a pull request changes `src/SnowMcp.Manager/**`
- **THEN** the workflow `Screenshots` uploads the artifact `screenshots` with every picture

### Requirement: Placeholder data only
Screenshots and examples SHALL show placeholder data only: instance `https://snow.example.local`, person
“Max Muster”, request `REQ0010001` and `sys_id`s such as `a0000000000000000000000000000001`; never a real instance,
person, ticket number, `sys_id` or local user folder.

#### Scenario: Temporary profile hidden
- **WHEN** a view shows a path in the temporary profile of the tool
- **THEN** the picture shows `C:\Users\max.muster` instead

### Requirement: Manual build
`build/Build-Manual.ps1` SHALL build the manual into one HTML file with embedded pictures (any OS) and, on Windows,
a PDF `SnowMcp-Manual.pdf` with headless Edge; `-SkipPdf` SHALL build only the HTML. A missing chapter or picture
SHALL not stop the build.

#### Scenario: HTML on Linux
- **WHEN** `pwsh ./build/Build-Manual.ps1 -SkipPdf` runs on Linux
- **THEN** `artifacts/manual/SnowMcp-Manual.html` exists and contains every chapter

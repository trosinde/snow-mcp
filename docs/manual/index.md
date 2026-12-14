# Snow MCP Manager – User Manual

**The ServiceNow service catalog for your AI assistant – you decide what it may order.**

Manual for users and for IT. It describes how to install Snow MCP Manager, connect it to your ServiceNow instance, connect your AI assistant (Claude Code, Claude Desktop, GitHub Copilot CLI, VS Code with GitHub Copilot, OpenCode) and decide which parts of the catalog the assistant may see and which items it may order – directly, only after your approval, or not at all. It also covers all tools, the log, the messages and the command line.

<!-- Title page: everything above "## Contents" becomes the title page of the PDF (build/ManualBuilder). The build script adds version and date. -->

## Contents

1. [Overview](01-overview.md) – purpose, how it works, components, terms
2. [Requirements](02-requirements.md) – Windows, Microsoft Edge, ServiceNow, supported clients
3. [Installation](03-installation.md) – setup, silent installation, portable version, SmartScreen, AppLocker/WDAC
4. [Connection and sign-in](04-connection-and-sign-in.md) – instance URL, portal path, sign-in through Edge, MFA, sign out
5. [Catalog and permissions](05-catalog-and-permissions.md) – Read and Order rules, Ask, approval window, unsaved changes
6. [MCP clients](06-mcp-clients.md) – one-click setup, setup prompt, test question
7. [Tools](07-tools.md) – all eight tools with example questions
8. [Log and data](08-log-and-data.md) – log page, folders, retention, what is never logged
9. [Messages and troubleshooting](09-messages-and-troubleshooting.md) – messages of Manager and server with cause and fix
10. [Update and uninstall](10-update-and-uninstall.md) – updates, status in the footer, uninstall
11. [Reference](11-reference.md) – command line, paths, files, settings

Pictures: the pictures show the real user interface with sample data. [images/README.md](images/README.md) lists them and how they are made.

Conventions: texts that the software shows are in “quotes” or in `code`. Values in angle brackets such as `<host>` are to be replaced. All examples use placeholders: the instance `https://snow.example.local`, the person “Max Muster”, the request `REQ0010001` and `sys_id`s such as `a0000000000000000000000000000001`.

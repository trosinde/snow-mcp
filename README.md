<div align="center">

# Snow MCP Manager

**The ServiceNow service catalog for your AI assistant – you decide what it may order.**

<img src="docs/assets/hero.png" width="860" alt="Snow MCP Manager: page Catalog & permissions with Read and Order rules per catalog, category and item; at the bottom right the approval window: Claude Code wants to order Microsoft Visio Standard for Max Muster">

</div>

Finding the right catalog item, filling its form, chasing your requests and checking what waits for your approval –
your AI assistant now does that for you, in Claude Code, Claude Desktop, GitHub Copilot (CLI or VS Code) or OpenCode.
Snow MCP Manager connects it to the ServiceNow service catalog with your normal company sign-in: no API key, no
password, no OAuth client. You decide what the assistant may see and what it may order – directly, only after your
approval, or not at all. For Windows, without admin rights.

> **Status: first release.** The newest version is under
> [Releases](https://github.com/trosinde/snow-mcp/releases/latest) – with setup, portable version and the manual as
> PDF.

## Why Snow MCP Manager

### Signed in without a password

Enter your instance once. A hidden Microsoft Edge of its own signs in with your company sign-in; if it asks for a
confirmation (MFA), the window appears once. The session stays inside that Edge – Snow MCP never reads, stores or
logs cookies or tokens.

<img src="docs/assets/feature-connection.png" width="720" alt="Page Connection: instance https://snow.example.local, status Signed in, user Max Muster, Edge running hidden, catalog cache figures">

### You decide what the AI may order

By default the assistant may read the catalog but order nothing. Per catalog, category and item you set Read
(“Allowed”, “Blocked”) and Order (“Allowed”, “Ask”, “Blocked”). With “Ask”, an approval window shows the item, the
rule, the price and every form value, with “Order” and “Deny”. A whole category can never be ordered without your
confirmation.

### One click for your assistant

The page “MCP clients” adds the server to Claude Code, Claude Desktop, GitHub Copilot CLI, VS Code or OpenCode (also
in WSL) with one click – or you copy a ready prompt and the assistant sets itself up. No ServiceNow data goes into a
client configuration.

<img src="docs/assets/feature-clients.png" width="720" alt="Page MCP clients with one card each for Claude, GitHub Copilot and OpenCode and their setup status">

### Everything in the log

Every tool call with its rule and result: ordered with REQ number, denied, timed out, blocked. Metadata only – never
cookies, tokens, search terms, form values or people. Kept 30 days, local.

<img src="docs/assets/feature-log.png" width="720" alt="Page Log with tool calls of Claude Code, GitHub Copilot and OpenCode and the details of an order REQ0010001">

## Get started

1. **Download and install** – download `SnowMcp-win-Setup.exe` from the
   [newest release](https://github.com/trosinde/snow-mcp/releases/latest) and start it with a double-click. No admin
   prompt appears; the Manager then starts and its icon appears in the notification area of the taskbar.
2. **Connect** – on the page “Connection”, enter your instance (e.g. `https://snow.example.local`) and click
   “Connect & load catalog”. Confirm the company sign-in if the Edge window appears.
3. **Set your rules** – on “Catalog & permissions”, set the categories or items the assistant may order to “Ask”
   and click “Save”. Without this step the assistant can search and read, but not order.
4. **Connect your assistant** – on “MCP clients”, add the server to your assistant and restart it.
5. **Test** – ask your assistant: “Do I have pending approvals in ServiceNow?”

It also works without installing: extract `SnowMcp-<version>-portable.zip` into a folder of its own and start
`SnowMcp.Manager.exe` (without automatic updates).

Windows shows “Windows protected your PC”, or a company policy blocks the program? The chapter
[Installation](docs/manual/03-installation.md) of the manual describes what to do.

## What you can ask

```text
Is there a catalog item for Microsoft Visio? What does it cost and what do I have to fill in?
```

```text
Order Microsoft Visio Standard for me. Business justification: process diagrams for the onboarding project.
```

```text
What is the status of REQ0010001? Who still has to approve it?
```

```text
Which of my ServiceNow requests are still open?
```

```text
Show me the approvals waiting for me since yesterday, with price and for whom.
```

The assistant uses eight tools: search, browse, read an item, order, read a request, list your requests, find a
person for a form, list your pending approvals. It cannot cancel or change requests, approve or reject, or touch
anything outside the service catalog. All tools with examples: [manual, chapter Tools](docs/manual/07-tools.md).

## Security and privacy

- **Your session stays in Edge.** ServiceNow cookies live only in the Edge profile of Snow MCP
  (`%LOCALAPPDATA%\SnowMcpData\EdgeProfile`), the page token only inside Edge. Never in a log, the cache, the
  settings, a tool answer or a client configuration. “Sign out & forget session” deletes it.
- **You order, as yourself.** Orders appear in ServiceNow as your own actions, with your rights. ServiceNow's own
  approvals still apply.
- **Nothing ordered without your rule.** Order is Blocked by default; “Allowed” exists only per item; “Ask” denies
  after 2 minutes without an answer; there is no “Always allow”.
- **Only the catalog API of your instance.** The session service sends only `GET` and `POST` below `/api/` to the
  configured instance.
- **Local and without telemetry.** Settings, cache and log stay on your computer; nothing outside your user profile
  is written, no admin rights are needed.

Details: [Catalog and permissions](docs/manual/05-catalog-and-permissions.md) ·
[Log and data](docs/manual/08-log-and-data.md)

## Learn more

- **Manual** – as PDF `SnowMcp-Manual-<version>.pdf` in the
  [newest release](https://github.com/trosinde/snow-mcp/releases/latest) and in the program folder; source in
  [docs/manual](docs/manual/index.md)
- **Messages and troubleshooting** – [manual, chapter 9](docs/manual/09-messages-and-troubleshooting.md)
- **Development** – build, tests, screenshots and release: [docs/development.md](docs/development.md); scope and
  decisions: [docs/planning.md](docs/planning.md)

## Project

Every change is first described in [`openspec/`](openspec) and then implemented – see
[Development](docs/development.md#way-of-working-spec-driven-with-openspec).
[Contributing](CONTRIBUTING.md) · [Report a vulnerability](SECURITY.md) · License: [MIT](LICENSE)

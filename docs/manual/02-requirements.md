# Requirements

## Computer

| What | Requirement |
|---|---|
| Operating system | Windows 10 or 11, 64-bit (x64) |
| Rights | A normal user account. Installation, updates and uninstall need **no admin rights** and show no UAC prompt. |
| .NET | Nothing to install: Manager and server bring their own runtime. |
| Microsoft Edge | Must be installed (it is part of Windows). The session service starts it hidden with its own profile. Without Edge every call fails with “Microsoft Edge not found”. |
| Disk | About 200 MB for the program, a few MB for cache and log |

Snow MCP does not use your normal Edge profile and does not change it. Your open Edge windows are never touched.

## ServiceNow

| What | Requirement |
|---|---|
| Instance | A ServiceNow instance reachable over `https://` from your computer, e.g. `https://snow.example.local` |
| Account | Your normal company account. Snow MCP orders as you, with your rights: you see and order only what you could see and order in the portal yourself. |
| Sign-in | Company sign-in in the browser (single sign-on). If it asks for a confirmation (MFA), you confirm it once in the Edge window. |
| Service Portal | A portal for the links, default `sp` (`https://<instance>/sp`). If your company uses another portal, enter its path on the “Connection” page. |
| REST API | The standard Service Catalog API (`/api/sn_sc/servicecatalog/…`) and the Table API must be usable with your session, as they are for the portal. |

Orders appear in ServiceNow as your own actions. Ask your IT security and the ServiceNow platform team whether this use is allowed at your company before you use it for real orders.

## AI clients

Any client that can start a local MCP server over stdio works. The page “MCP clients” sets up these directly:

| Tool | Command line | Desktop |
|---|---|---|
| Claude | Claude Code | Claude Desktop |
| GitHub Copilot | GitHub Copilot CLI | VS Code with GitHub Copilot |
| OpenCode | OpenCode 1.x and 2.x, on Windows or in WSL | OpenCode Desktop (uses the OpenCode configuration) |

The client starts `snow-mcp.exe --stdio` itself. No ServiceNow address, password or token goes into a client configuration.

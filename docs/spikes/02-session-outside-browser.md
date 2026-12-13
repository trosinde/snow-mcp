# Spike 2: Session outside the browser

Date: 2026-12-13 · Status: **done (1 h / 4 h lifetime test not run)** · Predecessor: [Spike 1](01-browser-session-access.md)

This spike decides the architecture (see [planning](../planning.md)). Read-only calls only: no `order_now`, no `add_to_cart`.

## Questions
| # | Question | Decides |
|---|---|---|
| Q1 | Do cookies + `X-UserToken` from an Edge session also work from **another process** (PowerShell / .NET `HttpClient`) with a different user agent? | stdio only vs. pipe service |
| Q2 | Does sign-in run **silently** when a separate, hidden Edge (own profile folder, driven via DevTools protocol) opens the instance? Or does a login/MFA page appear? | Whether the MCP can sign in by itself |
| Q3 | Can that Edge read **all cookies** (incl. HttpOnly) and `g_ck`? | Whether automatic takeover works |
| Q4 | How long does the session live? Does `g_ck` rotate (per page / per session / after API calls)? | How often the MCP must refresh |

## Steps
1. **Q2 + Q3:** Start Edge with its own profile folder `%LOCALAPPDATA%\SnowSpike\EdgeProfile` and `--remote-debugging-port=9333` (first visible, then `--headless=new`). Open `https://<instance>.service-now.com/sp`, wait 20 s. Note: signed in without a click? Which page (SSO, MFA, portal)? Then read `Network.getAllCookies` (instance domain only) and `Runtime.evaluate("window.g_ck")` via the DevTools protocol. **Do not print values** – only cookie count and token length.
2. **Q1:** With these values, run read tests 0–4 from [Test-SnowAccess.ps1](Test-SnowAccess.ps1) from a **separate** PowerShell process (`Invoke-WebRequest`, own user agent). Pass values in memory only.
3. **Q4:** Compare `g_ck` right after step 1, after three API calls and after a page change (print equal/not equal only). Repeat read test 1 after 1 h and 4 h without reopening Edge.
4. Close Edge, delete the profile folder.

## Evaluation
| Result | Consequence |
|---|---|
| Q1 OK | **stdio like the other servers.** First client fetches the session, stores it in the Windows Credential Manager, further clients reuse it. |
| Q1 redirect/401 | Session is bound. **stdio adapter + central pipe service** sending all calls through one Edge. Adapter starts and checks the service itself. |
| Q2 silent OK | Sign-in fully automatic. |
| Q2 login/MFA | Show the window on first use; check whether a second start with the same profile folder stays silent. |
| Q2 fails | Fallback: use the session of the normal Edge profile via the intranet scraper. |
| Q3 no HttpOnly cookies | Only the pipe variant works (calls inside the browser). |
| Q4 `g_ck` rotates | MCP takes the new token from each response or fetches it again. |

## Results
| Question | Result | Note |
|---|---|---|
| Q1 | **Session is bound to the browser** | Cookies (8) + `X-UserToken` taken from Edge, sent from a separate PowerShell process: 401 on all read tests 0–4. Also 401 with the identical Edge user agent, with fresh cookies/token after a page change, and without the token. The same call as `fetch` inside Edge: 200. |
| Q2 | **Silent** | Fresh profile folder, visible window, 25 s: landed on the portal without any click, no login/MFA page. Run twice with the same result. Headless (`--headless=new`) not run yet. |
| Q3 | **Yes** | 8 cookies for the instance, 7 of them HttpOnly (incl. `JSESSIONID`, `glide_user_route`, `BIGipServer…`); `g_ck` (72 chars) readable via `Runtime.evaluate`. Reading them works, but they are useless outside Edge (Q1). |
| Q4 | **`g_ck` stable, lifetime not measured** | `g_ck` equal after 5 API calls and after a page change; cookies equal too. 1 h and 4 h checks skipped on request. |

**Architecture decision:** **Variant B – stdio adapter + central pipe service.** All calls run as `fetch` inside one Edge that the service owns. Variant A (cookies in the Credential Manager, `HttpClient`) is dropped. Requirement from this: the service must not leave Edge processes running, see [planning](../planning.md#architecture) and the concept, section 3.4.

Run it with the Copilot prompt [`.github/prompts/spike-02.prompt.md`](../../.github/prompts/spike-02.prompt.md).

---
mode: agent
description: Run spike 2 (ServiceNow session outside the browser) and record the result
---

Run the spike in `docs/spikes/02-session-outside-browser.md`, section "Steps", steps 1 to 4.

- Ask me for the ServiceNow instance URL first. Do not write it into any file in this repository.
- Write one PowerShell script for it under `docs/spikes/` (no admin rights, no extra packages; DevTools protocol via `System.Net.WebSockets.ClientWebSocket`). Reuse the read tests from `docs/spikes/Test-SnowAccess.ps1`.
- Never print, log or write cookies or tokens to a file. Output only counts, lengths and equal/not equal.
- Read-only calls only. No `order_now`, no `add_to_cart`, no other POST.
- Fill in the table "Results" in the spike document and derive the architecture decision from the table "Evaluation". Write it under "Architecture decision" and update "Architecture" in `docs/planning.md`.
- No company names, people, ticket numbers or `sys_id`s in the repository; it is public.
- Commit on a branch and open a pull request.

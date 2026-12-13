---
mode: agent
description: Run spike 3 (read my pending ServiceNow approvals) and record the result
---

Run the spike in `docs/spikes/03-pending-approvals.md`, section "Steps", steps 1 to 7.

- Ask me for the ServiceNow instance URL first. Do not write it into any file in this repository.
- Reuse the session handling from spike 2 if it exists under `docs/spikes/`; otherwise follow the "Vorbereitung" in `docs/spikes/Test-SnowAccess.ps1`.
- Never print, log or write cookies or tokens to a file. Print no names, numbers, prices or texts from approvals: only counts, field names, yes/no and timings.
- Read-only. Only GET requests. Never approve, reject or change anything.
- Fill in the table "Results" in the spike document and update "Approvals" in `docs/planning.md` from the table "Evaluation".
- No company names, people, ticket numbers or `sys_id`s in the repository; it is public.
- Commit on a branch and open a pull request.

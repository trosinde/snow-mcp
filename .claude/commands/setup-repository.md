---
description: Apply and audit the GitHub repository setup of trosinde/snow-mcp (ruleset, settings, signing certificate) – owner only, needs gh with admin rights
---

Bring trosinde/snow-mcp to the repository state of the capability `repository-setup` (OpenSpec change
`setup-repository`) and commit the public signing certificate. This needs admin rights on the repository through
the owner's own `gh` login, so it runs only in a local Claude Code session of the owner, never in a cloud session.
This is the first setup: the repository has GitHub defaults, there is no release and no signing secret yet, so the
script creates the certificate `CN=Snow MCP Manager` and both secrets.

Work step by step and stop at the first failure; report what failed and the exact output.

1. **Preconditions** – check, do not install anything without asking:
   - `pwsh --version` is 7 or later.
   - `gh auth status` shows the account `trosinde`, and
     `gh api repos/trosinde/snow-mcp --jq .permissions.admin` prints `true`.
   - The pull request of the change `setup-repository` is merged: `main` contains `build/Setup-Repository.ps1` and
     `.github/workflows/ci.yml`, and the checks `Build and test (Windows)` and `OpenSpec validate` have run at least
     once (otherwise the ruleset requires checks GitHub has never seen).
   - The working tree is clean (`git status --porcelain` is empty) and on an up-to-date `main`.
2. **Dry run**: `pwsh ./build/Setup-Repository.ps1 -WhatIf`. Show the owner the list of changes it would make
   (repository settings, security features, Actions settings, create ruleset "main protection", create certificate
   and set `SIGNING_PFX_BASE64`, `SIGNING_PFX_PASSWORD`) and ask for a go before continuing.
3. **Apply**: `pwsh ./build/Setup-Repository.ps1`. It is idempotent. It sets the repository settings, security
   features, Actions settings and the ruleset "main protection", creates the certificate, sets both secrets through
   stdin of `gh secret set`, writes `build/signing/SnowMcp.cer` and ends with an audit. Never print, log or commit a
   PFX or its password. Exit code 0 = everything matches; 1 = deviations (they are listed with `DIFF`): report them
   and stop.
   - If the fork pull request approval cannot be set through the API, the script prints a warning with the manual
     setting; ask the owner to set it in the GitHub UI, then continue.
4. **Audit again**: `pwsh ./build/Test-RepositorySetup.ps1` must report only `OK`. A second
   `pwsh ./build/Setup-Repository.ps1` must print `Signing certificate: reused <thumbprint>`.
5. **Commit the public certificate** – `main` is now protected, so through a pull request:
   - Read the thumbprint and expiry with
     `pwsh -c "$c = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new('build/signing/SnowMcp.cer'); '{0} {1:yyyy-MM-dd}' -f $c.Thumbprint, $c.NotAfter"`.
   - In `SECURITY.md` replace the placeholders of the section "Release signing" with
     `- SHA-1 thumbprint: <thumbprint>` and `- Valid until: <date>`.
   - Branch `chore/signing-certificate`, commit `build/signing/SnowMcp.cer` and `SECURITY.md` only
     (check `git status` – no `.pfx` anywhere), push, open a pull request "Add public signing certificate" with
     `gh pr create`, wait for the checks (`gh pr checks --watch`) and tell the owner the PR is ready to merge.
6. **Report**: thumbprint, expiry, audit result, PR link. Tick task 5.4 of `openspec/changes/setup-repository/tasks.md`
   in that pull request. Archiving the change (`openspec archive setup-repository`) comes after it is merged.

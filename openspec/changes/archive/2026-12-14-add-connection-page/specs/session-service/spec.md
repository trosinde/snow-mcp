## MODIFIED Requirements

### Requirement: Status and stop for the Manager

The pipe SHALL answer a status request with the Edge state (`Idle`, `Running`, `SigningIn`, `Unavailable`), the
number of connected clients and the instance host, SHALL accept a stop request that closes Edge at once, and SHALL
accept a forget request that removes the Edge session (requirement "Forget the Edge session").

#### Scenario: Stop Edge

- **WHEN** Edge runs and a client sends the stop request
- **THEN** Edge is closed, the status reports `Idle`, and the next call starts Edge again

#### Scenario: Forget request answered

- **WHEN** a client sends the forget request
- **THEN** the service answers it and keeps running for status requests and calls

## ADDED Requirements

### Requirement: Forget the Edge session

On a forget request the service SHALL close its Edge, end every `msedge.exe` that uses its profile folder and delete
that folder (`%LOCALAPPDATA%\SnowMcpData\EdgeProfile`), and nothing else. No call SHALL start Edge before this is
done. When the folder cannot be deleted the answer SHALL be `Edge session could not be removed: <cause>` and Edge
stays closed.

#### Scenario: Session forgotten

- **WHEN** Edge runs with a signed-in session and a client sends the forget request
- **THEN** no `msedge.exe` with the profile folder is left, the folder no longer exists and the status reports `Idle`
- **AND** the next call starts Edge with a new, empty profile folder and signs in again

#### Scenario: Call during forget

- **WHEN** a call arrives while the forget request runs
- **THEN** the call waits until the folder is deleted and then starts a new Edge

#### Scenario: Folder in use

- **WHEN** a file in the profile folder cannot be deleted
- **THEN** the answer starts with `Edge session could not be removed: ` and the status reports `Idle`

#### Scenario: Other folders untouched

- **WHEN** the forget request runs
- **THEN** the user's normal Edge profile, the catalog cache, the log, `permissions.json` and `settings.json` are unchanged

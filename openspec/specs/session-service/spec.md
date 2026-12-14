# session-service Specification

## Purpose
One background process per Windows user that owns the only Edge of Snow MCP, runs every ServiceNow REST call inside
the signed-in instance page and guarantees that no Edge process is left running.

## Requirements

### Requirement: One session service per user

The session service SHALL run as the background process `snow-mcp.exe service`, at most once per Windows user. A second
start while one is running SHALL exit with code 0 without starting a second Edge.

#### Scenario: Second start exits

- **WHEN** the session service runs and `snow-mcp.exe service` is started again by the same user
- **THEN** the new process exits with code 0 within 5 s
- **AND** exactly one `msedge.exe` process tree uses the profile folder `%LOCALAPPDATA%\SnowMcpData\EdgeProfile`

### Requirement: Pipe only for the own user

The session service SHALL accept clients only on a local named pipe whose name contains the user's SID, and SHALL
refuse connections from other user accounts and from the network.

#### Scenario: Other user is refused

- **WHEN** a process of another Windows user connects to the pipe of the session service
- **THEN** the connection is refused and the service keeps running for its own user

### Requirement: Clients start the service

A client (`snow-mcp.exe`) SHALL connect to the pipe and, when no service answers, start `snow-mcp.exe service` itself
and wait until it answers a ping. When no answer comes within 15 s, the call SHALL fail with an error naming the cause.

#### Scenario: Service not running

- **WHEN** no session service runs and `snow-mcp.exe check` is started
- **THEN** a session service is started, answers the ping and the check continues without user action

#### Scenario: Service does not answer

- **WHEN** the session service cannot be started or does not answer the ping within 15 s
- **THEN** the client fails with `Snow MCP session service did not answer within 15 s: <cause>` and exit code 1

### Requirement: Only ServiceNow API calls on the configured instance

The session service SHALL run only `GET` and `POST` requests whose path starts with `/api/` on the configured
instance. Other methods, absolute URLs to other hosts and other paths SHALL be refused without sending anything.

#### Scenario: Call to another host

- **WHEN** a client asks for `https://other.example.local/api/now/table/sys_user`
- **THEN** the service answers `Only GET and POST below /api/ on the configured instance are allowed.`
- **AND** Edge sends no request

#### Scenario: Allowed call

- **WHEN** a client asks for `GET /api/now/ui/user/current_user`
- **THEN** the service returns the HTTP status, the content type and the body of the response

### Requirement: Calls run inside Edge with the page token

Every allowed call SHALL run as `fetch` inside the instance page of the service's Edge, with the session cookies of
that page and the header `X-UserToken` set from the page's `g_ck` inside the page.

#### Scenario: Call with the browser session

- **WHEN** the user is signed in to the instance in the service's Edge and a client asks for `GET /api/now/ui/user/current_user`
- **THEN** the response status is 200 and the request carried the page's cookies and `X-UserToken`

### Requirement: Session values never leave Edge

Cookies and the token SHALL NOT be read by the service process, sent over the pipe, written to a log, a file or the
console, or contained in an error message.

#### Scenario: Log and pipe contain no session values

- **WHEN** a call runs and the service writes its log
- **THEN** neither the pipe messages nor the log nor the console output contain a cookie value or the value of `g_ck`

### Requirement: No instance configured

When no instance URL is configured, every call SHALL fail with
`No ServiceNow instance configured. Set instanceUrl in %APPDATA%\SnowMcp\settings.json.` and the service SHALL NOT start
Edge.

#### Scenario: Settings without instance

- **WHEN** `%APPDATA%\SnowMcp\settings.json` is missing or has no `instanceUrl`, and a client sends a call
- **THEN** the call fails with that message and no `msedge.exe` is started

### Requirement: Sign-in without user input

The service SHALL start its Edge hidden with its own profile folder and open the instance. When the company sign-in
completes without input, no window SHALL appear. When the sign-in needs a confirmation, the service SHALL show the Edge
window, wait at most 2 minutes for the instance page, then hide it again.

#### Scenario: Silent sign-in

- **WHEN** the company sign-in completes through Windows without input
- **THEN** the first call succeeds and no Edge window was shown

#### Scenario: Confirmation needed

- **WHEN** the sign-in stops on a confirmation page (MFA)
- **THEN** the Edge window is shown, and after the user confirms the call succeeds and the window is hidden

#### Scenario: Confirmation not given

- **WHEN** the instance page is not reached within 2 minutes of showing the window
- **THEN** the call fails with `Sign-in to <host> did not finish within 2 minutes.` and the window is closed

### Requirement: Expired session is renewed once

When a call returns 401, a redirect to a sign-in page or HTML instead of JSON, the service SHALL reload the instance
page and repeat the call exactly once. A second failure SHALL be returned to the client.

#### Scenario: Session expired

- **WHEN** a call returns 401 and the session can be renewed by reloading the page
- **THEN** the call is repeated once and its second response is returned

#### Scenario: Renewal fails

- **WHEN** the repeated call returns 401 again
- **THEN** the client receives status 401 and the call is not repeated a third time

### Requirement: Microsoft Edge missing

When Microsoft Edge is not installed, calls SHALL fail with `Microsoft Edge not found` and the service SHALL keep
running for status requests.

#### Scenario: No Edge on the machine

- **WHEN** no `msedge.exe` can be found and a client sends a call
- **THEN** the call fails with `Microsoft Edge not found`

### Requirement: Edge is tied to the service process

The service SHALL start Edge inside a Windows Job Object that kills all its processes when the job is closed, so Edge
ends together with the service, also when the service crashes or is killed.

#### Scenario: Service is killed

- **WHEN** the session service process is ended with `taskkill /F` while Edge runs
- **THEN** within 5 s no `msedge.exe` with the service's profile folder is left

### Requirement: Edge closes when idle

The service SHALL close Edge 10 minutes after the last call and start it again on the next call.

#### Scenario: Idle close and restart

- **WHEN** no call arrives for 10 minutes
- **THEN** Edge is closed and the status reports `Idle`
- **AND** the next call starts Edge again and succeeds

### Requirement: Service ends with its last client

When the last client has disconnected and none connects within 30 s, the service SHALL close Edge and exit.

#### Scenario: Last client gone

- **WHEN** the last `snow-mcp.exe` client disconnects and no other connects within 30 s
- **THEN** Edge is closed, the service exits, and no `msedge.exe` with its profile folder is left

### Requirement: Orphaned Edge is removed on start

On start the service SHALL end every `msedge.exe` process whose command line uses its profile folder, before it
starts its own Edge. Edge processes with other profiles SHALL NOT be touched.

#### Scenario: Leftover from an earlier run

- **WHEN** an `msedge.exe` with the profile folder `%LOCALAPPDATA%\SnowMcpData\EdgeProfile` runs and the service starts
- **THEN** that process is ended before the new Edge starts
- **AND** the user's normal Edge windows keep running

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

### Requirement: Connection check command

`snow-mcp.exe check` SHALL read the current user through the service and print `Connected to <host>.` with exit code
0, or the error and exit code 1. It SHALL print no user data, cookie or token. Output goes to stderr.

#### Scenario: Check succeeds

- **WHEN** the instance is configured and the sign-in works
- **THEN** `snow-mcp.exe check` prints `Connected to snow.example.local.` and exits with code 0

#### Scenario: Check fails

- **WHEN** no instance is configured
- **THEN** `snow-mcp.exe check` prints `No ServiceNow instance configured. Set instanceUrl in %APPDATA%\SnowMcp\settings.json.` and exits with code 1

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

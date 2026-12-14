# connection-page Specification

## Purpose
The Manager page where the user sets the ServiceNow instance, sees and controls the sign-in of the session service
and sees the figures of the local catalog cache.

## Requirements

### Requirement: Page layout
The page SHALL have the title `Connection`, the line `Enter the instance once. Sign-in runs on its own through your
Edge profile; no password, no API key.` and three cards in this order: `Instance`, `Sign-in`, `Catalog cache`.

#### Scenario: Page opens
- **WHEN** the user chooses `Connection` in the navigation
- **THEN** the title, the line and the cards `Instance`, `Sign-in` and `Catalog cache` are shown

### Requirement: Instance fields
The card `Instance` SHALL show the fields `ServiceNow URL` and `Portal path`, filled from
`%APPDATA%\SnowMcp\settings.json`, and the button `Connect & load catalog`. Without a stored URL the URL field SHALL
be empty with the hint `https://<instance>.service-now.com`; without a stored portal path the field SHALL show `sp`.

#### Scenario: Stored settings
- **WHEN** `settings.json` has `"instanceUrl": "https://snow.example.local"` and no `portalPath`
- **THEN** `ServiceNow URL` shows `https://snow.example.local` and `Portal path` shows `sp`

### Requirement: Input validation
`Connect & load catalog` SHALL accept only `https://<host>[:<port>]` without path, query, fragment or user info, and
a portal path of 1 to 40 letters, digits, `-` or `_`, the same rules the session service applies. Otherwise it SHALL
show `Enter the URL as https://<host>, without a path.` or `Portal path: 1 to 40 letters, digits, - or _.` and
change nothing.

#### Scenario: URL with a path
- **WHEN** the user enters `https://snow.example.local/sp` and clicks `Connect & load catalog`
- **THEN** the page shows `Enter the URL as https://<host>, without a path.` and `settings.json` is unchanged

#### Scenario: Plain http
- **WHEN** the user enters `http://snow.example.local`
- **THEN** the page shows `Enter the URL as https://<host>, without a path.` and nothing is written

#### Scenario: Bad portal path
- **WHEN** the user enters the portal path `sp/x`
- **THEN** the page shows `Portal path: 1 to 40 letters, digits, - or _.` and nothing is written

### Requirement: Settings are written in place
With valid input the page SHALL write `instanceUrl` (as `https://<host>[:<port>]`) and `portalPath` into
`settings.json` and SHALL keep every other key, its order and the comments. A missing file or folder SHALL be
created. A file that is not valid JSON SHALL stay untouched and the page SHALL show `Settings not saved: <cause>`.

#### Scenario: Other keys kept
- **WHEN** `settings.json` holds a comment and a `testing` section and the user connects to `https://snow.example.local`
- **THEN** the file has the new `instanceUrl` and `portalPath` and still the comment and the unchanged `testing` section

#### Scenario: Broken file
- **WHEN** `settings.json` is not valid JSON and the user connects
- **THEN** the file is unchanged and the page shows `Settings not saved: ` followed by the cause

### Requirement: Connect and load catalog
After writing the settings, `Connect & load catalog` SHALL run the connection test and, when it succeeds, load the
catalogs and their top-level categories as the page `Catalog & permissions` does. When the test fails the catalog
SHALL NOT be loaded. The button SHALL be disabled while this runs.

#### Scenario: First connect
- **WHEN** no instance was set, the user enters `https://snow.example.local` and clicks `Connect & load catalog`, and the sign-in works
- **THEN** the result reads `Connected to snow.example.local.`, the catalogs and categories are loaded and `items loaded` does not grow

#### Scenario: Sign-in fails
- **WHEN** the connection test fails
- **THEN** the settings stay written, the error is shown and no catalog call is sent

### Requirement: Instance change empties the catalog cache
When the saved host differs from the host before, the page SHALL empty the catalog cache before loading the catalog
and SHALL clear the shown user name. Permission rules SHALL stay unchanged.

#### Scenario: Other instance
- **WHEN** the cache holds entries of `snow.example.local` and the user connects to `https://other.example.local`
- **THEN** the cache holds only entries loaded from `other.example.local` and `permissions.json` is unchanged

### Requirement: Sign-in status pill
The card `Sign-in` SHALL show a pill from the session service's status: `Signed in` (Edge `Running`), `Waiting for
confirmation` (`SigningIn`), `Edge closed` (`Idle`), `Edge not found` (`Unavailable`), `Not running` (no service
answers) and `Not configured` (no instance set).

#### Scenario: Edge idle
- **WHEN** the service answers the status with `Idle`
- **THEN** the pill reads `Edge closed`

#### Scenario: No service
- **WHEN** no session service answers
- **THEN** the pill reads `Not running` and no service is started for the status

### Requirement: Sign-in rows
The card SHALL show the rows `User`, `How` (`Hidden Edge window, company sign-in, no click needed`), `Session stored`
(`In the Edge profile of Snow MCP · cookies never leave Edge`), `Edge`, `Service` and `Last result`. It SHALL NOT
offer an Edge profile choice or claim a stored session in the Windows Credential Manager.

#### Scenario: Rows from the status
- **WHEN** the service answers `Running`, 2 clients and host `snow.example.local`
- **THEN** `Edge` reads `Running hidden · closes after 10 min without calls` and `Service` reads `Running for snow.example.local · 2 connections`

### Requirement: Edge and Service row texts
`Edge` SHALL read `Closed · starts on the next call` (`Idle`), `Window shown for the sign-in confirmation`
(`SigningIn`), `Microsoft Edge not found` (`Unavailable`) or `–` without a service. `Service` SHALL read
`Not running · starts with the first call` when no service answers.

#### Scenario: Service not running
- **WHEN** no session service answers
- **THEN** `Edge` reads `–` and `Service` reads `Not running · starts with the first call`

### Requirement: Status refresh
The page SHALL ask the session service for its status when it is shown, after every action of the page and every
5 seconds while it is shown. A status request SHALL NOT start the session service.

#### Scenario: Confirmation window appears
- **WHEN** the page is shown and the service changes to `SigningIn`
- **THEN** within 5 seconds the pill reads `Waiting for confirmation`

### Requirement: Test connection
`Test connection` SHALL read the current user through the session service, starting it when needed. `Last result`
SHALL read `<hh:mm> · Connected to <host>.` on status 200, `<hh:mm> · ServiceNow answered <status> for the current
user.` on another status, or `<hh:mm> · <error>` when the call fails. The button SHALL be disabled without an
instance.

#### Scenario: Test succeeds
- **WHEN** the sign-in works and the user clicks `Test connection` at 09:14
- **THEN** `Last result` reads `09:14 · Connected to snow.example.local.`

#### Scenario: Test fails
- **WHEN** the service answers `Microsoft Edge not found`
- **THEN** `Last result` reads `<hh:mm> · Microsoft Edge not found`

### Requirement: User name only on screen
After a successful test the row `User` SHALL read `<display name> · from the Edge session`, or `Name not readable`
when the answer has none; before that `Not tested yet`. The name SHALL be kept in memory only and SHALL NOT be
written to a log, a file or the tray tooltip.

#### Scenario: Name shown
- **WHEN** the current user's display name is `Max Muster` and the test succeeds
- **THEN** `User` reads `Max Muster · from the Edge session` and no file under the data or settings folder contains `Max Muster`

### Requirement: Sign in again
`Sign in again` SHALL send the stop request to the session service, so Edge is closed at once, and then run the
connection test, which starts Edge and signs in again with the stored Edge session. If the company sign-in asks for
a confirmation, the Edge window SHALL appear as specified by the session service.

#### Scenario: Fresh sign-in
- **WHEN** Edge runs and the user clicks `Sign in again`
- **THEN** Edge is closed, started again, and `Last result` reads `<hh:mm> · Connected to <host>.`

### Requirement: Sign out and forget session
`Sign out & forget session` SHALL ask `Sign out and remove the Edge session of Snow MCP? Running calls fail; the
next call signs in again.` with `Sign out` and `Cancel`. `Sign out` SHALL send the forget request; `Last result`
SHALL read `<hh:mm> · Signed out. The Edge session was removed.` or the service's error, and `User` `Not tested yet`.

#### Scenario: Sign out
- **WHEN** the user clicks `Sign out & forget session` and then `Sign out`
- **THEN** the service's Edge profile folder no longer exists and the pill reads `Edge closed`

#### Scenario: Cancel
- **WHEN** the user clicks `Cancel`
- **THEN** nothing is sent to the session service

### Requirement: Confirmation note
Below the buttons the card SHALL show `If the company sign-in asks for a confirmation (MFA), the Edge window appears
once. Confirm there; after that it runs hidden again.`

#### Scenario: Note visible
- **WHEN** the page opens
- **THEN** the note is shown in the card `Sign-in`

### Requirement: Catalog cache figures
The card `Catalog cache` SHALL show the number of cached catalogs, categories and items with the labels `catalogs`,
`categories`, `items loaded`, the time of the last catalog load of this Manager as `hh:mm` (`–` before the first)
with the label `last refresh`, and the line `On connect only catalogs and categories are loaded. Items follow when a
category is opened or found by search.`

#### Scenario: Figures after a search
- **WHEN** the page `Catalog & permissions` found 3 new items by search and the user opens `Connection`
- **THEN** `items loaded` is 3 higher than before

### Requirement: Refresh
`Refresh` SHALL reload the catalogs and their top-level categories exactly like `Refresh` on the page `Catalog &
permissions`, update the figures and set `last refresh`. It SHALL be disabled without an instance and while a load
runs; an error SHALL be shown in the card.

#### Scenario: Refresh
- **WHEN** the user clicks `Refresh` at 10:02 and the load succeeds
- **THEN** `last refresh` reads `10:02`

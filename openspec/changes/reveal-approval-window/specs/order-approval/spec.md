## ADDED Requirements

### Requirement: Approval window reachable
`Open approvals (N)` in the tray SHALL bring every open approval window back: restore it when minimized, place it inside
the work area, show it in front and activate it. A newly opened window SHALL still not take the focus.

#### Scenario: Window minimized or off screen
- **WHEN** an approval window is minimized or outside the visible area and the user chooses `Open approvals (1)`
- **THEN** the window is shown at the bottom right of the work area in front of other windows

### Requirement: Approval window fits the screen
An approval window SHALL be placed only with its real height and placed again whenever its height changes. It SHALL
never be taller than the work area; the header and the `Deny` and `Order` buttons SHALL stay visible and the part in
between SHALL scroll.

#### Scenario: Many form values
- **WHEN** an approval window would be taller than the work area
- **THEN** it fills the work area height above the taskbar, the buttons are visible and the form values scroll

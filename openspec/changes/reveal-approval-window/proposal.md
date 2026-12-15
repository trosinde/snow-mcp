# Proposal

## Why

On Windows an approval window can exist (visible in the taskbar thumbnail) but not be reachable: it is minimized or
sits off screen, and it is created without activation (`ShowActivated="False"`). `Open approvals (N)` in the tray only
called `Activate()`, which does nothing for a minimized or misplaced window, so the user could not answer and the
request timed out.

## What changes

- `ApprovalWindow.Reveal()` restores a minimized window, shows it, re-asserts topmost and activates it.
- `Open approvals (N)` re-stacks all approval windows inside the work area and reveals them.
- The stacking keeps the left edge inside the work area.
- New windows are still shown without taking the focus.

## Impact

- `SnowMcp.Manager`: `Views/ApprovalWindow.xaml.cs`, `App.xaml.cs`.
- Spec `order-approval`.

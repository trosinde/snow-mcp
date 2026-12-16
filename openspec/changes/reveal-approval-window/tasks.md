# Tasks

## 1. Manager

- [x] 1.1 `ApprovalWindow.Reveal()`, re-stack and reveal on `Open approvals`, clamp left edge. Verify: CI build (Windows)

- [x] 1.2 Place again after `Show` and on every size change; `MaxHeight` = work area height; header and buttons outside the scroll area. Verify: CI build (Windows), screenshot `approval.png`

## 2. Check

- [x] 2.1 `openspec validate --all --strict`
- [ ] 2.2 Owner check on Windows: minimize or move an approval window off screen, choose `Open approvals (N)` in the tray, the window is back at the bottom right in front
- [ ] 2.3 Owner check on Windows: order an item with many form values via Ask; the whole window with `Order` and `Deny` is visible above the taskbar

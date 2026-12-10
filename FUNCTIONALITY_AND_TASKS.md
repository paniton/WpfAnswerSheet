# Functionality & Tasks — WpfAnswerSheet

## Project Governance & Roles
- **License**: Apache License 2.0 (Open-Source)
- **Author**: Panit Onpokaew
- **Co-Assistant**: Gemini

## Completed Features & Fixes (as of 2026-12-10)
- [x] **Batch Review "แก้เป็น" Column Binding (`MainWindow.xaml`)**: Converted the "แก้เป็น" column in the `ReviewIssues` `DataGrid` to `DataGridTemplateColumn` (`CellTemplate` + `CellEditingTemplate`) with a `ComboBox` bound to `AvailableChoices` and `OverrideChoice`.
- [x] **Per-Sheet Warnings & Review Split Layout**: Maintained left-pane `BatchResultRows` summary grid and right-pane per-sheet warnings panel (`SelectedSheetWarningsText` / `HasSelectedSheetWarnings`), `ReviewIssues` grid, row crop preview, and override action buttons.
- [x] **Override Clearing & Review Commands**: Wired `ClearSelectedOverrideCommand`, `ClearAllOverridesForSheetCommand`, and `ApplyReviewCommand` in the Batch Review panel.
- [x] **Unit Test Suite (`BatchReviewViewModelTests`)**: Stabilized STA execution and sample `OmrResult` creation, and added tests for `ClearSelectedOverrideCommand` and `ClearAllOverridesForSheetCommand`.
- [x] **Build & Test Verification (`Debug x64`)**: Verified all 6 solution projects build cleanly and all `16/16` tests in `WpfAnswerSheet.Tests` pass in Test Explorer.

## Remaining / Next Tasks
- [ ] **End-to-End Manual UI Verification (`Debug x64`)**: Run `WpfAnswerSheet.App` on `Debug x64` with scan images containing `BLANK` and `MULTI_MARK` questions and test selecting choices in the "แก้เป็น" column.
- [ ] **Override Clear & Recalculation End-to-End Check**: Test `ClearSelectedOverrideCommand`, `ClearAllOverridesForSheetCommand`, and `ApplyReviewCommand` interactively to verify score recalculation, `IsReviewed` row highlighting, `ReviewStatusText`, and status bar updates.
- [ ] **Excel Export Validation**: Export `.xlsx` after applying and clearing overrides to verify exported scores, counts, and reviewed values match the UI.
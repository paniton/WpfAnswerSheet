# Agent Memory Log — WpfAnswerSheet

## Project & Attribution Baseline
- **License**: Apache License 2.0 (open-source)
- **Author**: Panit Onpokaew
- **Co-Assistant**: Gemini

## Session Entry — 2026-12-10: Batch Review "แก้เป็น" Column, Override Tests & Stabilization

### Context & Problem Statement
- Author **Panit Onpokaew**, working with co-assistant **Gemini** on the open-source **Apache License 2.0** `WpfAnswerSheet` project, focused on stabilizing the Batch Review and Grading UI and unit tests on `Debug x64`.
- During UI testing on the `ReviewIssues` table (`BLANK` / `MULTI_MARK`), the dropdown popup in the "แก้เป็น" column appeared empty when opened.
- Additional unit test coverage was needed for `ClearSelectedOverrideCommand` and `ClearAllOverridesForSheetCommand` alongside existing `BatchReviewViewModelTests` cases.

### Root Causes & Fixes Applied
1. **Empty Dropdown in "แก้เป็น" Column (`src/WpfAnswerSheet.App/MainWindow.xaml`)**:
   - Switched the "แก้เป็น" column from `DataGridComboBoxColumn` to `DataGridTemplateColumn` with a `TextBlock` in `CellTemplate` and a `ComboBox` in `CellEditingTemplate` bound to `AvailableChoices` and `OverrideChoice` (`Mode=TwoWay, UpdateSourceTrigger=PropertyChanged`).
2. **Null `OmrResult` & State Setup in `BatchReviewViewModelTests`**:
   - Added `CreateSampleOmrResult` so `CreateSampleBatchItem` supplies a non-null `OmrResult` instance (including initialized `Warnings` and `Questions` dictionary when writable), preventing `NullReferenceException` when setting `SelectedBatchItem` or running `ClearFilesCommand`.
   - Added `item.FilePath` to `vm.ScanFilePaths` and configured warnings in `ClearFilesCommand_ShouldResetBatchRowsReviewIssuesAndWarnings` so `CanExecute(null)` and warning assertions match ViewModel state rules.
3. **Override Clearing Unit Tests**:
   - Added `ClearSelectedOverrideCommand_ShouldClearOverrideChoiceOnSelectedIssue` and `ClearAllOverridesForSheetCommand_ShouldClearOverrideChoicesOnAllIssuesInSheet` using `RunOnSta` and reflection-based issue item creation/property access.

### Verification & Lessons Learned
- `Rebuild Solution` on `Debug x64` succeeded across all 6 projects with `0` errors and `0` warnings.
- `Run All Tests` in Test Explorer passed `16/16` tests (`0` failed, `0` skipped).
- When test helpers instantiate cross-assembly or ViewModel-bound types via reflection, pass safe non-null defaults for collection/string/value parameters and unwrap `TargetInvocationException.InnerException` so underlying failures are easy to diagnose.
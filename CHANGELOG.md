# Changelog

All notable changes to `WpfAnswerSheet` (open-source under **Apache License 2.0**, authored by **Panit Onpokaew** with **Gemini** as co-assistant) are documented in this file.

## [Unreleased] - 2026-12-10

### Fixed
- Replaced `DataGridComboBoxColumn` in the "แก้เป็น" column of the `ReviewIssues` table (`src/WpfAnswerSheet.App/MainWindow.xaml`) with a `DataGridTemplateColumn` (`CellTemplate` displaying `OverrideChoice` and `CellEditingTemplate` hosting a `ComboBox` bound to `AvailableChoices` and `OverrideChoice` with `Mode=TwoWay, UpdateSourceTrigger=PropertyChanged`) so available choices render and update reliably.
- Fixed `NullReferenceException` in `BatchReviewViewModelTests` when setting `SelectedBatchItem` or running `ClearFilesCommand` by constructing a non-null sample `OmrResult` instance in `CreateSampleBatchItem`.
- Fixed state setup in `ClearFilesCommand_ShouldResetBatchRowsReviewIssuesAndWarnings` by adding `item.FilePath` to `ScanFilePaths` and supplying sample warnings so `CanExecute` and warning assertions execute accurately.

### Added
- Added unit tests in `BatchReviewViewModelTests` for `ClearSelectedOverrideCommand` and `ClearAllOverridesForSheetCommand` running on an STA thread.

### Verified
- Rebuilt the entire solution (`6` projects) on `Debug x64` with `0` errors and `0` warnings.
- Executed `WpfAnswerSheet.Tests` in Test Explorer with `16/16` tests passing (`0` failed, `0` skipped).
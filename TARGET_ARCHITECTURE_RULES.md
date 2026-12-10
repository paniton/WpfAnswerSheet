# Target Architecture Rules — WpfAnswerSheet

## 1. Governance, Licensing & Attribution
- **License**: `WpfAnswerSheet` is open-source software licensed under the **Apache License 2.0**.
- **Author**: **Panit Onpokaew**.
- **Co-Assistant**: **Gemini**.
- Architectural rules, UI patterns, and test conventions in this repository are maintained to support open-source clarity under Apache License 2.0 while honoring the author's design decisions and co-assistant verification workflows.

## 2. Layer Separation & Dependency Direction
- Maintain strict separation across the solution projects:
  - `WpfAnswerSheet.Core`: Core domain models, answer sheet layout definitions, answer key representation, grading contracts, and score calculation rules.
  - `WpfAnswerSheet.PdfGen`: A4 answer sheet PDF rendering and layout JSON generation.
  - `WpfAnswerSheet.OmrEngine`: Scan image preprocessing, orientation/rotation handling, mark fill ratio analysis, and per-question OMR result extraction.
  - `WpfAnswerSheet.ExcelExport`: Exporting batch grading and reviewed results into `.xlsx` workbooks.
  - `WpfAnswerSheet.App`: WPF desktop application (`MainWindow.xaml`, ViewModels, application services, and UI binding helpers).
  - `WpfAnswerSheet.Tests`: Automated unit tests (`xUnit`) covering models, services, ViewModels, commands, and UI-adjacent state transitions.
- Avoid putting WPF UI controls, `Dispatcher` dependencies, or file dialog logic into `WpfAnswerSheet.Core`, `WpfAnswerSheet.PdfGen`, `WpfAnswerSheet.OmrEngine`, or `WpfAnswerSheet.ExcelExport`.

## 3. Batch Review & DataGrid Binding Rules
- Keep batch sheet summaries (`BatchResultRows`) and granular question-level items (`ReviewIssues`) cleanly separated by responsibility:
  - `BatchResultRows` tracks per-sheet summary metrics (`FileName`, `StudentId`, `Score`, `CorrectCount`, `WrongCount`, `BlankCount`, `MultiMarkCount`, `IsReviewed`, `ReviewStatusText`).
  - `ReviewIssues` tracks per-question items requiring manual attention (`BLANK` / `MULTI_MARK`), original state, answer key reference, override selection (`OverrideChoice`), effective status, and row crop preview.
- In `MainWindow.xaml`, implement editable per-row selection in the `ReviewIssues` grid using `DataGridTemplateColumn` (`CellTemplate` for display and `CellEditingTemplate` with `ComboBox` bound to `AvailableChoices` and `OverrideChoice`) so cell editing and dropdown population remain reliable across selection changes and row updates.
- Ensure override clearing commands (`ClearSelectedOverrideCommand`, `ClearAllOverridesForSheetCommand`) and review application (`ApplyReviewCommand`) keep UI state, row review indicators, and recalculated scores consistent.

## 4. Unit Testing & STA Dispatcher Rules
- Execute tests that instantiate ViewModels or properties requiring a WPF `Dispatcher` on an STA thread (`ApartmentState.STA`) with clean dispatcher shutdown handling.
- Ensure test helpers construct valid sample objects (`OmrResult`, `GradedSheetResult`, `SheetBatchItem`, and review issue items) rather than passing uninitialized `null` references where non-null properties or collections are read.
- Set up all preconditions required by command `CanExecute` guards and selection handlers (such as `ScanFilePaths`, `SelectedBatchItem`, and warnings) before asserting command execution and state resets.
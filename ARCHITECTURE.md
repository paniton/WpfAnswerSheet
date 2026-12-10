# Architecture — WpfAnswerSheet

## 1. High-Level System Overview & Project Ownership
`WpfAnswerSheet` is an open-source `.NET 8` Windows Presentation Foundation (`WPF`) desktop application released under the **Apache License 2.0**, authored by **Panit Onpokaew** with **Gemini** acting as co-assistant. It is designed for generating A4 OMR answer sheets, grading scanned sheets in batches, reviewing ambiguous marks (`BLANK` and `MULTI_MARK`), applying manual answer overrides, and exporting graded results to Excel (`.xlsx`).

## 2. Project & Module Responsibilities
- **`WpfAnswerSheet.Core`**:
  - Defines core data structures such as `AnswerSheetLayout`, `AnswerKey`, `GradedSheetResult`, and `GradedQuestionResult`.
  - Encapsulates grading rules, score calculation, and answer comparison logic independent of UI frameworks.
- **`WpfAnswerSheet.PdfGen`**:
  - Generates printable A4 answer sheet PDFs and matching layout JSON definitions based on configured question counts, choice counts, ID digit lengths, and prefilled fields.
- **`WpfAnswerSheet.OmrEngine`**:
  - Processes scanned sheet images, handles orientation/rotation correction and alignment, evaluates mark fill ratios against `MarkFillThreshold`, and produces per-question OMR results and warnings.
- **`WpfAnswerSheet.ExcelExport`**:
  - Formats batch grading and post-review results into `.xlsx` spreadsheets for distribution and record-keeping.
- **`WpfAnswerSheet.App`**:
  - Implements the desktop UI in `MainWindow.xaml` with a two-tab workflow:
    - **Tab 1 (`SheetDesignerViewModel`)**: Answer sheet layout design and PDF/JSON generation.
    - **Tab 2 (`BatchGradingViewModel`, `BatchResultRowViewModel`, `BatchGradingService`)**: Batch configuration, batch grading execution, per-sheet warnings, manual review/override editing, score recalculation, and Excel export.
- **`WpfAnswerSheet.Tests`**:
  - Contains `xUnit` test classes (including `BatchReviewViewModelTests`) using STA thread helpers where `Dispatcher` or WPF-bound ViewModels are exercised.

## 3. Batch Grading, Warnings & Manual Review Data Flow
1. **Batch Configuration & Execution**:
   - The user provides a layout JSON path, subject code, points per question, `MarkFillThreshold` (`0.10–0.90`), answer key string/file, and scan image paths, then runs `RunBatchGradingCommand`.
2. **Batch Results & Sheet Selection**:
   - `BatchResultRows` presents each processed sheet with `FileName`, `StudentId`, `Score`, `CorrectCount`, `WrongCount`, `BlankCount`, `MultiMarkCount`, `IsReviewed`, and `ReviewStatusText`.
   - Selecting a row updates `SelectedBatchRow` and `SelectedBatchItem`, refreshing per-sheet warnings (`SelectedSheetWarnings`, `HasSelectedSheetWarnings`, `SelectedSheetWarningsText`) and populating `ReviewIssues` for `BLANK` and `MULTI_MARK` questions.
3. **Override Editing, Clearing & Recalculation**:
   - In the `ReviewIssues` grid, the "แก้เป็น" column (`DataGridTemplateColumn`) lets the user pick a replacement choice (`OverrideChoice`) from `AvailableChoices` while previewing the cropped answer row image (`SelectedReviewIssue.CropImage`).
   - Users can clear a single override (`ClearSelectedOverrideCommand`), clear all overrides for the selected sheet (`ClearAllOverridesForSheetCommand`), or apply edits to recalculate scores and update review status (`ApplyReviewCommand`).
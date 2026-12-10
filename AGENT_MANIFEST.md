# Agent Manifest — WpfAnswerSheet

## Project Metadata & Governance (2026-12-10)
- **Project**: `WpfAnswerSheet` (Open-source `.NET 8` WPF desktop application)
- **License**: **Apache License 2.0**
- **Author**: **Panit Onpokaew**
- **Co-Assistant**: **Gemini**
- **Target Framework**: `.NET 8`
- **Active Configuration**: `Debug x64`
- **Projects in Solution**:
  1. `WpfAnswerSheet.Core`
  2. `WpfAnswerSheet.PdfGen`
  3. `WpfAnswerSheet.OmrEngine`
  4. `WpfAnswerSheet.ExcelExport`
  5. `WpfAnswerSheet.App`
  6. `WpfAnswerSheet.Tests`

## Verified Build & Test State
- **Solution Rebuild (`Debug x64`)**: All 6 projects succeeded (`0 Errors`, `0 Warnings`).
- **Test Explorer (`WpfAnswerSheet.Tests`)**: `16/16` passed (`0 Failed`, `0 Skipped`, `0 Warnings`).
- **Key Verified Test Suite**: `BatchReviewViewModelTests` covering:
  - `BatchResultRowViewModel` default unreviewed initialization (`ผลเดิม`, `IsReviewed = false`)
  - `BatchResultRowViewModel` `PropertyChanged` notifications on item and review status updates
  - `SelectedSheetWarnings` aggregation, deduplication, formatting, and `PropertyChanged` notifications when `SelectedBatchItem` changes
  - `ClearFilesCommand` resetting scan paths, batch results, batch result rows, review issues, selection properties, and per-sheet warnings
  - `ClearSelectedOverrideCommand` clearing `OverrideChoice` on the selected issue while preserving other items
  - `ClearAllOverridesForSheetCommand` clearing `OverrideChoice` across review issues in the sheet

## Active UI & Workflow Scope
- **Tab 1 — Sheet Designer (`SheetDesignerViewModel`)**: Configures A4 answer sheet parameters, student/subject ID digit counts, question count, choice count (`2–10`), prefilled values, PDF output path, and layout JSON output path.
- **Tab 2 — Batch Grading, Review & Export (`BatchGradingViewModel`)**: Manages layout JSON, subject code, points per question, `MarkFillThreshold` (`0.10–0.90`), answer key import/export, scan file list, batch execution, per-sheet warnings display, `ReviewIssues` table with `DataGridTemplateColumn` ("แก้เป็น"), row crop preview, override clearing commands, `ApplyReviewCommand`, and `.xlsx` export.
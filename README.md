# WpfAnswerSheet

`WpfAnswerSheet` is an open-source `.NET 8` Windows Presentation Foundation (`WPF`) desktop application released under the **Apache License 2.0**, authored by **Panit Onpokaew** with **Gemini** serving as the AI co-assistant. It is designed for generating A4 Optical Mark Recognition (`OMR`) answer sheets, running batch grading on scanned sheets, reviewing and overriding ambiguous marks (`BLANK` and `MULTI_MARK`), and exporting results to Excel (`.xlsx`).

## Project Metadata & Ownership

* **License**: Open-source software under the **Apache License 2.0**.
* **Author**: **Panit Onpokaew**.
* **Co-Assistant**: **Gemini**.

## Solution Architecture

The solution is organized into six projects under `WpfAnswerSheet`:

* **`WpfAnswerSheet.Core`**: Defines core domain models, answer sheet layout definitions, answer key contracts, and grading logic independent of UI frameworks.
* **`WpfAnswerSheet.PdfGen`**: Generates printable A4 answer sheet PDFs and matching layout JSON files from sheet designer settings.
* **`WpfAnswerSheet.OmrEngine`**: Handles scan image alignment/orientation correction, mark fill detection against `MarkFillThreshold`, and per-question OMR extraction.
* **`WpfAnswerSheet.ExcelExport`**: Exports batch grading and reviewed results into `.xlsx` spreadsheets.
* **`WpfAnswerSheet.App`**: Provides the WPF desktop interface (`MainWindow.xaml`), ViewModels (`SheetDesignerViewModel`, `BatchGradingViewModel`, `BatchResultRowViewModel`), and application services (`BatchGradingService`).
* **`WpfAnswerSheet.Tests`**: Contains `xUnit` unit tests covering ViewModels, commands, state transitions, and review workflows[cite: 3].

## Key Workflows

### 1. Sheet Designer (`1. สร้างกระดาษคำตอบ (Sheet Designer)`)

Configure A4 answer sheet parameters and generate output files:

* Set the answer sheet title and digit lengths for student IDs (`1–20`) and subject codes (`1–12`).
* Set the number of questions (`1–100`) and choice count (`2–10`).
* Optionally configure prefilled student ID and subject code values.
* Specify output paths for the generated PDF and layout JSON file, then generate both artifacts.

### 2. Batch Grading, Review & Excel Export (`2. ตรวจแบบ Batch, Review และส่งออก Excel`)

Run batch grading, inspect warnings, override ambiguous marks, and export results:

* Select a layout JSON file, specify the subject code, points per question, and `MarkFillThreshold` (`0.10–0.90`), and enter, import, or export the answer key.
* Add scan images, clear the file list when needed, run batch grading, and inspect per-sheet results in `BatchResultRows` (`ไฟล์`, `รหัสนักเรียน`, `คะแนน`, `ถูก`, `ผิด`, `ว่าง`, `ซ้ำ`, `สถานะ Review`)[cite: 2].
* Select a row to inspect per-sheet warnings (`SelectedSheetWarningsText` / `HasSelectedSheetWarnings`) and review `BLANK` and `MULTI_MARK` items in `ReviewIssues`.
* Preview the cropped answer row image (`SelectedReviewIssue.CropImage`) for the selected question and choose a replacement answer in the **"แก้เป็น"** column (`DataGridTemplateColumn` backed by `AvailableChoices` and `OverrideChoice`)[cite: 2].
* Clear an override for the selected question (`ClearSelectedOverrideCommand`), clear overrides for the sheet (`ClearAllOverridesForSheetCommand`), apply changes to recalculate scores (`ApplyReviewCommand`), and export results to `.xlsx`[cite: 2].

## Building & Running Tests (`Debug x64`)

Follow these steps in Visual Studio 2022 on `Debug x64`:

1. Open the solution and select the `Debug` configuration with the `x64` platform[cite: 3].
2. Run **Rebuild Solution** and verify all 6 projects build with `0` errors and `0` warnings[cite: 3].
3. Open **Test Explorer** and run **Run All Tests** (`WpfAnswerSheet.Tests`, including `BatchReviewViewModelTests` on an STA thread; verified at `16/16` passing tests)[cite: 3, 4].

## License

Licensed under the **Apache License 2.0**. Authored by **Panit Onpokaew** with **Gemini** as co-assistant.
# Contributing to WpfAnswerSheet

## 1. Open-Source License & Attribution
- `WpfAnswerSheet` is an open-source project licensed under the **Apache License 2.0**.
- **Author**: **Panit Onpokaew**.
- **Co-Assistant**: **Gemini**.
- Any contribution or documentation update submitted to the repository should align with the **Apache License 2.0** terms and preserve accurate attribution.

## 2. Environment & Configuration Standards
- Use `.NET 8` and select the `Debug` configuration with the `x64` platform (`Debug x64`) in Visual Studio 2022 when building and running tests.
- Keep changes focused and well-scoped across the relevant projects (`Core`, `PdfGen`, `OmrEngine`, `ExcelExport`, `App`, and `Tests`).

## 3. UI & ViewModel Guidelines
- Preserve clean MVVM separation between `MainWindow.xaml` and ViewModels (`BatchGradingViewModel`, `BatchResultRowViewModel`, `SheetDesignerViewModel`).
- When editing `DataGrid` columns in the Batch Review panel, verify that binding paths (`AvailableChoices`, `OverrideChoice`, `SelectedReviewIssue`, command bindings) match the ViewModel and item model properties and test interactive cell editing on `Debug x64`.

## 4. Unit Testing & Pre-Commit Checklist
- Add or update `xUnit` tests in `WpfAnswerSheet.Tests` whenever changing ViewModel behavior, commands, state resets, or review logic.
- Run WPF-related or `Dispatcher`-sensitive ViewModel tests on an STA thread (`ApartmentState.STA`) and initialize required test fixtures and collections cleanly.
- Before committing:
  1. Run **Rebuild Solution** on `Debug x64` and confirm `0` errors and `0` warnings.
  2. Run **Run All Tests** in Test Explorer and confirm all tests pass (`16/16` baseline).
  3. Inspect `git status` and `git diff` to ensure no unintended files or temporary artifacts are included.
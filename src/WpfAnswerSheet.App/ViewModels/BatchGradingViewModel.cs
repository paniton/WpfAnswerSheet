using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using WpfAnswerSheet.App.Services;
using WpfAnswerSheet.Core;
using WpfAnswerSheet.OmrEngine;
using WpfAnswerSheet.PdfGen;

namespace WpfAnswerSheet.App.ViewModels;

public sealed class BatchGradingViewModel : INotifyPropertyChanged
{
    private readonly BatchGradingService _gradingService;
    private readonly Dictionary<string, Dictionary<int, string?>> _overridesByFile = new(StringComparer.OrdinalIgnoreCase);

    private string _layoutJsonPath = string.Empty;
    private string _subjectCode = "CS101";
    private double _pointsPerQuestion = 1.0;
    private double _markFillThreshold = 0.35;
    private string _answerKeyInput = "ABCDEABCDEABCDEABCDEABCDEABCDE";
    private string _statusMessage = "เลือกไฟล์ .layout.json, เพิ่มภาพสแกนกระดาษคำตอบ และกรอกเฉลยเพื่อเริ่มตรวจแบบ Batch";
    private bool _isError;
    private bool _isBusy;
    private int _lastQuestionCount = 30;
    private AnswerKey? _lastAnswerKey;
    private AnswerSheetLayout? _lastLayout;
    private OmrOptions? _lastOmrOptions;
    private SheetBatchItem? _selectedBatchItem;
    private BatchResultRowViewModel? _selectedBatchRow;
    private ReviewIssueItem? _selectedReviewIssue;

    public BatchGradingViewModel()
        : this(new BatchGradingService())
    {
    }

    public BatchGradingViewModel(BatchGradingService gradingService)
    {
        _gradingService = gradingService;

        string defaultJson = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "WpfAnswerSheet",
            "Templates",
            "AnswerSheet_30Q.layout.json");

        if (File.Exists(defaultJson))
        {
            _layoutJsonPath = defaultJson;
        }

        BrowseLayoutJsonCommand = new RelayCommand(_ => BrowseLayoutJson(), _ => !IsBusy);
        ImportAnswerKeyCommand = new RelayCommand(_ => ImportAnswerKey(), _ => !IsBusy);
        ExportAnswerKeyCommand = new RelayCommand(_ => ExportAnswerKey(), _ => !IsBusy);
        AddScanFilesCommand = new RelayCommand(_ => AddScanFiles(), _ => !IsBusy);
        ClearFilesCommand = new RelayCommand(_ => ClearFiles(), _ => !IsBusy && ScanFilePaths.Count > 0);
        RunBatchGradingCommand = new RelayCommand(async _ => await RunBatchGradingAsync(), _ => !IsBusy && ScanFilePaths.Count > 0);
        ExportExcelCommand = new RelayCommand(_ => ExportExcel(), _ => !IsBusy && BatchResults.Count > 0);
        ClearSelectedOverrideCommand = new RelayCommand(
            _ => ClearSelectedOverride(),
            _ => !IsBusy && SelectedReviewIssue is not null && !string.IsNullOrWhiteSpace(SelectedReviewIssue.OverrideChoice));
        ClearAllOverridesForSheetCommand = new RelayCommand(
            _ => ClearAllOverridesForSheet(),
            _ => !IsBusy && SelectedBatchItem is not null && ReviewIssues.Any(i => !string.IsNullOrWhiteSpace(i.OverrideChoice)));
        ApplyReviewCommand = new RelayCommand(
            _ => ApplyReviewForSelectedSheet(),
            _ => !IsBusy && SelectedBatchItem is not null && ReviewIssues.Count > 0);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<string> ScanFilePaths { get; } = [];
    public ObservableCollection<SheetBatchItem> BatchResults { get; } = [];
    public ObservableCollection<BatchResultRowViewModel> BatchResultRows { get; } = [];
    public ObservableCollection<ReviewIssueItem> ReviewIssues { get; } = [];

    public string LayoutJsonPath
    {
        get => _layoutJsonPath;
        set => SetField(ref _layoutJsonPath, value);
    }

    public string SubjectCode
    {
        get => _subjectCode;
        set => SetField(ref _subjectCode, value);
    }

    public double PointsPerQuestion
    {
        get => _pointsPerQuestion;
        set => SetField(ref _pointsPerQuestion, value);
    }

    public double MarkFillThreshold
    {
        get => _markFillThreshold;
        set => SetField(ref _markFillThreshold, value);
    }

    public string AnswerKeyInput
    {
        get => _answerKeyInput;
        set => SetField(ref _answerKeyInput, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetField(ref _statusMessage, value);
    }

    public bool IsError
    {
        get => _isError;
        set => SetField(ref _isError, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (SetField(ref _isBusy, value))
            {
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public BatchResultRowViewModel? SelectedBatchRow
    {
        get => _selectedBatchRow;
        set
        {
            if (SetField(ref _selectedBatchRow, value))
            {
                SelectedBatchItem = value?.Item;
            }
        }
    }

    public SheetBatchItem? SelectedBatchItem
    {
        get => _selectedBatchItem;
        set
        {
            if (SetField(ref _selectedBatchItem, value))
            {
                if (_selectedBatchRow?.Item != value)
                {
                    _selectedBatchRow = value is null
                        ? null
                        : BatchResultRows.FirstOrDefault(r => r.Item == value);
                    OnPropertyChanged(nameof(SelectedBatchRow));
                }

                LoadReviewIssuesForSelectedSheet();
                NotifySelectedSheetWarningsChanged();
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public ReviewIssueItem? SelectedReviewIssue
    {
        get => _selectedReviewIssue;
        set
        {
            if (SetField(ref _selectedReviewIssue, value))
            {
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public IReadOnlyList<string> SelectedSheetWarnings =>
        SelectedBatchItem is null
            ? []
            : SelectedBatchItem.GradedResult.Warnings
                .Concat(SelectedBatchItem.OmrResult.Warnings)
                .Distinct()
                .ToList();

    public bool HasSelectedSheetWarnings => SelectedSheetWarnings.Count > 0;

    public string SelectedSheetWarningsText =>
        HasSelectedSheetWarnings
            ? string.Join("\n• ", SelectedSheetWarnings.Prepend("คำเตือนของแผ่นที่เลือก:"))
            : "ไม่มีคำเตือน (Warnings) สำหรับแผ่นที่เลือก";

    public ICommand BrowseLayoutJsonCommand { get; }
    public ICommand ImportAnswerKeyCommand { get; }
    public ICommand ExportAnswerKeyCommand { get; }
    public ICommand AddScanFilesCommand { get; }
    public ICommand ClearFilesCommand { get; }
    public ICommand RunBatchGradingCommand { get; }
    public ICommand ExportExcelCommand { get; }
    public ICommand ClearSelectedOverrideCommand { get; }
    public ICommand ClearAllOverridesForSheetCommand { get; }
    public ICommand ApplyReviewCommand { get; }

    private void BrowseLayoutJson()
    {
        var dialog = new OpenFileDialog
        {
            Title = "เลือกไฟล์ Layout JSON (.layout.json)",
            Filter = "Layout JSON (*.json)|*.json"
        };

        if (dialog.ShowDialog() == true)
        {
            LayoutJsonPath = dialog.FileName;
        }
    }

    private void ImportAnswerKey()
    {
        try
        {
            var dialog = new OpenFileDialog
            {
                Title = "นำเข้าไฟล์เฉลยคำตอบ (JSON หรือ CSV)",
                Filter = "Answer Key Files (*.json;*.csv)|*.json;*.csv|JSON Files (*.json)|*.json|CSV Files (*.csv)|*.csv"
            };

            if (dialog.ShowDialog() != true)
                return;

            AnswerKeyDocumentDto imported = _gradingService.ImportAnswerKeyFromFile(dialog.FileName);

            if (!string.IsNullOrWhiteSpace(imported.SubjectCode) && imported.SubjectCode != "UNSPECIFIED")
            {
                SubjectCode = imported.SubjectCode;
            }

            PointsPerQuestion = imported.PointsPerQuestion;
            AnswerKeyInput = string.Join(
                ", ",
                imported.Answers.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}:{kv.Value}"));

            IsError = false;
            StatusMessage = $"นำเข้าเฉลยจาก '{Path.GetFileName(dialog.FileName)}' สำเร็จ ({imported.Answers.Count} ข้อ)";
        }
        catch (Exception ex)
        {
            IsError = true;
            StatusMessage = $"นำเข้าไฟล์เฉลยไม่สำเร็จ: {ex.Message}";
        }
    }

    private void ExportAnswerKey()
    {
        try
        {
            int expectedCount = 0;
            if (!string.IsNullOrWhiteSpace(LayoutJsonPath) && File.Exists(LayoutJsonPath))
            {
                expectedCount = _gradingService.LoadLayout(LayoutJsonPath).QuestionCount;
            }

            var dialog = new SaveFileDialog
            {
                Title = "บันทึกไฟล์เฉลยคำตอบ (JSON หรือ CSV)",
                Filter = "JSON File (*.json)|*.json|CSV File (*.csv)|*.csv",
                FileName = $"AnswerKey_{SubjectCode}_{DateTime.Now:yyyyMMdd}.json"
            };

            if (dialog.ShowDialog() != true)
                return;

            _gradingService.ExportAnswerKeyToFile(
                filePath: dialog.FileName,
                subjectCode: SubjectCode,
                pointsPerQuestion: PointsPerQuestion,
                rawAnswers: AnswerKeyInput,
                expectedQuestionCount: expectedCount);

            IsError = false;
            StatusMessage = $"บันทึกไฟล์เฉลยสำเร็จ: {dialog.FileName}";
        }
        catch (Exception ex)
        {
            IsError = true;
            StatusMessage = $"บันทึกไฟล์เฉลยไม่สำเร็จ: {ex.Message}";
        }
    }

    private void AddScanFiles()
    {
        var dialog = new OpenFileDialog
        {
            Title = "เลือกไฟล์ภาพกระดาษคำตอบที่สแกน (รองรับหลายไฟล์)",
            Filter = "Image Files (*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff)|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff",
            Multiselect = true
        };

        if (dialog.ShowDialog() == true)
        {
            foreach (string file in dialog.FileNames)
            {
                if (!ScanFilePaths.Contains(file, StringComparer.OrdinalIgnoreCase))
                {
                    ScanFilePaths.Add(file);
                }
            }

            IsError = false;
            StatusMessage = $"เพิ่มไฟล์สแกนในคิวแล้วทั้งหมด {ScanFilePaths.Count} แผ่น";
            CommandManager.InvalidateRequerySuggested();
        }
    }

    private void ClearFiles()
    {
        ScanFilePaths.Clear();
        BatchResults.Clear();
        BatchResultRows.Clear();
        ReviewIssues.Clear();
        SelectedReviewIssue = null;
        _overridesByFile.Clear();
        SelectedBatchRow = null;
        SelectedBatchItem = null;
        NotifySelectedSheetWarningsChanged();
        IsError = false;
        StatusMessage = "ล้างรายการไฟล์สแกนและผลตรวจแล้ว";
        CommandManager.InvalidateRequerySuggested();
    }

    private async Task RunBatchGradingAsync()
    {
        try
        {
            if (MarkFillThreshold is < 0.10 or > 0.90)
                throw new ArgumentOutOfRangeException(nameof(MarkFillThreshold), "ค่าเกณฑ์ความเข้มรอยฝน (MarkFillThreshold) ต้องอยู่ระหว่าง 0.10 ถึง 0.90");

            if (PointsPerQuestion <= 0)
                throw new ArgumentOutOfRangeException(nameof(PointsPerQuestion), "คะแนนต่อข้อต้องมากกว่า 0");

            IsBusy = true;
            IsError = false;
            BatchResults.Clear();
            BatchResultRows.Clear();
            ReviewIssues.Clear();
            SelectedReviewIssue = null;
            _overridesByFile.Clear();
            SelectedBatchRow = null;
            SelectedBatchItem = null;
            NotifySelectedSheetWarningsChanged();

            AnswerSheetLayout layout = _gradingService.LoadLayout(LayoutJsonPath);
            _lastLayout = layout;
            _lastQuestionCount = layout.QuestionCount;

            AnswerKey answerKey = _gradingService.ParseAnswerKey(
                subjectCode: SubjectCode,
                rawAnswers: AnswerKeyInput,
                expectedQuestionCount: layout.QuestionCount,
                pointsPerQuestion: PointsPerQuestion);
            _lastAnswerKey = answerKey;

            var omrOptions = new OmrOptions
            {
                MarkFillThreshold = MarkFillThreshold,
                AutoCorrectUpsideDown = true,
                InferMissingFourthCorner = true
            };
            _lastOmrOptions = omrOptions;

            var filesSnapshot = ScanFilePaths.ToList();
            var progress = new Progress<string>(msg => StatusMessage = msg);

            IReadOnlyList<SheetBatchItem> items = await Task.Run(() =>
                _gradingService.GradeBatch(layout, answerKey, filesSnapshot, omrOptions, progress));

            foreach (SheetBatchItem item in items)
            {
                BatchResults.Add(item);
                BatchResultRows.Add(new BatchResultRowViewModel(item));
            }

            SheetBatchItem? initialItem = BatchResults.FirstOrDefault(x =>
                x.GradedResult.BlankCount > 0 || x.GradedResult.MultiMarkCount > 0)
                ?? BatchResults.FirstOrDefault();

            SelectedBatchItem = initialItem;

            int totalNeedsReview = BatchResults.Sum(x => x.GradedResult.BlankCount + x.GradedResult.MultiMarkCount);
            int autoRotatedCount = BatchResults.Count(x =>
                x.OmrResult.Warnings.Any(w => w.Contains("upside-down", StringComparison.OrdinalIgnoreCase)));

            string rotateNote = autoRotatedCount > 0 ? $" | หมุนภาพกลับหัวอัตโนมัติ {autoRotatedCount} แผ่น" : string.Empty;
            StatusMessage =
                $"ตรวจเสร็จสมบูรณ์ {BatchResults.Count} แผ่น (เกณฑ์เข้ม {MarkFillThreshold.ToString("0.00", CultureInfo.InvariantCulture)}){rotateNote} | " +
                $"พบช่องว่าง/ฝนซ้ำรวม {totalNeedsReview} จุด (คลิกเลือกแถวเพื่อ Review / แก้ไข)";
        }
        catch (Exception ex)
        {
            IsError = true;
            StatusMessage = $"เกิดข้อผิดพลาดระหว่างตรวจแบบ Batch: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void LoadReviewIssuesForSelectedSheet()
    {
        ReviewIssues.Clear();
        SelectedReviewIssue = null;

        if (SelectedBatchItem is null)
            return;

        int choiceCount = _lastLayout?.ChoiceCount ?? 5;
        IEnumerable<string> choices = Enumerable.Range(0, choiceCount)
            .Select(i => ((char)('A' + i)).ToString());

        _overridesByFile.TryGetValue(SelectedBatchItem.FilePath, out Dictionary<int, string?>? existingOverrides);

        var problemQuestions = SelectedBatchItem.OmrResult.Questions.Values
            .Where(q => q.Classification is MarkClassification.Blank or MarkClassification.MultiMark)
            .OrderBy(q => q.Index)
            .ToList();

        IReadOnlyDictionary<int, BitmapSource> cropsByQuestion = _lastLayout is not null
            ? _gradingService.CreateQuestionRowCropsForSheet(
                SelectedBatchItem.FilePath,
                _lastLayout,
                problemQuestions.Select(q => q.Index),
                _lastOmrOptions)
            : new Dictionary<int, BitmapSource>();

        foreach (var q in problemQuestions)
        {
            string? correct = _lastAnswerKey?.CorrectAnswers.TryGetValue(q.Index, out string? ans) == true
                ? ans
                : null;

            string? savedOverride = existingOverrides is not null && existingOverrides.TryGetValue(q.Index, out string? ov)
                ? ov
                : null;

            cropsByQuestion.TryGetValue(q.Index, out BitmapSource? crop);

            ReviewIssues.Add(new ReviewIssueItem(
                questionNumber: q.Index,
                originalClassification: q.Classification,
                originalStudentAnswer: q.SelectedValue,
                markedChoices: q.MarkedValues,
                correctAnswer: correct,
                availableChoices: choices,
                initialOverrideChoice: savedOverride,
                cropImage: crop));
        }

        SelectedReviewIssue = ReviewIssues.FirstOrDefault();
    }

    private void ClearSelectedOverride()
    {
        if (SelectedReviewIssue is null)
            return;

        int questionNumber = SelectedReviewIssue.QuestionNumber;
        SelectedReviewIssue.OverrideChoice = null;

        if (SelectedBatchItem is not null &&
            _overridesByFile.TryGetValue(SelectedBatchItem.FilePath, out Dictionary<int, string?>? fileOverrides))
        {
            fileOverrides.Remove(questionNumber);
        }

        IsError = false;
        StatusMessage = $"ล้างค่า Override ของข้อ {questionNumber} แล้ว (กด 'บันทึกการแก้ไขและคำนวณคะแนนใหม่' เพื่ออัปเดตคะแนน)";
        CommandManager.InvalidateRequerySuggested();
    }

    private void ClearAllOverridesForSheet()
    {
        if (SelectedBatchItem is null)
            return;

        foreach (ReviewIssueItem issue in ReviewIssues)
        {
            issue.OverrideChoice = null;
        }

        _overridesByFile.Remove(SelectedBatchItem.FilePath);

        IsError = false;
        StatusMessage = $"ล้างค่า Override ทั้งหมดของแผ่น '{SelectedBatchItem.FileName}' แล้ว (กด 'บันทึกการแก้ไขและคำนวณคะแนนใหม่' เพื่ออัปเดตคะแนน)";
        CommandManager.InvalidateRequerySuggested();
    }

    private void ApplyReviewForSelectedSheet()
    {
        try
        {
            if (SelectedBatchItem is null || _lastAnswerKey is null)
                return;

            var fileOverrides = new Dictionary<int, string?>();
            foreach (var issue in ReviewIssues)
            {
                if (!string.IsNullOrWhiteSpace(issue.OverrideChoice))
                {
                    fileOverrides[issue.QuestionNumber] = issue.OverrideChoice.Trim().ToUpperInvariant();
                }
            }

            if (fileOverrides.Count > 0)
            {
                _overridesByFile[SelectedBatchItem.FilePath] = fileOverrides;
            }
            else
            {
                _overridesByFile.Remove(SelectedBatchItem.FilePath);
            }

            GradedSheetResult updatedGraded = _gradingService.RecalculateWithOverrides(
                item: SelectedBatchItem,
                answerKey: _lastAnswerKey,
                manualOverrides: fileOverrides);

            var updatedItem = SelectedBatchItem with { GradedResult = updatedGraded };
            int index = BatchResults.IndexOf(SelectedBatchItem);
            if (index >= 0)
            {
                BatchResults[index] = updatedItem;
                SelectedBatchItem = updatedItem;

                if (index < BatchResultRows.Count)
                {
                    BatchResultRows[index].Item = updatedItem;
                    BatchResultRows[index].IsReviewed = fileOverrides.Count > 0;
                    BatchResultRows[index].ReviewStatusText = fileOverrides.Count > 0
                        ? $"แก้แล้ว ({fileOverrides.Count} ข้อ)"
                        : "ผลเดิม";
                }
            }

            NotifySelectedSheetWarningsChanged();
            IsError = false;
            StatusMessage =
                $"อัปเดตคะแนนแผ่น '{updatedItem.FileName}' แล้ว: {updatedGraded.Score}/{updatedGraded.MaxScore} คะแนน " +
                $"(ถูก {updatedGraded.CorrectCount}, ผิด {updatedGraded.WrongCount}, ว่าง {updatedGraded.BlankCount}, ซ้ำ {updatedGraded.MultiMarkCount})";
        }
        catch (Exception ex)
        {
            IsError = true;
            StatusMessage = $"ไม่สามารถบันทึกการแก้ไข Review ได้: {ex.Message}";
        }
    }

    private void ExportExcel()
    {
        try
        {
            var dialog = new SaveFileDialog
            {
                Title = "บันทึกผลคะแนนเป็นไฟล์ Excel (.xlsx)",
                Filter = "Excel Workbook (*.xlsx)|*.xlsx",
                FileName = $"ExamResults_{SubjectCode}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx"
            };

            if (dialog.ShowDialog() == true)
            {
                _gradingService.ExportToExcel(dialog.FileName, _lastQuestionCount, BatchResults);
                IsError = false;
                StatusMessage = $"ส่งออกไฟล์ Excel สำเร็จ: {dialog.FileName}";
            }
        }
        catch (Exception ex)
        {
            IsError = true;
            StatusMessage = $"ส่งออก Excel ไม่สำเร็จ: {ex.Message}";
        }
    }

    private void NotifySelectedSheetWarningsChanged()
    {
        OnPropertyChanged(nameof(SelectedSheetWarnings));
        OnPropertyChanged(nameof(HasSelectedSheetWarnings));
        OnPropertyChanged(nameof(SelectedSheetWarningsText));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}

public sealed class BatchResultRowViewModel : INotifyPropertyChanged
{
    private SheetBatchItem _item;
    private string _reviewStatusText = "ผลเดิม";
    private bool _isReviewed;

    public BatchResultRowViewModel(SheetBatchItem item)
    {
        _item = item;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public SheetBatchItem Item
    {
        get => _item;
        set
        {
            _item = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(FileName));
            OnPropertyChanged(nameof(GradedResult));
        }
    }

    public string FileName => _item.FileName;
    public GradedSheetResult GradedResult => _item.GradedResult;

    public string ReviewStatusText
    {
        get => _reviewStatusText;
        set
        {
            if (_reviewStatusText != value)
            {
                _reviewStatusText = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsReviewed
    {
        get => _isReviewed;
        set
        {
            if (_isReviewed != value)
            {
                _isReviewed = value;
                OnPropertyChanged();
            }
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
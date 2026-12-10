using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Microsoft.Win32;
using WpfAnswerSheet.App.Services;
using WpfAnswerSheet.Core;

namespace WpfAnswerSheet.App.ViewModels;

public sealed class SheetDesignerViewModel : INotifyPropertyChanged
{
    private readonly AnswerSheetExportService _exportService;

    private string _title = "EXAMINATION ANSWER SHEET (2B PENCIL)";
    private int _studentIdDigits = 13;
    private int _subjectDigits = 6;
    private int _questionCount = 30;
    private int _choiceCount = 5;
    private string _prefilledStudentId = string.Empty;
    private string _prefilledSubjectCode = string.Empty;
    private string _outputPdfPath;
    private string _outputLayoutJsonPath;
    private string _statusMessage = "พร้อมสร้างกระดาษคำตอบ (ค่าเริ่มต้น: รหัส 13 หลัก, รหัสวิชา 6 หลัก, 30 ข้อ, ตัวเลือก A–E)";
    private bool _isError;

    public SheetDesignerViewModel()
        : this(new AnswerSheetExportService())
    {
    }

    public SheetDesignerViewModel(AnswerSheetExportService exportService)
    {
        _exportService = exportService ?? throw new ArgumentNullException(nameof(exportService));

        string defaultDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "WpfAnswerSheet",
            "Templates");

        _outputPdfPath = Path.Combine(defaultDir, "AnswerSheet_30Q.pdf");
        _outputLayoutJsonPath = Path.Combine(defaultDir, "AnswerSheet_30Q.layout.json");

        BrowsePdfCommand = new RelayCommand(_ => BrowsePdfPath());
        BrowseJsonCommand = new RelayCommand(_ => BrowseJsonPath());
        GenerateCommand = new RelayCommand(_ => GenerateSheet());
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<int> ChoiceCountOptions { get; } = [2, 3, 4, 5, 6];

    public string Title
    {
        get => _title;
        set => SetField(ref _title, value);
    }

    public int StudentIdDigits
    {
        get => _studentIdDigits;
        set => SetField(ref _studentIdDigits, value);
    }

    public int SubjectDigits
    {
        get => _subjectDigits;
        set => SetField(ref _subjectDigits, value);
    }

    public int QuestionCount
    {
        get => _questionCount;
        set => SetField(ref _questionCount, value);
    }

    public int ChoiceCount
    {
        get => _choiceCount;
        set => SetField(ref _choiceCount, value);
    }

    public string PrefilledStudentId
    {
        get => _prefilledStudentId;
        set => SetField(ref _prefilledStudentId, value);
    }

    public string PrefilledSubjectCode
    {
        get => _prefilledSubjectCode;
        set => SetField(ref _prefilledSubjectCode, value);
    }

    public string OutputPdfPath
    {
        get => _outputPdfPath;
        set => SetField(ref _outputPdfPath, value);
    }

    public string OutputLayoutJsonPath
    {
        get => _outputLayoutJsonPath;
        set => SetField(ref _outputLayoutJsonPath, value);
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

    public ICommand BrowsePdfCommand { get; }
    public ICommand BrowseJsonCommand { get; }
    public ICommand GenerateCommand { get; }

    private void BrowsePdfPath()
    {
        var dialog = new SaveFileDialog
        {
            Title = "เลือกตำแหน่งบันทึกไฟล์ PDF กระดาษคำตอบ",
            Filter = "PDF Files (*.pdf)|*.pdf",
            FileName = Path.GetFileName(OutputPdfPath)
        };

        if (dialog.ShowDialog() == true)
        {
            OutputPdfPath = dialog.FileName;
            if (string.IsNullOrWhiteSpace(OutputLayoutJsonPath))
            {
                OutputLayoutJsonPath = Path.ChangeExtension(dialog.FileName, ".layout.json");
            }
        }
    }

    private void BrowseJsonPath()
    {
        var dialog = new SaveFileDialog
        {
            Title = "เลือกตำแหน่งบันทึกไฟล์ Layout JSON",
            Filter = "JSON Files (*.json)|*.json",
            FileName = Path.GetFileName(OutputLayoutJsonPath)
        };

        if (dialog.ShowDialog() == true)
        {
            OutputLayoutJsonPath = dialog.FileName;
        }
    }

    private void GenerateSheet()
    {
        try
        {
            var spec = new AnswerSheetSpec
            {
                Title = string.IsNullOrWhiteSpace(Title) ? "EXAMINATION ANSWER SHEET (2B PENCIL)" : Title.Trim(),
                StudentIdDigits = StudentIdDigits,
                SubjectDigits = SubjectDigits,
                QuestionCount = QuestionCount,
                ChoiceCount = ChoiceCount,
                PrefilledStudentId = string.IsNullOrWhiteSpace(PrefilledStudentId) ? null : PrefilledStudentId.Trim(),
                PrefilledSubjectCode = string.IsNullOrWhiteSpace(PrefilledSubjectCode) ? null : PrefilledSubjectCode.Trim()
            };

            GeneratedSheetArtifacts artifacts = _exportService.CreateSheetAndLayout(
                spec: spec,
                outputPdfPath: OutputPdfPath,
                outputLayoutJsonPath: OutputLayoutJsonPath);

            IsError = false;
            StatusMessage =
                $"สร้างสำเร็จแล้ว | จุดอ้างอิงมุม: {artifacts.CornerMarkCount} | วงกลมทั้งหมด: {artifacts.BubbleCount} จุด\n" +
                $"PDF: {artifacts.PdfPath}\n" +
                $"JSON: {artifacts.LayoutJsonPath}";
        }
        catch (Exception ex)
        {
            IsError = true;
            StatusMessage = $"ไม่สามารถสร้างไฟล์ได้: {ex.Message}";
        }
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
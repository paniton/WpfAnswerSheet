using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media.Imaging;
using WpfAnswerSheet.Core;

namespace WpfAnswerSheet.App.ViewModels;

public sealed class ReviewIssueItem : INotifyPropertyChanged
{
    private string? _overrideChoice;
    private BitmapSource? _cropImage;

    public ReviewIssueItem(
        int questionNumber,
        MarkClassification originalClassification,
        string? originalStudentAnswer,
        IReadOnlyList<string> markedChoices,
        string? correctAnswer,
        IEnumerable<string> availableChoices,
        string? initialOverrideChoice = null,
        BitmapSource? cropImage = null)
    {
        QuestionNumber = questionNumber;
        OriginalClassification = originalClassification;
        OriginalStudentAnswer = originalStudentAnswer;
        MarkedChoices = markedChoices;
        CorrectAnswer = correctAnswer;
        AvailableChoices = new ObservableCollection<string>(availableChoices);
        _overrideChoice = initialOverrideChoice;
        _cropImage = cropImage;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public int QuestionNumber { get; }
    public MarkClassification OriginalClassification { get; }
    public string? OriginalStudentAnswer { get; }
    public IReadOnlyList<string> MarkedChoices { get; }
    public string? CorrectAnswer { get; }
    public ObservableCollection<string> AvailableChoices { get; }

    public BitmapSource? CropImage
    {
        get => _cropImage;
        set => SetField(ref _cropImage, value);
    }

    public string OriginalStatusText => OriginalClassification switch
    {
        MarkClassification.Blank => "ว่าง (BLANK)",
        MarkClassification.MultiMark => $"ฝนซ้ำ ({string.Join(", ", MarkedChoices)})",
        _ => OriginalStudentAnswer ?? "-"
    };

    public string? OverrideChoice
    {
        get => _overrideChoice;
        set
        {
            if (SetField(ref _overrideChoice, value))
            {
                OnPropertyChanged(nameof(EffectiveStatusText));
            }
        }
    }

    public string EffectiveStatusText
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(OverrideChoice))
            {
                string chosen = OverrideChoice.Trim().ToUpperInvariant();
                string verdict = CorrectAnswer is not null
                    ? (chosen == CorrectAnswer ? "ถูก" : "ผิด")
                    : "กำหนดเอง";
                return $"แก้เป็น {chosen} ({verdict})";
            }

            return $"คงเดิม ({OriginalStatusText})";
        }
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
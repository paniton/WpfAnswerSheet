namespace WpfAnswerSheet.Core;

public sealed record AnswerSheetSpec
{
    public const int MinQuestions = 1;
    public const int MaxQuestions = 100;

    public string Title { get; init; } = "EXAMINATION ANSWER SHEET (2B PENCIL)";
    public int StudentIdDigits { get; init; } = 13;
    public int SubjectDigits { get; init; } = 6;
    public int QuestionCount { get; init; } = 30;
    public int ChoiceCount { get; init; } = 5;

    // ค่าเริ่มต้น (Optional) สำหรับพิมพ์ลงบนหัวกระดาษล่วงหน้า (Pre-filled) หรือเว้นว่างให้นักเรียนฝนเอง
    public string? PrefilledStudentId { get; init; }
    public string? PrefilledSubjectCode { get; init; }

    public IReadOnlyList<string> ChoiceLabels =>
        Enumerable.Range(0, ChoiceCount)
            .Select(i => ((char)('A' + i)).ToString())
            .ToArray();

    public void Validate()
    {
        if (StudentIdDigits is < 1 or > 20)
            throw new ArgumentOutOfRangeException(nameof(StudentIdDigits), "Student ID digits must be between 1 and 20.");

        if (SubjectDigits is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(SubjectDigits), "Subject digits must be between 1 and 12.");

        if (QuestionCount is < MinQuestions or > MaxQuestions)
            throw new ArgumentOutOfRangeException(nameof(QuestionCount), $"Question count must be between {MinQuestions} and {MaxQuestions}.");

        if (ChoiceCount is < 2 or > 10)
            throw new ArgumentOutOfRangeException(nameof(ChoiceCount), "Choice count must be between 2 and 10.");

        if (!string.IsNullOrEmpty(PrefilledStudentId) &&
            (PrefilledStudentId.Length != StudentIdDigits || !PrefilledStudentId.All(char.IsDigit)))
        {
            throw new ArgumentException($"PrefilledStudentId must be exactly {StudentIdDigits} numeric digits.", nameof(PrefilledStudentId));
        }

        if (!string.IsNullOrEmpty(PrefilledSubjectCode) &&
            (PrefilledSubjectCode.Length != SubjectDigits || !PrefilledSubjectCode.All(char.IsDigit)))
        {
            throw new ArgumentException($"PrefilledSubjectCode must be exactly {SubjectDigits} numeric digits.", nameof(PrefilledSubjectCode));
        }
    }
}
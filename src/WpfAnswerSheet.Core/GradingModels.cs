namespace WpfAnswerSheet.Core;

public enum MarkClassification
{
    SingleMark,
    Blank,
    MultiMark
}

public sealed record AnswerKey(
    string SubjectCode,
    IReadOnlyDictionary<int, string> CorrectAnswers,
    double PointsPerQuestion = 1.0);

public sealed record GradedQuestionResult(
    int QuestionNumber,
    MarkClassification Classification,
    string? StudentAnswer,
    IReadOnlyList<string> MarkedChoices,
    string? CorrectAnswer,
    bool IsCorrect,
    double PointsEarned);

public sealed record GradedSheetResult(
    string SourceFileName,
    string? StudentId,
    string? SubjectCode,
    double Score,
    double MaxScore,
    int CorrectCount,
    int WrongCount,
    int BlankCount,
    int MultiMarkCount,
    IReadOnlyList<GradedQuestionResult> QuestionResults,
    IReadOnlyList<string> Warnings);
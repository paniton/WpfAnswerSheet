namespace WpfAnswerSheet.Core;

public sealed record QuestionEvaluationInput(
    int QuestionNumber,
    MarkClassification Classification,
    string? SelectedValue,
    IReadOnlyList<string> MarkedValues);

public sealed class ExamGrader
{
    public GradedSheetResult Grade(
        string sourceFileName,
        string? studentId,
        string? subjectCode,
        IEnumerable<QuestionEvaluationInput> questions,
        IReadOnlyList<string> initialWarnings,
        AnswerKey answerKey,
        IReadOnlyDictionary<int, string?>? manualOverrides = null)
    {
        ArgumentNullException.ThrowIfNull(questions);
        ArgumentNullException.ThrowIfNull(initialWarnings);
        ArgumentNullException.ThrowIfNull(answerKey);

        var warnings = new List<string>(initialWarnings);
        var questionResults = new List<GradedQuestionResult>();

        int correctCount = 0;
        int wrongCount = 0;
        int blankCount = 0;
        int multiMarkCount = 0;
        double score = 0.0;

        foreach (var field in questions.OrderBy(q => q.QuestionNumber))
        {
            int qNum = field.QuestionNumber;
            MarkClassification classification = field.Classification;
            string? studentAnswer = field.SelectedValue;

            if (manualOverrides is not null && manualOverrides.TryGetValue(qNum, out string? overrideChoice))
            {
                if (string.IsNullOrWhiteSpace(overrideChoice))
                {
                    classification = MarkClassification.Blank;
                    studentAnswer = null;
                }
                else
                {
                    classification = MarkClassification.SingleMark;
                    studentAnswer = overrideChoice.Trim().ToUpperInvariant();
                }
            }

            switch (classification)
            {
                case MarkClassification.Blank:
                    blankCount++;
                    break;
                case MarkClassification.MultiMark:
                    multiMarkCount++;
                    break;
            }

            answerKey.CorrectAnswers.TryGetValue(qNum, out string? correctAnswer);
            string? normalizedCorrect = string.IsNullOrWhiteSpace(correctAnswer)
                ? null
                : correctAnswer.Trim().ToUpperInvariant();

            bool isCorrect = classification == MarkClassification.SingleMark &&
                             !string.IsNullOrWhiteSpace(studentAnswer) &&
                             normalizedCorrect is not null &&
                             string.Equals(studentAnswer, normalizedCorrect, StringComparison.OrdinalIgnoreCase);

            double pointsEarned = isCorrect ? answerKey.PointsPerQuestion : 0.0;
            score += pointsEarned;

            if (isCorrect)
            {
                correctCount++;
            }
            else if (classification == MarkClassification.SingleMark)
            {
                wrongCount++;
            }

            questionResults.Add(new GradedQuestionResult(
                QuestionNumber: qNum,
                Classification: classification,
                StudentAnswer: studentAnswer,
                MarkedChoices: field.MarkedValues,
                CorrectAnswer: normalizedCorrect,
                IsCorrect: isCorrect,
                PointsEarned: pointsEarned));
        }

        double maxScore = answerKey.CorrectAnswers.Count * answerKey.PointsPerQuestion;

        return new GradedSheetResult(
            SourceFileName: sourceFileName,
            StudentId: studentId,
            SubjectCode: !string.IsNullOrWhiteSpace(subjectCode)
                ? subjectCode
                : answerKey.SubjectCode,
            Score: score,
            MaxScore: maxScore,
            CorrectCount: correctCount,
            WrongCount: wrongCount,
            BlankCount: blankCount,
            MultiMarkCount: multiMarkCount,
            QuestionResults: questionResults,
            Warnings: warnings);
    }
}
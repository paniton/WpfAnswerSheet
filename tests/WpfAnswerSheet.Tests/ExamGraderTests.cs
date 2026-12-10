using WpfAnswerSheet.Core;
using Xunit;

namespace WpfAnswerSheet.Tests;

public sealed class ExamGraderTests
{
    private readonly ExamGrader _grader = new();

    [Fact]
    public void Grade_WithoutOverrides_CalculatesCountsAndWeightedScoreAccurately()
    {
        var answerKey = new AnswerKey(
            SubjectCode: "CS101",
            CorrectAnswers: new Dictionary<int, string>
            {
                [1] = "A",
                [2] = "B",
                [3] = "C",
                [4] = "D"
            },
            PointsPerQuestion: 2.5);

        var questions = new List<QuestionEvaluationInput>
        {
            new(1, MarkClassification.SingleMark, "A", ["A"]),           // ถูก (+2.5)
            new(2, MarkClassification.SingleMark, "E", ["E"]),           // ผิด (0)
            new(3, MarkClassification.Blank, null, []),                  // ว่าง (0)
            new(4, MarkClassification.MultiMark, null, ["C", "D"])       // ฝนซ้ำ (0)
        };

        GradedSheetResult result = _grader.Grade(
            sourceFileName: "sheet_001.png",
            studentId: "6501012345678",
            subjectCode: "CS101",
            questions: questions,
            initialWarnings: ["Sample warning"],
            answerKey: answerKey);

        Assert.Equal("sheet_001.png", result.SourceFileName);
        Assert.Equal("6501012345678", result.StudentId);
        Assert.Equal("CS101", result.SubjectCode);
        Assert.Equal(2.5, result.Score);
        Assert.Equal(10.0, result.MaxScore);
        Assert.Equal(1, result.CorrectCount);
        Assert.Equal(1, result.WrongCount);
        Assert.Equal(1, result.BlankCount);
        Assert.Equal(1, result.MultiMarkCount);
        Assert.Single(result.Warnings);
    }

    [Fact]
    public void Grade_WithManualOverrides_ReclassifiesBlankAndMultiMarkAndRecalculatesScore()
    {
        var answerKey = new AnswerKey(
            SubjectCode: "CS101",
            CorrectAnswers: new Dictionary<int, string>
            {
                [1] = "A",
                [2] = "B",
                [3] = "C",
                [4] = "D"
            },
            PointsPerQuestion: 1.0);

        var questions = new List<QuestionEvaluationInput>
        {
            new(1, MarkClassification.SingleMark, "A", ["A"]),
            new(2, MarkClassification.Blank, null, []),
            new(3, MarkClassification.MultiMark, null, ["B", "C"]),
            new(4, MarkClassification.MultiMark, null, ["A", "D"])
        };

        var manualOverrides = new Dictionary<int, string?>
        {
            [2] = "b",     // แก้ Blank เป็นคำตอบที่ถูก (ทดสอบ case-insensitive)
            [3] = "C",     // แก้ MultiMark เป็นคำตอบที่ถูก
            [4] = "A"      // แก้ MultiMark เป็นคำตอบที่ผิด
        };

        GradedSheetResult result = _grader.Grade(
            sourceFileName: "sheet_002.png",
            studentId: "6501012345679",
            subjectCode: null,
            questions: questions,
            initialWarnings: [],
            answerKey: answerKey,
            manualOverrides: manualOverrides);

        Assert.Equal("CS101", result.SubjectCode); // Fallback จาก AnswerKey
        Assert.Equal(3.0, result.Score);
        Assert.Equal(4.0, result.MaxScore);
        Assert.Equal(3, result.CorrectCount);
        Assert.Equal(1, result.WrongCount);
        Assert.Equal(0, result.BlankCount);
        Assert.Equal(0, result.MultiMarkCount);

        GradedQuestionResult q2 = result.QuestionResults.Single(q => q.QuestionNumber == 2);
        Assert.Equal(MarkClassification.SingleMark, q2.Classification);
        Assert.Equal("B", q2.StudentAnswer);
        Assert.True(q2.IsCorrect);

        GradedQuestionResult q4 = result.QuestionResults.Single(q => q.QuestionNumber == 4);
        Assert.Equal(MarkClassification.SingleMark, q4.Classification);
        Assert.Equal("A", q4.StudentAnswer);
        Assert.False(q4.IsCorrect);
    }

    [Fact]
    public void Grade_WithNullOrWhitespaceOverride_SetsClassificationToBlankAndAwardsZeroPoints()
    {
        var answerKey = new AnswerKey(
            SubjectCode: "CS101",
            CorrectAnswers: new Dictionary<int, string>
            {
                [1] = "A",
                [2] = "B"
            },
            PointsPerQuestion: 1.0);

        var questions = new List<QuestionEvaluationInput>
        {
            new(1, MarkClassification.SingleMark, "A", ["A"]),
            new(2, MarkClassification.MultiMark, null, ["B", "C"])
        };

        var manualOverrides = new Dictionary<int, string?>
        {
            [1] = "   ",   // ล้างคำตอบเดิมให้กลายเป็น Blank
            [2] = null     // ยืนยันให้เป็น Blank
        };

        GradedSheetResult result = _grader.Grade(
            sourceFileName: "sheet_003.png",
            studentId: "6501012345680",
            subjectCode: "CS101",
            questions: questions,
            initialWarnings: [],
            answerKey: answerKey,
            manualOverrides: manualOverrides);

        Assert.Equal(0.0, result.Score);
        Assert.Equal(0, result.CorrectCount);
        Assert.Equal(0, result.WrongCount);
        Assert.Equal(2, result.BlankCount);
        Assert.Equal(0, result.MultiMarkCount);
    }
}
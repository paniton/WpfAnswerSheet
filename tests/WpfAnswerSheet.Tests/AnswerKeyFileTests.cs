using WpfAnswerSheet.App.Services;
using Xunit;

namespace WpfAnswerSheet.Tests;

public sealed class AnswerKeyFileTests
{
    [Fact]
    public void ExportAndImport_JsonAnswerKey_RoundTripsSubjectPointsAndAnswers()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "WpfAnswerSheet_Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        string jsonPath = Path.Combine(tempDir, "key.json");

        try
        {
            var service = new BatchGradingService();
            service.ExportAnswerKeyToFile(
                filePath: jsonPath,
                subjectCode: "MATH201",
                pointsPerQuestion: 2.0,
                rawAnswers: "1:A, 2:B, 3:C, 4:D",
                expectedQuestionCount: 4);

            Assert.True(File.Exists(jsonPath));

            AnswerKeyDocumentDto imported = service.ImportAnswerKeyFromFile(jsonPath);
            Assert.Equal("MATH201", imported.SubjectCode);
            Assert.Equal(2.0, imported.PointsPerQuestion, precision: 5);
            Assert.Equal(4, imported.Answers.Count);
            Assert.Equal("A", imported.Answers[1]);
            Assert.Equal("D", imported.Answers[4]);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void Import_CsvAnswerKey_WithHeader_ParsesQuestionsAndAnswers()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "WpfAnswerSheet_Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        string csvPath = Path.Combine(tempDir, "key.csv");

        try
        {
            File.WriteAllText(
                csvPath,
                "Question,Answer\n1,b\n2,d\n3,a\n");

            var service = new BatchGradingService();
            AnswerKeyDocumentDto imported = service.ImportAnswerKeyFromFile(csvPath);

            Assert.Equal(3, imported.Answers.Count);
            Assert.Equal("B", imported.Answers[1]);
            Assert.Equal("D", imported.Answers[2]);
            Assert.Equal("A", imported.Answers[3]);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
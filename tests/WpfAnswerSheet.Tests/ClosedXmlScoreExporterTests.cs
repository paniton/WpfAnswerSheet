using ClosedXML.Excel;
using WpfAnswerSheet.Core;
using WpfAnswerSheet.ExcelExport;
using Xunit;

namespace WpfAnswerSheet.Tests;

public sealed class ClosedXmlScoreExporterTests
{
    [Fact]
    public void Export_CreatesSummaryAndItemResponsesSheets_WithExpectedValuesAndStyling()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "WpfAnswerSheet_Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        string xlsxPath = Path.Combine(tempDir, "exam_results.xlsx");

        try
        {
            var q1 = new GradedQuestionResult(1, MarkClassification.SingleMark, "A", ["A"], "A", true, 1.5);
            var q2 = new GradedQuestionResult(2, MarkClassification.SingleMark, "C", ["C"], "B", false, 0.0);
            var q3 = new GradedQuestionResult(3, MarkClassification.Blank, null, [], "D", false, 0.0);
            var q4 = new GradedQuestionResult(4, MarkClassification.MultiMark, null, ["A", "E"], "E", false, 0.0);

            var sheet = new GradedSheetResult(
                SourceFileName: "scan_001.png",
                StudentId: "1234567890123",
                SubjectCode: "CS101",
                Score: 1.5,
                MaxScore: 6.0,
                CorrectCount: 1,
                WrongCount: 1,
                BlankCount: 1,
                MultiMarkCount: 1,
                QuestionResults: [q1, q2, q3, q4],
                Warnings: ["Detected upside-down ADF scan; automatically rotated sheet 180 degrees."]);

            var exporter = new ClosedXmlScoreExporter();
            exporter.Export([sheet], questionCount: 4, outputXlsxPath: xlsxPath);

            Assert.True(File.Exists(xlsxPath));

            using var wb = new XLWorkbook(xlsxPath);
            Assert.True(wb.Worksheets.Contains("Summary"));
            Assert.True(wb.Worksheets.Contains("ItemResponses"));

            var summaryWs = wb.Worksheet("Summary");
            Assert.Equal("Student ID", summaryWs.Cell(1, 1).GetString());
            Assert.Equal("1234567890123", summaryWs.Cell(2, 1).GetString());
            Assert.Equal("CS101", summaryWs.Cell(2, 2).GetString());
            Assert.Equal(1.5, summaryWs.Cell(2, 3).GetDouble(), precision: 5);
            Assert.Equal(6.0, summaryWs.Cell(2, 4).GetDouble(), precision: 5);
            Assert.Equal(1, summaryWs.Cell(2, 5).GetValue<int>());
            Assert.Equal(1, summaryWs.Cell(2, 6).GetValue<int>());
            Assert.Equal(1, summaryWs.Cell(2, 7).GetValue<int>());
            Assert.Equal(1, summaryWs.Cell(2, 8).GetValue<int>());
            Assert.Equal("scan_001.png", summaryWs.Cell(2, 9).GetString());
            Assert.Contains("180 degrees", summaryWs.Cell(2, 10).GetString());

            var itemsWs = wb.Worksheet("ItemResponses");
            Assert.Equal("Q1", itemsWs.Cell(1, 4).GetString());
            Assert.Equal("Q4", itemsWs.Cell(1, 7).GetString());

            // Q1: ถูก
            Assert.Equal("A", itemsWs.Cell(2, 4).GetString());
            Assert.NotEqual(XLColor.Red, itemsWs.Cell(2, 4).Style.Font.FontColor);

            // Q2: ผิด -> ตัวอักษรสีแดง
            Assert.Equal("C", itemsWs.Cell(2, 5).GetString());
            Assert.Equal(XLColor.Red, itemsWs.Cell(2, 5).Style.Font.FontColor);

            // Q3: ว่าง -> [BLANK] และพื้นหลังสีเหลืองอ่อน
            Assert.Equal("[BLANK]", itemsWs.Cell(2, 6).GetString());
            Assert.Equal(XLColor.LightYellow, itemsWs.Cell(2, 6).Style.Fill.BackgroundColor);

            // Q4: ฝนซ้ำ -> [MULTI:A/E] และพื้นหลังสีเหลืองอ่อน
            Assert.Equal("[MULTI:A/E]", itemsWs.Cell(2, 7).GetString());
            Assert.Equal(XLColor.LightYellow, itemsWs.Cell(2, 7).Style.Fill.BackgroundColor);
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
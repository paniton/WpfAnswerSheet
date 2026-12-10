using ClosedXML.Excel;
using WpfAnswerSheet.Core;

namespace WpfAnswerSheet.ExcelExport;

public sealed class ClosedXmlScoreExporter
{
    public void Export(
        IEnumerable<GradedSheetResult> gradedSheets,
        int questionCount,
        string outputXlsxPath)
    {
        ArgumentNullException.ThrowIfNull(gradedSheets);
        if (string.IsNullOrWhiteSpace(outputXlsxPath))
            throw new ArgumentException("Output path is required.", nameof(outputXlsxPath));

        var sheetsList = gradedSheets.ToList();
        string? dir = Path.GetDirectoryName(Path.GetFullPath(outputXlsxPath));
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        using var workbook = new XLWorkbook();

        BuildSummarySheet(workbook, sheetsList);
        BuildItemResponsesSheet(workbook, sheetsList, questionCount);

        workbook.SaveAs(outputXlsxPath);
    }

    private static void BuildSummarySheet(XLWorkbook workbook, IReadOnlyList<GradedSheetResult> sheets)
    {
        var ws = workbook.Worksheets.Add("Summary");

        string[] headers =
        [
            "Student ID",
            "Subject Code",
            "Score",
            "Max Score",
            "Correct",
            "Wrong",
            "Blank",
            "Multi-Mark",
            "Source File",
            "Warnings"
        ];

        for (int c = 0; c < headers.Length; c++)
        {
            var cell = ws.Cell(1, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.LightGray;
        }

        for (int i = 0; i < sheets.Count; i++)
        {
            int row = i + 2;
            var s = sheets[i];

            ws.Cell(row, 1).Value = s.StudentId ?? string.Empty;
            ws.Cell(row, 2).Value = s.SubjectCode ?? string.Empty;
            ws.Cell(row, 3).Value = s.Score;
            ws.Cell(row, 4).Value = s.MaxScore;
            ws.Cell(row, 5).Value = s.CorrectCount;
            ws.Cell(row, 6).Value = s.WrongCount;
            ws.Cell(row, 7).Value = s.BlankCount;
            ws.Cell(row, 8).Value = s.MultiMarkCount;
            ws.Cell(row, 9).Value = s.SourceFileName;
            ws.Cell(row, 10).Value = string.Join(" | ", s.Warnings);
        }

        ws.Columns().AdjustToContents();
    }

    private static void BuildItemResponsesSheet(
        XLWorkbook workbook,
        IReadOnlyList<GradedSheetResult> sheets,
        int questionCount)
    {
        var ws = workbook.Worksheets.Add("ItemResponses");

        ws.Cell(1, 1).Value = "Student ID";
        ws.Cell(1, 2).Value = "Subject Code";
        ws.Cell(1, 3).Value = "Score";

        for (int q = 1; q <= questionCount; q++)
        {
            ws.Cell(1, 3 + q).Value = $"Q{q}";
        }

        ws.Range(1, 1, 1, 3 + questionCount).Style.Font.Bold = true;
        ws.Range(1, 1, 1, 3 + questionCount).Style.Fill.BackgroundColor = XLColor.LightGray;

        for (int i = 0; i < sheets.Count; i++)
        {
            int row = i + 2;
            var s = sheets[i];

            ws.Cell(row, 1).Value = s.StudentId ?? string.Empty;
            ws.Cell(row, 2).Value = s.SubjectCode ?? string.Empty;
            ws.Cell(row, 3).Value = s.Score;

            var byQuestion = s.QuestionResults.ToDictionary(r => r.QuestionNumber);

            for (int q = 1; q <= questionCount; q++)
            {
                var cell = ws.Cell(row, 3 + q);
                if (!byQuestion.TryGetValue(q, out var qr))
                {
                    cell.Value = "-";
                    continue;
                }

                string display = qr.Classification switch
                {
                    MarkClassification.SingleMark => qr.StudentAnswer ?? "?",
                    MarkClassification.Blank => "[BLANK]",
                    MarkClassification.MultiMark => $"[MULTI:{string.Join("/", qr.MarkedChoices)}]",
                    _ => "?"
                };

                cell.Value = display;

                if (qr.Classification != MarkClassification.SingleMark)
                {
                    cell.Style.Fill.BackgroundColor = XLColor.LightYellow;
                }
                else if (!qr.IsCorrect)
                {
                    cell.Style.Font.FontColor = XLColor.Red;
                }
            }
        }

        ws.Columns().AdjustToContents();
    }
}
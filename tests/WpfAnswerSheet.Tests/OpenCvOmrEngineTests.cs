using OpenCvSharp;
using WpfAnswerSheet.Core;
using WpfAnswerSheet.OmrEngine;
using WpfAnswerSheet.PdfGen;
using Xunit;

namespace WpfAnswerSheet.Tests;

public sealed class OpenCvOmrEngineTests
{
    [Fact]
    public void ProcessMat_SkewedMarkedSheet_AlignsAndReadsStudentIdAndAnswers()
    {
        var spec = new AnswerSheetSpec
        {
            QuestionCount = 10,
            ChoiceCount = 5
        };

        string tempPdf = Path.Combine(Path.GetTempPath(), $"omr_test_{Guid.NewGuid():N}.pdf");
        AnswerSheetLayout layout = new SkiaAnswerSheetGenerator().Generate(spec, tempPdf);

        try
        {
            using Mat synthetic = RenderSyntheticMarkedSheet(
                layout,
                studentId: "6501012345678",
                subjectCode: "123456",
                answers: new Dictionary<int, string>
                {
                    [1] = "A",
                    [2] = "C",
                    [3] = "E",
                    [6] = "B",
                    [10] = "D"
                },
                multiMarkQuestions: [4]);

            using Mat skewed = ApplyPerspectiveSkew(synthetic);

            var engine = new OpenCvOmrEngine();
            OmrSheetResult result = engine.ProcessMat(skewed, layout);

            Assert.True(result.CornerAlignmentSucceeded);
            Assert.Equal(4, result.DetectedCornerCount);
            Assert.Equal("6501012345678", result.StudentId);
            Assert.Equal("123456", result.SubjectCode);

            Assert.Equal(MarkClassification.SingleMark, result.Questions[1].Classification);
            Assert.Equal("A", result.Questions[1].SelectedValue);

            Assert.Equal(MarkClassification.SingleMark, result.Questions[2].Classification);
            Assert.Equal("C", result.Questions[2].SelectedValue);

            Assert.Equal(MarkClassification.SingleMark, result.Questions[3].Classification);
            Assert.Equal("E", result.Questions[3].SelectedValue);

            Assert.Equal(MarkClassification.MultiMark, result.Questions[4].Classification);

            Assert.Equal(MarkClassification.Blank, result.Questions[5].Classification);
            Assert.Null(result.Questions[5].SelectedValue);

            Assert.Equal(MarkClassification.SingleMark, result.Questions[6].Classification);
            Assert.Equal("B", result.Questions[6].SelectedValue);

            Assert.Equal(MarkClassification.SingleMark, result.Questions[10].Classification);
            Assert.Equal("D", result.Questions[10].SelectedValue);
        }
        finally
        {
            if (File.Exists(tempPdf))
                File.Delete(tempPdf);
        }
    }

    [Fact]
    public void ProcessMat_BlankSkewedSheet_ClassifiesAllQuestionsAsBlank()
    {
        var spec = new AnswerSheetSpec
        {
            QuestionCount = 8,
            ChoiceCount = 5
        };

        string tempPdf = Path.Combine(Path.GetTempPath(), $"omr_blank_{Guid.NewGuid():N}.pdf");
        AnswerSheetLayout layout = new SkiaAnswerSheetGenerator().Generate(spec, tempPdf);

        try
        {
            using Mat synthetic = RenderSyntheticMarkedSheet(
                layout,
                studentId: null,
                subjectCode: null,
                answers: new Dictionary<int, string>());

            using Mat skewed = ApplyPerspectiveSkew(synthetic);

            var engine = new OpenCvOmrEngine();
            OmrSheetResult result = engine.ProcessMat(skewed, layout);

            Assert.True(result.CornerAlignmentSucceeded);
            Assert.Equal(8, result.Questions.Count);
            Assert.All(result.Questions.Values, q =>
            {
                Assert.Equal(MarkClassification.Blank, q.Classification);
                Assert.Null(q.SelectedValue);
            });
            Assert.NotEmpty(result.Warnings);
        }
        finally
        {
            if (File.Exists(tempPdf))
                File.Delete(tempPdf);
        }
    }

    [Fact]
    public void ProcessMat_UpsideDownScan_AutoRotatesAndReadsAnswersAccurately()
    {
        var spec = new AnswerSheetSpec
        {
            QuestionCount = 10,
            ChoiceCount = 5
        };

        string tempPdf = Path.Combine(Path.GetTempPath(), $"omr_upside_{Guid.NewGuid():N}.pdf");
        AnswerSheetLayout layout = new SkiaAnswerSheetGenerator().Generate(spec, tempPdf);

        try
        {
            using Mat synthetic = RenderSyntheticMarkedSheet(
                layout,
                studentId: "1234567890123",
                subjectCode: "654321",
                answers: new Dictionary<int, string>
                {
                    [1] = "A",
                    [5] = "C",
                    [10] = "E"
                });

            // จำลองการป้อนกระดาษกลับหัว 180 องศาผ่าน ADF
            Cv2.Rotate(synthetic, synthetic, RotateFlags.Rotate180);

            var engine = new OpenCvOmrEngine();
            OmrSheetResult result = engine.ProcessMat(synthetic, layout);

            Assert.True(result.CornerAlignmentSucceeded);
            Assert.Equal("1234567890123", result.StudentId);
            Assert.Equal("654321", result.SubjectCode);
            Assert.Equal("A", result.Questions[1].SelectedValue);
            Assert.Equal("C", result.Questions[5].SelectedValue);
            Assert.Equal("E", result.Questions[10].SelectedValue);
            Assert.Contains(result.Warnings, w => w.Contains("upside-down", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            if (File.Exists(tempPdf))
                File.Delete(tempPdf);
        }
    }

    [Fact]
    public void ProcessMat_MissingOneCornerFiducial_InfersFourthCornerAndAligns()
    {
        var spec = new AnswerSheetSpec
        {
            QuestionCount = 10,
            ChoiceCount = 5
        };

        string tempPdf = Path.Combine(Path.GetTempPath(), $"omr_3corner_{Guid.NewGuid():N}.pdf");
        AnswerSheetLayout layout = new SkiaAnswerSheetGenerator().Generate(spec, tempPdf);

        try
        {
            using Mat synthetic = RenderSyntheticMarkedSheet(
                layout,
                studentId: "9876543210123",
                subjectCode: "112233",
                answers: new Dictionary<int, string>
                {
                    [2] = "B",
                    [7] = "D"
                });

            // ปิดทับจุดอ้างอิงมุม BottomRight ด้วยสีขาวเพื่อจำลองมุมกระดาษพับหรือแหว่ง
            var bottomRight = layout.CornerMarks.Single(c => c.Name == "BottomRight");
            double scale = synthetic.Width / layout.PageWidthPt;
            int cx = (int)Math.Round(bottomRight.CenterX * scale);
            int cy = (int)Math.Round(bottomRight.CenterY * scale);
            int half = (int)Math.Round(bottomRight.Size * scale);
            Cv2.Rectangle(
                synthetic,
                new Rect(cx - half, cy - half, half * 2, half * 2),
                Scalar.White,
                -1);

            var engine = new OpenCvOmrEngine();
            OmrSheetResult result = engine.ProcessMat(synthetic, layout);

            Assert.True(result.CornerAlignmentSucceeded);
            Assert.Equal(4, result.DetectedCornerCount);
            Assert.Equal("9876543210123", result.StudentId);
            Assert.Equal("112233", result.SubjectCode);
            Assert.Equal("B", result.Questions[2].SelectedValue);
            Assert.Equal("D", result.Questions[7].SelectedValue);
            Assert.Contains(result.Warnings, w => w.Contains("Inferred missing 'BottomRight'", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            if (File.Exists(tempPdf))
                File.Delete(tempPdf);
        }
    }

    private static Mat RenderSyntheticMarkedSheet(
        AnswerSheetLayout layout,
        string? studentId,
        string? subjectCode,
        IReadOnlyDictionary<int, string> answers,
        IReadOnlyCollection<int>? multiMarkQuestions = null)
    {
        const double scale = 2.0;
        int width = (int)Math.Round(layout.PageWidthPt * scale);
        int height = (int)Math.Round(layout.PageHeightPt * scale);

        var mat = new Mat(height, width, MatType.CV_8UC3, Scalar.White);

        // วาดจุดอ้างอิง 4 มุม
        foreach (var mark in layout.CornerMarks)
        {
            float half = mark.Size * 0.5f;
            int x1 = (int)Math.Round((mark.CenterX - half) * scale);
            int y1 = (int)Math.Round((mark.CenterY - half) * scale);
            int x2 = (int)Math.Round((mark.CenterX + half) * scale);
            int y2 = (int)Math.Round((mark.CenterY + half) * scale);
            Cv2.Rectangle(mat, new Point(x1, y1), new Point(x2, y2), Scalar.Black, -1);
        }

        // วาดโครงวงกลมทั้งหมด และระบายดำเฉพาะวงกลมที่เลือก
        foreach (var bubble in layout.Bubbles)
        {
            int cx = (int)Math.Round(bubble.CenterX * scale);
            int cy = (int)Math.Round(bubble.CenterY * scale);
            int r = Math.Max(2, (int)Math.Round(bubble.Radius * scale));

            Cv2.Circle(mat, new Point(cx, cy), r, Scalar.Black, 1);

            bool shouldFill = false;

            if (bubble.Group == "StudentId" && !string.IsNullOrEmpty(studentId) &&
                bubble.Index >= 1 && bubble.Index <= studentId.Length)
            {
                shouldFill = studentId[bubble.Index - 1].ToString() == bubble.Value;
            }
            else if (bubble.Group == "SubjectCode" && !string.IsNullOrEmpty(subjectCode) &&
                     bubble.Index >= 1 && bubble.Index <= subjectCode.Length)
            {
                shouldFill = subjectCode[bubble.Index - 1].ToString() == bubble.Value;
            }
            else if (bubble.Group == "Question")
            {
                bool hasPrimaryAnswer = answers.TryGetValue(bubble.Index, out string? expectedChoice) &&
                                        expectedChoice == bubble.Value;
                bool hasMultiMarkExtra = multiMarkQuestions is not null &&
                                         multiMarkQuestions.Contains(bubble.Index) &&
                                         bubble.Value is "A" or "B";

                shouldFill = hasPrimaryAnswer || hasMultiMarkExtra;
            }

            if (shouldFill)
            {
                Cv2.Circle(mat, new Point(cx, cy), Math.Max(1, r - 2), Scalar.Black, -1);
            }
        }

        return mat;
    }

    private static Mat ApplyPerspectiveSkew(Mat source)
    {
        float w = source.Width;
        float h = source.Height;

        Point2f[] src =
        [
            new(0, 0),
            new(w, 0),
            new(0, h),
            new(w, h)
        ];

        Point2f[] dst =
        [
            new(w * 0.04f, h * 0.03f),
            new(w * 0.96f, h * 0.05f),
            new(w * 0.03f, h * 0.96f),
            new(w * 0.97f, h * 0.97f)
        ];

        using var m = Cv2.GetPerspectiveTransform(src, dst);
        var warped = new Mat();
        Cv2.WarpPerspective(source, warped, m, new Size(source.Width, source.Height), InterpolationFlags.Linear, BorderTypes.Constant, Scalar.White);
        return warped;
    }
}
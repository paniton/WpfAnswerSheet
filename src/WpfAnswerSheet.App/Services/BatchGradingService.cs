using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows.Media.Imaging;
using OpenCvSharp;
using WpfAnswerSheet.Core;
using WpfAnswerSheet.ExcelExport;
using WpfAnswerSheet.OmrEngine;
using WpfAnswerSheet.PdfGen;

namespace WpfAnswerSheet.App.Services;

public sealed record SheetBatchItem(
    string FilePath,
    string FileName,
    OmrSheetResult OmrResult,
    GradedSheetResult GradedResult);

public sealed record AnswerKeyDocumentDto(
    string SubjectCode,
    double PointsPerQuestion,
    Dictionary<int, string> Answers);

public sealed class BatchGradingService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private readonly ExamGrader _grader = new();
    private readonly ClosedXmlScoreExporter _excelExporter = new();

    public AnswerSheetLayout LoadLayout(string layoutJsonPath)
    {
        if (string.IsNullOrWhiteSpace(layoutJsonPath) || !File.Exists(layoutJsonPath))
            throw new FileNotFoundException("ไม่พบไฟล์ Layout JSON ที่ระบุ", layoutJsonPath);

        string json = File.ReadAllText(layoutJsonPath);
        AnswerSheetLayout? layout = JsonSerializer.Deserialize<AnswerSheetLayout>(json, JsonOptions);

        return layout ?? throw new InvalidDataException("รูปแบบข้อมูลในไฟล์ Layout JSON ไม่ถูกต้อง");
    }

    public AnswerKey ParseAnswerKey(
        string subjectCode,
        string rawAnswers,
        int expectedQuestionCount,
        double pointsPerQuestion = 1.0)
    {
        if (string.IsNullOrWhiteSpace(rawAnswers))
            throw new ArgumentException("กรุณากรอกเฉลยคำตอบก่อนเริ่มตรวจ", nameof(rawAnswers));

        var answers = new Dictionary<int, string>();
        string trimmed = rawAnswers.Trim();

        if (!trimmed.Contains(':') && !trimmed.Contains('=') && !trimmed.Contains(',') && !trimmed.Contains('\n'))
        {
            string compact = new string(trimmed.Where(c => !char.IsWhiteSpace(c)).ToArray()).ToUpperInvariant();
            for (int i = 0; i < compact.Length; i++)
            {
                answers[i + 1] = compact[i].ToString();
            }
        }
        else
        {
            string[] tokens = trimmed.Split([',', ';', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
            foreach (string token in tokens)
            {
                string[] parts = token.Split([':', '='], StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length != 2 || !int.TryParse(parts[0].Trim(), out int qNum))
                    throw new FormatException($"รูปแบบเฉลยไม่ถูกต้องที่รายการ: '{token.Trim()}' (ใช้รูปแบบ 1:A, 2:B หรือพิมพ์เรียง ABCDE...)");

                string choice = parts[1].Trim().ToUpperInvariant();
                if (string.IsNullOrEmpty(choice))
                    throw new FormatException($"ไม่พบตัวเลือกเฉลยของข้อ {qNum}");

                answers[qNum] = choice;
            }
        }

        if (answers.Count == 0)
            throw new ArgumentException("ไม่พบข้อมูลเฉลยที่สามารถอ่านได้");

        if (expectedQuestionCount > 0 && answers.Count != expectedQuestionCount)
        {
            throw new InvalidOperationException(
                $"จำนวนเฉลย ({answers.Count} ข้อ) ไม่ตรงกับจำนวนข้อสอบใน Layout ({expectedQuestionCount} ข้อ)");
        }

        return new AnswerKey(
            SubjectCode: string.IsNullOrWhiteSpace(subjectCode) ? "UNSPECIFIED" : subjectCode.Trim(),
            CorrectAnswers: answers,
            PointsPerQuestion: pointsPerQuestion);
    }

    public void ExportAnswerKeyToFile(
        string filePath,
        string subjectCode,
        double pointsPerQuestion,
        string rawAnswers,
        int expectedQuestionCount)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("กรุณาระบุพาธไฟล์เฉลยปลายทาง", nameof(filePath));

        AnswerKey parsedKey = ParseAnswerKey(subjectCode, rawAnswers, expectedQuestionCount, pointsPerQuestion);
        string ext = Path.GetExtension(filePath).ToLowerInvariant();

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);

        if (ext == ".json")
        {
            var dto = new AnswerKeyDocumentDto(
                SubjectCode: parsedKey.SubjectCode,
                PointsPerQuestion: parsedKey.PointsPerQuestion,
                Answers: parsedKey.CorrectAnswers
                    .OrderBy(kv => kv.Key)
                    .ToDictionary(kv => kv.Key, kv => kv.Value));

            string json = JsonSerializer.Serialize(dto, JsonOptions);
            File.WriteAllText(filePath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        else if (ext == ".csv")
        {
            var sb = new StringBuilder();
            sb.AppendLine("Question,Answer");
            foreach (var kv in parsedKey.CorrectAnswers.OrderBy(k => k.Key))
            {
                sb.Append(kv.Key.ToString(CultureInfo.InvariantCulture));
                sb.Append(',');
                sb.AppendLine(kv.Value);
            }

            File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }
        else
        {
            throw new NotSupportedException("รองรับไฟล์เฉลยเฉพาะนามสกุล .json และ .csv เท่านั้น");
        }
    }

    public AnswerKeyDocumentDto ImportAnswerKeyFromFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            throw new FileNotFoundException("ไม่พบไฟล์เฉลยคำตอบที่เลือก", filePath);

        string ext = Path.GetExtension(filePath).ToLowerInvariant();

        if (ext == ".json")
        {
            string json = File.ReadAllText(filePath, Encoding.UTF8);
            AnswerKeyDocumentDto? dto = JsonSerializer.Deserialize<AnswerKeyDocumentDto>(json, JsonOptions);
            if (dto is null || dto.Answers is null || dto.Answers.Count == 0)
                throw new InvalidDataException("ไฟล์ JSON ไม่มีข้อมูลเฉลยคำตอบที่ถูกต้อง");

            var normalized = new Dictionary<int, string>();
            foreach (var kv in dto.Answers)
            {
                if (kv.Key <= 0 || string.IsNullOrWhiteSpace(kv.Value))
                    throw new FormatException($"พบข้อมูลเฉลยไม่ถูกต้องในไฟล์ JSON ที่ข้อ {kv.Key}");

                normalized[kv.Key] = kv.Value.Trim().ToUpperInvariant();
            }

            return new AnswerKeyDocumentDto(
                SubjectCode: string.IsNullOrWhiteSpace(dto.SubjectCode) ? "UNSPECIFIED" : dto.SubjectCode.Trim(),
                PointsPerQuestion: dto.PointsPerQuestion > 0 ? dto.PointsPerQuestion : 1.0,
                Answers: normalized);
        }

        if (ext == ".csv")
        {
            string[] lines = File.ReadAllLines(filePath, Encoding.UTF8);
            var answers = new Dictionary<int, string>();
            int sequentialQuestion = 1;

            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#'))
                    continue;

                string[] cols = line.Split([',', ';', '\t'], StringSplitOptions.TrimEntries);

                if (sequentialQuestion == 1 && cols.Length >= 2 &&
                    (cols[0].Equals("Question", StringComparison.OrdinalIgnoreCase) ||
                     cols[0].Equals("ข้อ", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                if (cols.Length >= 2 && int.TryParse(cols[0], out int qNum))
                {
                    string ans = cols[1].ToUpperInvariant();
                    if (string.IsNullOrEmpty(ans))
                        throw new FormatException($"ไม่พบตัวเลือกเฉลยของข้อ {qNum} ในไฟล์ CSV");

                    answers[qNum] = ans;
                }
                else if (cols.Length == 1 && !string.IsNullOrWhiteSpace(cols[0]))
                {
                    answers[sequentialQuestion++] = cols[0].ToUpperInvariant();
                }
                else
                {
                    throw new FormatException($"รูปแบบบรรทัดในไฟล์ CSV ไม่ถูกต้อง: '{line}'");
                }
            }

            if (answers.Count == 0)
                throw new InvalidDataException("ไม่พบรายการเฉลยคำตอบในไฟล์ CSV");

            return new AnswerKeyDocumentDto(
                SubjectCode: "UNSPECIFIED",
                PointsPerQuestion: 1.0,
                Answers: answers);
        }

        throw new NotSupportedException("รองรับไฟล์เฉลยเฉพาะนามสกุล .json และ .csv เท่านั้น");
    }

    public IReadOnlyList<SheetBatchItem> GradeBatch(
        AnswerSheetLayout layout,
        AnswerKey answerKey,
        IEnumerable<string> imageFilePaths,
        OmrOptions? omrOptions = null,
        IProgress<string>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(answerKey);
        ArgumentNullException.ThrowIfNull(imageFilePaths);

        var omrEngine = new OpenCvOmrEngine(omrOptions);
        var results = new List<SheetBatchItem>();
        var files = imageFilePaths.ToList();

        for (int i = 0; i < files.Count; i++)
        {
            string filePath = files[i];
            string fileName = Path.GetFileName(filePath);
            progress?.Report($"กำลังตรวจแผ่นที่ {i + 1}/{files.Count}: {fileName}...");

            OmrSheetResult omrResult = omrEngine.ProcessImageFile(filePath, layout);
            GradedSheetResult gradedResult = _grader.Grade(
                sourceFileName: fileName,
                studentId: omrResult.StudentId,
                subjectCode: omrResult.SubjectCode,
                questions: ToEvaluationInputs(omrResult),
                initialWarnings: omrResult.Warnings,
                answerKey: answerKey);

            results.Add(new SheetBatchItem(
                FilePath: filePath,
                FileName: fileName,
                OmrResult: omrResult,
                GradedResult: gradedResult));
        }

        return results;
    }

    public GradedSheetResult RecalculateWithOverrides(
        SheetBatchItem item,
        AnswerKey answerKey,
        IReadOnlyDictionary<int, string?>? manualOverrides)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(answerKey);

        return _grader.Grade(
            sourceFileName: item.FileName,
            studentId: item.OmrResult.StudentId,
            subjectCode: item.OmrResult.SubjectCode,
            questions: ToEvaluationInputs(item.OmrResult),
            initialWarnings: item.OmrResult.Warnings,
            answerKey: answerKey,
            manualOverrides: manualOverrides);
    }

    public IReadOnlyDictionary<int, BitmapSource> CreateQuestionRowCropsForSheet(
        string imageFilePath,
        AnswerSheetLayout layout,
        IEnumerable<int> questionNumbers,
        OmrOptions? omrOptions = null)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(questionNumbers);

        var result = new Dictionary<int, BitmapSource>();
        var targetQuestions = questionNumbers.Distinct().ToList();
        if (targetQuestions.Count == 0 || string.IsNullOrWhiteSpace(imageFilePath) || !File.Exists(imageFilePath))
            return result;

        using var src = Cv2.ImRead(imageFilePath, ImreadModes.Color);
        if (src.Empty())
            return result;

        var omrEngine = new OpenCvOmrEngine(omrOptions);
        using Mat alignedGray = omrEngine.CreateAlignedLayoutGrayMat(src, layout, out _, out _, out _);

        foreach (int qNum in targetQuestions)
        {
            BitmapSource? bmp = CropQuestionRowFromAlignedMat(alignedGray, layout, qNum);
            if (bmp is not null)
            {
                result[qNum] = bmp;
            }
        }

        return result;
    }

    public BitmapSource? CreateQuestionRowCropBitmap(
        string imageFilePath,
        AnswerSheetLayout layout,
        int questionNumber,
        OmrOptions? omrOptions = null)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (string.IsNullOrWhiteSpace(imageFilePath) || !File.Exists(imageFilePath))
            return null;

        using var src = Cv2.ImRead(imageFilePath, ImreadModes.Color);
        if (src.Empty())
            return null;

        var omrEngine = new OpenCvOmrEngine(omrOptions);
        using Mat alignedGray = omrEngine.CreateAlignedLayoutGrayMat(src, layout, out _, out _, out _);

        return CropQuestionRowFromAlignedMat(alignedGray, layout, questionNumber);
    }

    private static BitmapSource? CropQuestionRowFromAlignedMat(
        Mat alignedGray,
        AnswerSheetLayout layout,
        int questionNumber)
    {
        var questionBubbles = layout.Bubbles
            .Where(b => b.Group == "Question" && b.Index == questionNumber)
            .ToList();

        if (questionBubbles.Count == 0)
            return null;

        double scaleX = alignedGray.Width / Math.Max(1.0, layout.PageWidthPt);
        double scaleY = alignedGray.Height / Math.Max(1.0, layout.PageHeightPt);
        double avgScale = (scaleX + scaleY) / 2.0;

        float maxRadiusPt = questionBubbles.Max(b => b.Radius);
        int padPx = Math.Max(10, (int)Math.Round(maxRadiusPt * avgScale * 2.2));

        int minX = (int)Math.Floor(questionBubbles.Min(b => (b.CenterX - b.Radius) * scaleX)) - padPx;
        int maxX = (int)Math.Ceiling(questionBubbles.Max(b => (b.CenterX + b.Radius) * scaleX)) + padPx;
        int minY = (int)Math.Floor(questionBubbles.Min(b => (b.CenterY - b.Radius) * scaleY)) - padPx;
        int maxY = (int)Math.Ceiling(questionBubbles.Max(b => (b.CenterY + b.Radius) * scaleY)) + padPx;

        int x = Math.Clamp(minX, 0, Math.Max(0, alignedGray.Width - 1));
        int y = Math.Clamp(minY, 0, Math.Max(0, alignedGray.Height - 1));
        int width = Math.Clamp(maxX - x, 1, alignedGray.Width - x);
        int height = Math.Clamp(maxY - y, 1, alignedGray.Height - y);

        using var croppedGray = new Mat(alignedGray, new OpenCvSharp.Rect(x, y, width, height));
        using var croppedColor = new Mat();
        Cv2.CvtColor(croppedGray, croppedColor, ColorConversionCodes.GRAY2BGR);

        foreach (var b in questionBubbles)
        {
            int bx = (int)Math.Round(b.CenterX * scaleX) - x;
            int by = (int)Math.Round(b.CenterY * scaleY) - y;
            int br = Math.Max(2, (int)Math.Round(b.Radius * scaleX));
            Cv2.Circle(croppedColor, new OpenCvSharp.Point(bx, by), br, new Scalar(200, 120, 40), 1);
        }

        byte[] pngBytes = croppedColor.ToBytes(".png");
        using var stream = new MemoryStream(pngBytes);

        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();

        return bitmap;
    }

    public void ExportToExcel(string outputXlsxPath, int questionCount, IEnumerable<SheetBatchItem> batchItems)
    {
        if (string.IsNullOrWhiteSpace(outputXlsxPath))
            throw new ArgumentException("กรุณาระบุพาธไฟล์ Excel ปลายทาง", nameof(outputXlsxPath));

        var gradedList = batchItems.Select(x => x.GradedResult).ToList();
        if (gradedList.Count == 0)
            throw new InvalidOperationException("ยังไม่มีผลตรวจสำหรับส่งออกเป็นไฟล์ Excel");

        _excelExporter.Export(gradedList, questionCount, outputXlsxPath);
    }

    public static IEnumerable<QuestionEvaluationInput> ToEvaluationInputs(OmrSheetResult omrResult)
    {
        ArgumentNullException.ThrowIfNull(omrResult);

        return omrResult.Questions.Values.Select(q => new QuestionEvaluationInput(
            QuestionNumber: q.Index,
            Classification: q.Classification,
            SelectedValue: q.SelectedValue,
            MarkedValues: q.MarkedValues));
    }
}
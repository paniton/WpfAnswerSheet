using System.Text.Json;
using OpenCvSharp;
using WpfAnswerSheet.Core;
using WpfAnswerSheet.PdfGen;

namespace WpfAnswerSheet.OmrEngine;

public sealed class OpenCvOmrEngine
{
    private readonly OmrOptions _options;

    public OpenCvOmrEngine(OmrOptions? options = null)
    {
        _options = options ?? new OmrOptions();
    }

    public OmrSheetResult ProcessImageFile(
        string imagePath,
        AnswerSheetLayout layout,
        string? outputAlignedDebugImagePath = null)
    {
        using var src = Cv2.ImRead(imagePath, ImreadModes.Color);
        if (src.Empty())
            throw new FileNotFoundException("Unable to load scanned answer sheet image.", imagePath);

        return ProcessMat(src, layout, outputAlignedDebugImagePath);
    }

    public OmrSheetResult ProcessFromLayoutJsonFile(
        string imagePath,
        string layoutJsonPath,
        string? outputAlignedDebugImagePath = null)
    {
        var json = File.ReadAllText(layoutJsonPath);
        var layout = JsonSerializer.Deserialize<AnswerSheetLayout>(json)
            ?? throw new InvalidOperationException("Failed to deserialize AnswerSheetLayout JSON.");

        return ProcessImageFile(imagePath, layout, outputAlignedDebugImagePath);
    }

    public Mat CreateAlignedLayoutGrayMat(
        Mat sourceImage,
        AnswerSheetLayout layout,
        out bool alignmentSucceeded,
        out int detectedCornerCount,
        out List<string> warnings)
    {
        ArgumentNullException.ThrowIfNull(sourceImage);
        ArgumentNullException.ThrowIfNull(layout);

        if (sourceImage.Empty())
            throw new ArgumentException("Source image is empty.", nameof(sourceImage));

        warnings = new List<string>();

        using var gray = new Mat();
        if (sourceImage.Channels() == 3)
            Cv2.CvtColor(sourceImage, gray, ColorConversionCodes.BGR2GRAY);
        else if (sourceImage.Channels() == 4)
            Cv2.CvtColor(sourceImage, gray, ColorConversionCodes.BGRA2GRAY);
        else
            sourceImage.CopyTo(gray);

        using var blurred = new Mat();
        Cv2.GaussianBlur(gray, blurred, new Size(5, 5), 0);

        // 1. ค้นหาจุดมาร์ก 4 มุม (ลอง Otsu ก่อน และสำรองด้วย AdaptiveThreshold หากยังไม่ครบ)
        var detectedCorners = DetectFourCornerFiducials(blurred, layout, useAdaptiveFallback: false, out var pass1Warnings);

        if (detectedCorners.Count < 4)
        {
            var adaptiveCorners = DetectFourCornerFiducials(blurred, layout, useAdaptiveFallback: true, out var pass2Warnings);
            if (adaptiveCorners.Count > detectedCorners.Count)
            {
                detectedCorners = adaptiveCorners;
                warnings.Add("Corner fiducial detection recovered using adaptive threshold fallback.");
                warnings.AddRange(pass2Warnings);
            }
            else
            {
                warnings.AddRange(pass1Warnings);
            }
        }

        // 2. หากเจอ 3 มุม ให้คำนวณมุมที่ 4 จากเรขาคณิตสี่เหลี่ยมด้านขนาน
        if (detectedCorners.Count == 3 && _options.InferMissingFourthCorner)
        {
            if (TryInferFourthCorner(detectedCorners, blurred.Width, blurred.Height, out string inferredName))
            {
                warnings.Add($"Inferred missing '{inferredName}' corner fiducial from the other 3 detected corners.");
            }
        }

        detectedCornerCount = detectedCorners.Count;
        Mat alignedGray;

        if (detectedCorners.Count == 4)
        {
            alignedGray = WarpToLayoutSpace(gray, layout, detectedCorners);
            alignmentSucceeded = true;
        }
        else
        {
            warnings.Add($"Detected {detectedCorners.Count}/4 corner fiducials; falling back to proportional resize to layout space.");
            alignedGray = new Mat();
            Cv2.Resize(gray, alignedGray, new Size((int)Math.Round(layout.PageWidthPt), (int)Math.Round(layout.PageHeightPt)));
            alignmentSucceeded = false;
        }

        // 3. ตรวจสอบว่ากระดาษถูกสแกนกลับหัว 180 องศาหรือไม่
        if (_options.AutoCorrectUpsideDown && IsSheetUpsideDown(alignedGray, layout))
        {
            Cv2.Rotate(alignedGray, alignedGray, RotateFlags.Rotate180);
            warnings.Add("Detected upside-down ADF scan; automatically rotated sheet 180 degrees.");
        }

        return alignedGray;
    }

    public OmrSheetResult ProcessMat(
        Mat sourceImage,
        AnswerSheetLayout layout,
        string? outputAlignedDebugImagePath = null)
    {
        using Mat alignedGray = CreateAlignedLayoutGrayMat(
            sourceImage,
            layout,
            out bool alignmentSucceeded,
            out int detectedCornerCount,
            out List<string> warnings);

        // สร้าง Binary mask สำหรับรอยดินสอ 2B (สีดำ = 255, พื้นหลัง = 0)
        using var markBinary = new Mat();
        int blockSize = _options.AdaptiveBlockSize % 2 == 1
            ? _options.AdaptiveBlockSize
            : _options.AdaptiveBlockSize + 1;

        Cv2.AdaptiveThreshold(
            alignedGray,
            markBinary,
            255,
            AdaptiveThresholdTypes.GaussianC,
            ThresholdTypes.BinaryInv,
            blockSize,
            _options.AdaptiveC);

        if (!string.IsNullOrWhiteSpace(outputAlignedDebugImagePath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputAlignedDebugImagePath))!);
            Cv2.ImWrite(outputAlignedDebugImagePath, alignedGray);
        }

        // 4. วัดค่าความเข้มของทุกวงกลมใน Layout
        var bubbleResults = layout.Bubbles
            .Select(b => MeasureBubble(markBinary, b))
            .ToList();

        // 5. จำแนกผลแต่ละกลุ่ม
        var studentIdFields = EvaluateDigitGroup(
            bubbleResults.Where(r => r.Group == "StudentId"),
            layout.StudentIdDigits,
            "StudentId");

        var subjectCodeFields = EvaluateDigitGroup(
            bubbleResults.Where(r => r.Group == "SubjectCode"),
            layout.SubjectDigits,
            "SubjectCode");

        var questionFields = EvaluateQuestionGroup(
            bubbleResults.Where(r => r.Group == "Question"),
            layout.QuestionCount);

        string? studentId = AssembleDigits(studentIdFields, warnings, "StudentId");
        string? subjectCode = AssembleDigits(subjectCodeFields, warnings, "SubjectCode");

        return new OmrSheetResult(
            CornerAlignmentSucceeded: alignmentSucceeded,
            DetectedCornerCount: detectedCornerCount,
            StudentId: studentId,
            SubjectCode: subjectCode,
            Questions: questionFields.ToDictionary(q => q.Index),
            StudentIdFields: studentIdFields,
            SubjectCodeFields: subjectCodeFields,
            Warnings: warnings);
    }

    private static bool IsSheetUpsideDown(Mat alignedGray, AnswerSheetLayout layout)
    {
        var headerBubbles = layout.Bubbles
            .Where(b => b.Group is "StudentId" or "SubjectCode")
            .ToList();

        if (headerBubbles.Count < 20)
            return false;

        using var edges = new Mat();
        Cv2.Canny(alignedGray, edges, 60, 160);

        int w = edges.Width;
        int h = edges.Height;

        double normalHeaderDensity = MeasureRingEdgeDensity(edges, headerBubbles, rotate180: false, w, h);
        double flippedHeaderDensity = MeasureRingEdgeDensity(edges, headerBubbles, rotate180: true, w, h);

        return flippedHeaderDensity > normalHeaderDensity * 1.35 && flippedHeaderDensity > 0.12;
    }

    private static double MeasureRingEdgeDensity(
        Mat edges,
        IReadOnlyList<BubbleCoordinate> bubbles,
        bool rotate180,
        int width,
        int height)
    {
        int totalSamples = 0;
        int edgeHits = 0;
        var rows = edges.AsRows<byte>();

        foreach (var b in bubbles)
        {
            float cx = rotate180 ? (width - 1 - b.CenterX) : b.CenterX;
            float cy = rotate180 ? (height - 1 - b.CenterY) : b.CenterY;
            int r = Math.Max(2, (int)Math.Round(b.Radius));

            int xMin = Math.Max(0, (int)Math.Floor(cx - r));
            int xMax = Math.Min(width - 1, (int)Math.Ceiling(cx + r));
            int yMin = Math.Max(0, (int)Math.Floor(cy - r));
            int yMax = Math.Min(height - 1, (int)Math.Ceiling(cy + r));

            for (int y = yMin; y <= yMax; y++)
            {
                ReadOnlySpan<byte> row = rows[y];
                for (int x = xMin; x <= xMax; x++)
                {
                    totalSamples++;
                    if (row[x] > 0)
                        edgeHits++;
                }
            }
        }

        return totalSamples > 0 ? (double)edgeHits / totalSamples : 0.0;
    }

    private static bool TryInferFourthCorner(
        Dictionary<string, Point2f> corners,
        int width,
        int height,
        out string missingCornerName)
    {
        string[] allNames = ["TopLeft", "TopRight", "BottomLeft", "BottomRight"];
        missingCornerName = allNames.FirstOrDefault(n => !corners.ContainsKey(n)) ?? string.Empty;

        if (string.IsNullOrEmpty(missingCornerName))
            return false;

        Point2f inferred = missingCornerName switch
        {
            "TopLeft" => new Point2f(
                corners["TopRight"].X + corners["BottomLeft"].X - corners["BottomRight"].X,
                corners["TopRight"].Y + corners["BottomLeft"].Y - corners["BottomRight"].Y),
            "TopRight" => new Point2f(
                corners["TopLeft"].X + corners["BottomRight"].X - corners["BottomLeft"].X,
                corners["TopLeft"].Y + corners["BottomRight"].Y - corners["BottomLeft"].Y),
            "BottomLeft" => new Point2f(
                corners["TopLeft"].X + corners["BottomRight"].X - corners["TopRight"].X,
                corners["TopLeft"].Y + corners["BottomRight"].Y - corners["TopRight"].Y),
            "BottomRight" => new Point2f(
                corners["TopRight"].X + corners["BottomLeft"].X - corners["TopLeft"].X,
                corners["TopRight"].Y + corners["BottomLeft"].Y - corners["TopLeft"].Y),
            _ => default
        };

        if (inferred.X < -width * 0.1f || inferred.X > width * 1.1f ||
            inferred.Y < -height * 0.1f || inferred.Y > height * 1.1f)
        {
            return false;
        }

        corners[missingCornerName] = inferred;
        return true;
    }

    private static Dictionary<string, Point2f> DetectFourCornerFiducials(
        Mat blurredGray,
        AnswerSheetLayout layout,
        bool useAdaptiveFallback,
        out List<string> warnings)
    {
        warnings = new List<string>();

        double scaleX = blurredGray.Width / Math.Max(1.0, layout.PageWidthPt);
        double scaleY = blurredGray.Height / Math.Max(1.0, layout.PageHeightPt);
        double avgScale = (scaleX + scaleY) / 2.0;

        double expectedSizePx = (layout.CornerMarks.FirstOrDefault()?.Size ?? 16f) * avgScale;
        double minArea = Math.Pow(expectedSizePx * 0.45, 2);
        double maxArea = Math.Pow(expectedSizePx * 2.2, 2);

        using var thresh = new Mat();
        if (!useAdaptiveFallback)
        {
            Cv2.Threshold(blurredGray, thresh, 0, 255, ThresholdTypes.BinaryInv | ThresholdTypes.Otsu);
        }
        else
        {
            int adaptiveBlock = Math.Max(31, ((int)Math.Round(expectedSizePx * 2.5)) | 1);
            Cv2.AdaptiveThreshold(
                blurredGray,
                thresh,
                255,
                AdaptiveThresholdTypes.GaussianC,
                ThresholdTypes.BinaryInv,
                adaptiveBlock,
                10.0);
        }

        using var kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(3, 3));
        Cv2.MorphologyEx(thresh, thresh, MorphTypes.Close, kernel);

        Cv2.FindContours(thresh, out Point[][] contours, out _, RetrievalModes.List, ContourApproximationModes.ApproxSimple);

        var candidates = new List<(Point2f Center, double Area)>();

        foreach (var contour in contours)
        {
            double area = Cv2.ContourArea(contour);
            if (area < minArea || area > maxArea)
                continue;

            var rect = Cv2.BoundingRect(contour);
            if (rect.Width <= 0 || rect.Height <= 0)
                continue;

            double aspectRatio = (double)rect.Width / rect.Height;
            if (aspectRatio is < 0.65 or > 1.55)
                continue;

            double rectArea = (double)rect.Width * rect.Height;
            double extent = area / rectArea;
            if (extent < 0.65)
                continue;

            var moments = Cv2.Moments(contour);
            if (Math.Abs(moments.M00) < 1e-5)
                continue;

            float cx = (float)(moments.M10 / moments.M00);
            float cy = (float)(moments.M01 / moments.M00);
            candidates.Add((new Point2f(cx, cy), area));
        }

        float w = blurredGray.Width;
        float h = blurredGray.Height;

        var cornerTargets = new Dictionary<string, Point2f>
        {
            ["TopLeft"] = new Point2f(0, 0),
            ["TopRight"] = new Point2f(w, 0),
            ["BottomLeft"] = new Point2f(0, h),
            ["BottomRight"] = new Point2f(w, h)
        };

        var result = new Dictionary<string, Point2f>();
        double maxCornerDist = Math.Sqrt(w * w + h * h) * 0.25;

        foreach (var (cornerName, targetPt) in cornerTargets)
        {
            var best = candidates
                .Select(c => new
                {
                    c.Center,
                    Dist = Math.Sqrt(Math.Pow(c.Center.X - targetPt.X, 2) + Math.Pow(c.Center.Y - targetPt.Y, 2))
                })
                .Where(x => x.Dist <= maxCornerDist)
                .OrderBy(x => x.Dist)
                .FirstOrDefault();

            if (best is not null)
            {
                result[cornerName] = best.Center;
            }
            else
            {
                warnings.Add($"Corner fiducial '{cornerName}' was not found within expected corner region.");
            }
        }

        return result;
    }

    private static Mat WarpToLayoutSpace(
        Mat gray,
        AnswerSheetLayout layout,
        IReadOnlyDictionary<string, Point2f> detectedCorners)
    {
        var expectedByName = layout.CornerMarks.ToDictionary(m => m.Name, m => new Point2f(m.CenterX, m.CenterY));

        Point2f[] srcPts =
        [
            detectedCorners["TopLeft"],
            detectedCorners["TopRight"],
            detectedCorners["BottomLeft"],
            detectedCorners["BottomRight"]
        ];

        Point2f[] dstPts =
        [
            expectedByName["TopLeft"],
            expectedByName["TopRight"],
            expectedByName["BottomLeft"],
            expectedByName["BottomRight"]
        ];

        using var transform = Cv2.GetPerspectiveTransform(srcPts, dstPts);
        var warped = new Mat();
        Cv2.WarpPerspective(
            gray,
            warped,
            transform,
            new Size((int)Math.Round(layout.PageWidthPt), (int)Math.Round(layout.PageHeightPt)),
            InterpolationFlags.Linear,
            BorderTypes.Replicate);

        return warped;
    }

    private BubbleReadResult MeasureBubble(Mat markBinary, BubbleCoordinate bubble)
    {
        double innerRadius = Math.Max(1.5, bubble.Radius * _options.InnerRadiusRatio);
        int rCeil = (int)Math.Ceiling(innerRadius);

        int xMin = Math.Max(0, (int)Math.Floor(bubble.CenterX - rCeil));
        int xMax = Math.Min(markBinary.Width - 1, (int)Math.Ceiling(bubble.CenterX + rCeil));
        int yMin = Math.Max(0, (int)Math.Floor(bubble.CenterY - rCeil));
        int yMax = Math.Min(markBinary.Height - 1, (int)Math.Ceiling(bubble.CenterY + rCeil));

        int totalPixels = 0;
        int markedPixels = 0;
        double rSq = innerRadius * innerRadius;

        var rows = markBinary.AsRows<byte>();

        for (int y = yMin; y <= yMax; y++)
        {
            double dy = y - bubble.CenterY;
            ReadOnlySpan<byte> rowSpan = rows[y];

            for (int x = xMin; x <= xMax; x++)
            {
                double dx = x - bubble.CenterX;
                if ((dx * dx) + (dy * dy) > rSq)
                    continue;

                totalPixels++;
                if (rowSpan[x] > 0)
                    markedPixels++;
            }
        }

        double fillRatio = totalPixels > 0 ? (double)markedPixels / totalPixels : 0.0;
        bool isMarked = fillRatio >= _options.MarkFillThreshold;

        return new BubbleReadResult(
            Group: bubble.Group,
            Index: bubble.Index,
            Value: bubble.Value,
            FillRatio: fillRatio,
            IsMarked: isMarked);
    }

    private FieldReadResult ClassifyField(string group, int index, IReadOnlyList<BubbleReadResult> fieldBubbles)
    {
        var ordered = fieldBubbles.OrderByDescending(b => b.FillRatio).ToList();
        var marked = fieldBubbles.Where(b => b.IsMarked).Select(b => b.Value).ToList();

        if (marked.Count == 0 && ordered.Count >= 2)
        {
            double top = ordered[0].FillRatio;
            double second = ordered[1].FillRatio;
            if (top >= _options.MarkFillThreshold * 0.85 && (top - second) >= _options.MinDominanceGap)
            {
                return new FieldReadResult(
                    Group: group,
                    Index: index,
                    Classification: MarkClassification.SingleMark,
                    SelectedValue: ordered[0].Value,
                    MarkedValues: [ordered[0].Value],
                    Bubbles: fieldBubbles);
            }
        }

        if (marked.Count == 0)
        {
            return new FieldReadResult(
                Group: group,
                Index: index,
                Classification: MarkClassification.Blank,
                SelectedValue: null,
                MarkedValues: [],
                Bubbles: fieldBubbles);
        }

        if (marked.Count == 1)
        {
            return new FieldReadResult(
                Group: group,
                Index: index,
                Classification: MarkClassification.SingleMark,
                SelectedValue: marked[0],
                MarkedValues: marked,
                Bubbles: fieldBubbles);
        }

        if (ordered.Count >= 2 && (ordered[0].FillRatio - ordered[1].FillRatio) >= (_options.MinDominanceGap * 2.5))
        {
            return new FieldReadResult(
                Group: group,
                Index: index,
                Classification: MarkClassification.SingleMark,
                SelectedValue: ordered[0].Value,
                MarkedValues: [ordered[0].Value],
                Bubbles: fieldBubbles);
        }

        return new FieldReadResult(
            Group: group,
            Index: index,
            Classification: MarkClassification.MultiMark,
            SelectedValue: null,
            MarkedValues: marked,
            Bubbles: fieldBubbles);
    }

    private List<FieldReadResult> EvaluateDigitGroup(
        IEnumerable<BubbleReadResult> groupBubbles,
        int expectedCount,
        string groupName)
    {
        var byIndex = groupBubbles
            .GroupBy(b => b.Index)
            .ToDictionary(g => g.Key, g => g.ToList());

        var results = new List<FieldReadResult>(expectedCount);
        for (int i = 1; i <= expectedCount; i++)
        {
            var bubbles = byIndex.TryGetValue(i, out var list) ? list : [];
            results.Add(ClassifyField(groupName, i, bubbles));
        }

        return results;
    }

    private List<FieldReadResult> EvaluateQuestionGroup(
        IEnumerable<BubbleReadResult> questionBubbles,
        int questionCount)
    {
        var byQuestion = questionBubbles
            .GroupBy(b => b.Index)
            .ToDictionary(g => g.Key, g => g.ToList());

        var results = new List<FieldReadResult>(questionCount);
        for (int q = 1; q <= questionCount; q++)
        {
            var bubbles = byQuestion.TryGetValue(q, out var list) ? list : [];
            results.Add(ClassifyField("Question", q, bubbles));
        }

        return results;
    }

    private static string? AssembleDigits(
        IReadOnlyList<FieldReadResult> fields,
        List<string> warnings,
        string label)
    {
        if (fields.Count == 0)
            return null;

        var chars = new char[fields.Count];
        for (int i = 0; i < fields.Count; i++)
        {
            var f = fields[i];
            if (f.Classification == MarkClassification.SingleMark && f.SelectedValue is { Length: 1 })
            {
                chars[i] = f.SelectedValue[0];
            }
            else
            {
                chars[i] = '?';
                warnings.Add($"{label} digit #{f.Index} is {f.Classification}.");
            }
        }

        return new string(chars);
    }
}
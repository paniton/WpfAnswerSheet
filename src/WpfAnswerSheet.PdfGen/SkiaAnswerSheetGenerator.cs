using System.Text.Json;
using SkiaSharp;
using WpfAnswerSheet.Core;

namespace WpfAnswerSheet.PdfGen;

public sealed class SkiaAnswerSheetGenerator
{
    // ขนาดกระดาษ A4 มาตรฐาน (72 DPI: 210mm x 297mm)
    private const float PageWidth = 595f;
    private const float PageHeight = 842f;

    // จุดอ้างอิง 4 มุม (Fiducial Marks) สำหรับ WarpPerspective ใน OmrEngine
    private const float FiducialMargin = 32f;
    private const float FiducialSize = 16f;

    // ขนาดวงกลมฝนคำตอบ
    private const float BubbleRadius = 6.2f;

    public AnswerSheetLayout Generate(
        AnswerSheetSpec spec,
        string outputPdfPath,
        string? outputLayoutJsonPath = null)
    {
        spec.Validate();

        var bubbles = new List<BubbleCoordinate>();
        var cornerMarks = BuildCornerFiducials();

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPdfPath))!);

        using var stream = File.Open(outputPdfPath, FileMode.Create, FileAccess.Write);
        using var document = SKDocument.CreatePdf(stream);
        using var canvas = document.BeginPage(PageWidth, PageHeight);

        canvas.Clear(SKColors.White);

        DrawCornerFiducials(canvas, cornerMarks);
        DrawHeader(canvas, spec);

        // 1. ส่วนกรอก รหัสนักเรียน (13 หลัก) ฝั่งซ้ายบน
        DrawDigitGridSection(
            canvas: canvas,
            title: $"STUDENT ID ({spec.StudentIdDigits} DIGITS)",
            groupName: "StudentId",
            digitCount: spec.StudentIdDigits,
            prefilledDigits: spec.PrefilledStudentId,
            originX: 56f,
            originY: 112f,
            colSpacing: 20f,
            rowSpacing: 16.5f,
            bubbles: bubbles);

        // 2. ส่วนกรอก รหัสวิชา (6 หลัก) ฝั่งขวาบน
        DrawDigitGridSection(
            canvas: canvas,
            title: $"SUBJECT CODE ({spec.SubjectDigits} DIGITS)",
            groupName: "SubjectCode",
            digitCount: spec.SubjectDigits,
            prefilledDigits: spec.PrefilledSubjectCode,
            originX: 365f,
            originY: 112f,
            colSpacing: 22f,
            rowSpacing: 16.5f,
            bubbles: bubbles);

        // 3. ส่วนตารางคำตอบ 30 ข้อ (จัดเรียง 2 คอลัมน์ คอลัมน์ละ 15 ข้อ)
        DrawAnswerSection(
            canvas: canvas,
            spec: spec,
            originX: 56f,
            originY: 345f,
            bubbles: bubbles);

        document.EndPage();
        document.Close();

        var layout = new AnswerSheetLayout(
            PageWidthPt: PageWidth,
            PageHeightPt: PageHeight,
            StudentIdDigits: spec.StudentIdDigits,
            SubjectDigits: spec.SubjectDigits,
            QuestionCount: spec.QuestionCount,
            ChoiceCount: spec.ChoiceCount,
            CornerMarks: cornerMarks,
            Bubbles: bubbles);

        if (!string.IsNullOrWhiteSpace(outputLayoutJsonPath))
        {
            var json = JsonSerializer.Serialize(layout, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(outputLayoutJsonPath, json);
        }

        return layout;
    }

    private static SKFont CreateBoldFont(float size)
    {
        var typeface = SKTypeface.FromFamilyName(
            SKTypeface.Default.FamilyName,
            SKFontStyleWeight.Bold,
            SKFontStyleWidth.Normal,
            SKFontStyleSlant.Upright);
        return new SKFont(typeface, size);
    }

    private static List<CornerFiducial> BuildCornerFiducials()
    {
        float half = FiducialSize / 2f;
        return
        [
            new("TopLeft", FiducialMargin + half, FiducialMargin + half, FiducialSize),
            new("TopRight", PageWidth - FiducialMargin - half, FiducialMargin + half, FiducialSize),
            new("BottomLeft", FiducialMargin + half, PageHeight - FiducialMargin - half, FiducialSize),
            new("BottomRight", PageWidth - FiducialMargin - half, PageHeight - FiducialMargin - half, FiducialSize)
        ];
    }

    private static void DrawCornerFiducials(SKCanvas canvas, IEnumerable<CornerFiducial> fiducials)
    {
        using var paint = new SKPaint
        {
            Color = SKColors.Black,
            Style = SKPaintStyle.Fill,
            IsAntialias = false
        };

        foreach (var f in fiducials)
        {
            float half = f.Size / 2f;
            canvas.DrawRect(f.CenterX - half, f.CenterY - half, f.Size, f.Size, paint);
        }
    }

    private static void DrawHeader(SKCanvas canvas, AnswerSheetSpec spec)
    {
        using var titleFont = CreateBoldFont(14f);
        using var subFont = new SKFont(SKTypeface.Default, 9.5f);

        using var titlePaint = new SKPaint
        {
            Color = SKColors.Black,
            IsAntialias = true
        };

        using var subPaint = new SKPaint
        {
            Color = SKColors.Black,
            IsAntialias = true
        };

        using var linePaint = new SKPaint
        {
            Color = SKColors.Black,
            StrokeWidth = 1f,
            Style = SKPaintStyle.Stroke
        };

        canvas.DrawText(spec.Title, 56f, 66f, SKTextAlign.Left, titleFont, titlePaint);
        canvas.DrawText("Use 2B pencil only. Fill circles completely.", 56f, 82f, SKTextAlign.Left, subFont, subPaint);
        canvas.DrawText("Name: _______________________________________", 320f, 82f, SKTextAlign.Left, subFont, subPaint);
        canvas.DrawLine(56f, 92f, PageWidth - 56f, 92f, linePaint);
    }

    private static void DrawDigitGridSection(
        SKCanvas canvas,
        string title,
        string groupName,
        int digitCount,
        string? prefilledDigits,
        float originX,
        float originY,
        float colSpacing,
        float rowSpacing,
        List<BubbleCoordinate> bubbles)
    {
        using var headerFont = CreateBoldFont(10f);
        using var digitFont = new SKFont(SKTypeface.Default, 7.5f);
        using var writeBoxFont = CreateBoldFont(11f);

        using var headerPaint = new SKPaint
        {
            Color = SKColors.Black,
            IsAntialias = true
        };

        using var boxPaint = new SKPaint
        {
            Color = SKColors.Black,
            StrokeWidth = 0.9f,
            Style = SKPaintStyle.Stroke,
            IsAntialias = true
        };

        using var bubbleStroke = new SKPaint
        {
            Color = SKColors.Black,
            StrokeWidth = 0.9f,
            Style = SKPaintStyle.Stroke,
            IsAntialias = true
        };

        using var bubbleFill = new SKPaint
        {
            Color = SKColors.Black,
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        };

        using var digitTextPaint = new SKPaint
        {
            Color = SKColors.DarkGray,
            IsAntialias = true
        };

        using var writeBoxTextPaint = new SKPaint
        {
            Color = SKColors.Black,
            IsAntialias = true
        };

        canvas.DrawText(title, originX, originY, SKTextAlign.Left, headerFont, headerPaint);

        float writeBoxTop = originY + 8f;
        float writeBoxHeight = 18f;
        float gridStartY = writeBoxTop + writeBoxHeight + 14f;

        for (int col = 0; col < digitCount; col++)
        {
            float colLeft = originX + (col * colSpacing);
            float centerX = colLeft + (colSpacing / 2f);

            // กล่องสี่เหลี่ยมด้านบนสำหรับเขียนตัวเลขด้วยลายมือ (หรือพิมพ์ค่า Pre-filled)
            canvas.DrawRect(colLeft + 1.5f, writeBoxTop, colSpacing - 3f, writeBoxHeight, boxPaint);

            char? prefilledChar = (!string.IsNullOrEmpty(prefilledDigits) && col < prefilledDigits.Length)
                ? prefilledDigits[col]
                : null;

            if (prefilledChar.HasValue)
            {
                canvas.DrawText(prefilledChar.Value.ToString(), centerX, writeBoxTop + 13.5f, SKTextAlign.Center, writeBoxFont, writeBoxTextPaint);
            }

            // วงกลมเลข 0 - 9 ในแต่ละหลัก
            for (int digit = 0; digit <= 9; digit++)
            {
                float centerY = gridStartY + (digit * rowSpacing);
                string digitStr = digit.ToString();

                bool isPrefilledBubble = prefilledChar.HasValue && (prefilledChar.Value - '0') == digit;

                if (isPrefilledBubble)
                {
                    canvas.DrawCircle(centerX, centerY, BubbleRadius, bubbleFill);
                }
                else
                {
                    canvas.DrawCircle(centerX, centerY, BubbleRadius, bubbleStroke);
                    canvas.DrawText(digitStr, centerX, centerY + 2.7f, SKTextAlign.Center, digitFont, digitTextPaint);
                }

                bubbles.Add(new BubbleCoordinate(
                    Group: groupName,
                    Index: col + 1,
                    Value: digitStr,
                    CenterX: centerX,
                    CenterY: centerY,
                    Radius: BubbleRadius));
            }
        }
    }

    private static void DrawAnswerSection(
        SKCanvas canvas,
        AnswerSheetSpec spec,
        float originX,
        float originY,
        List<BubbleCoordinate> bubbles)
    {
        using var sectionFont = CreateBoldFont(11f);
        using var qNumFont = CreateBoldFont(9.5f);
        using var choiceFont = new SKFont(SKTypeface.Default, 8f);

        using var sectionPaint = new SKPaint
        {
            Color = SKColors.Black,
            IsAntialias = true
        };

        using var qNumPaint = new SKPaint
        {
            Color = SKColors.Black,
            IsAntialias = true
        };

        using var choicePaint = new SKPaint
        {
            Color = SKColors.DarkGray,
            IsAntialias = true
        };

        using var bubbleStroke = new SKPaint
        {
            Color = SKColors.Black,
            StrokeWidth = 1f,
            Style = SKPaintStyle.Stroke,
            IsAntialias = true
        };

        using var framePaint = new SKPaint
        {
            Color = SKColors.Black,
            StrokeWidth = 0.8f,
            Style = SKPaintStyle.Stroke
        };

        canvas.DrawText($"ANSWERS ({spec.QuestionCount} QUESTIONS)", originX, originY - 12f, SKTextAlign.Left, sectionFont, sectionPaint);

        // แบ่งข้อสอบออกเป็น 2 คอลัมน์ (เช่น 30 ข้อ = คอลัมน์ละ 15 ข้อ)
        int itemsPerColumn = (int)Math.Ceiling(spec.QuestionCount / 2.0);
        float columnBlockWidth = 245f;
        float rowHeight = 25f;
        float choiceSpacing = 24f;
        var labels = spec.ChoiceLabels;

        for (int q = 1; q <= spec.QuestionCount; q++)
        {
            int colBlock = (q - 1) / itemsPerColumn;
            int rowInBlock = (q - 1) % itemsPerColumn;

            float blockX = originX + (colBlock * columnBlockWidth);
            float centerY = originY + 14f + (rowInBlock * rowHeight);

            // วาดเลขข้อ
            canvas.DrawText($"{q}.", blockX + 24f, centerY + 3.2f, SKTextAlign.Right, qNumFont, qNumPaint);

            // วาดตัวเลือก A, B, C, D, E
            for (int c = 0; c < labels.Count; c++)
            {
                float centerX = blockX + 44f + (c * choiceSpacing);
                string choiceLabel = labels[c];

                canvas.DrawCircle(centerX, centerY, BubbleRadius, bubbleStroke);
                canvas.DrawText(choiceLabel, centerX, centerY + 2.8f, SKTextAlign.Center, choiceFont, choicePaint);

                bubbles.Add(new BubbleCoordinate(
                    Group: "Question",
                    Index: q,
                    Value: choiceLabel,
                    CenterX: centerX,
                    CenterY: centerY,
                    Radius: BubbleRadius));
            }
        }

        // ตีกรอบรอบส่วนคำตอบ
        float boxHeight = (itemsPerColumn * rowHeight) + 16f;
        canvas.DrawRect(originX - 6f, originY - 4f, PageWidth - (originX * 2) + 12f, boxHeight, framePaint);
    }
}
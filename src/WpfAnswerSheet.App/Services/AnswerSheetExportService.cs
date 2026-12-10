using System.IO;
using WpfAnswerSheet.Core;
using WpfAnswerSheet.PdfGen;

namespace WpfAnswerSheet.App.Services;

public sealed record GeneratedSheetArtifacts(
    string PdfPath,
    string LayoutJsonPath,
    int BubbleCount,
    int CornerMarkCount);

public sealed class AnswerSheetExportService
{
    private readonly SkiaAnswerSheetGenerator _generator = new();

    public GeneratedSheetArtifacts CreateSheetAndLayout(
        AnswerSheetSpec spec,
        string outputPdfPath,
        string outputLayoutJsonPath)
    {
        ArgumentNullException.ThrowIfNull(spec);
        if (string.IsNullOrWhiteSpace(outputPdfPath))
            throw new ArgumentException("กรุณาระบุพาธไฟล์ PDF", nameof(outputPdfPath));
        if (string.IsNullOrWhiteSpace(outputLayoutJsonPath))
            throw new ArgumentException("กรุณาระบุพาธไฟล์ Layout JSON", nameof(outputLayoutJsonPath));

        spec.Validate();

        AnswerSheetLayout layout = _generator.Generate(
            spec: spec,
            outputPdfPath: outputPdfPath,
            outputLayoutJsonPath: outputLayoutJsonPath);

        return new GeneratedSheetArtifacts(
            PdfPath: Path.GetFullPath(outputPdfPath),
            LayoutJsonPath: Path.GetFullPath(outputLayoutJsonPath),
            BubbleCount: layout.Bubbles.Count,
            CornerMarkCount: layout.CornerMarks.Count);
    }
}
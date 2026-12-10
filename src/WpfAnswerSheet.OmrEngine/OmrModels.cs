using WpfAnswerSheet.Core;

namespace WpfAnswerSheet.OmrEngine;

public sealed record BubbleReadResult(
    string Group,
    int Index,
    string Value,
    double FillRatio,
    bool IsMarked);

public sealed record FieldReadResult(
    string Group,
    int Index,
    MarkClassification Classification,
    string? SelectedValue,
    IReadOnlyList<string> MarkedValues,
    IReadOnlyList<BubbleReadResult> Bubbles);

public sealed record OmrSheetResult(
    bool CornerAlignmentSucceeded,
    int DetectedCornerCount,
    string? StudentId,
    string? SubjectCode,
    IReadOnlyDictionary<int, FieldReadResult> Questions,
    IReadOnlyList<FieldReadResult> StudentIdFields,
    IReadOnlyList<FieldReadResult> SubjectCodeFields,
    IReadOnlyList<string> Warnings);
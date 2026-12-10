namespace WpfAnswerSheet.PdfGen;

public sealed record BubbleCoordinate(
    string Group,      // "StudentId", "SubjectCode", "Question"
    int Index,         // หลักที่ (1..13 / 1..6) หรือ ข้อที่ (1..30)
    string Value,      // "0".."9" หรือ "A".."E"
    float CenterX,
    float CenterY,
    float Radius);

public sealed record CornerFiducial(
    string Name,       // "TopLeft", "TopRight", "BottomLeft", "BottomRight"
    float CenterX,
    float CenterY,
    float Size);

public sealed record AnswerSheetLayout(
    float PageWidthPt,
    float PageHeightPt,
    int StudentIdDigits,
    int SubjectDigits,
    int QuestionCount,
    int ChoiceCount,
    IReadOnlyList<CornerFiducial> CornerMarks,
    IReadOnlyList<BubbleCoordinate> Bubbles);
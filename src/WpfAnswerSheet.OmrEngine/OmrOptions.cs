namespace WpfAnswerSheet.OmrEngine;

public sealed record OmrOptions
{
    // สัดส่วนรัศมีด้านในที่ใช้วัดรอยดินสอ (0.72 = เผื่อระยะไม่ให้กินเส้นขอบวงกลม)
    public double InnerRadiusRatio { get; init; } = 0.72;

    // สัดส่วนพื้นที่มืดในวงกลมที่ถือว่า "มีการฝน" (เช่น 0.35 = 35% ของพื้นที่วงกลมด้านใน)
    public double MarkFillThreshold { get; init; } = 0.35;

    // ความต่างขั้นต่ำระหว่างคะแนนความเข้มของตัวเลือกสูงสุดกับรองลงมา เพื่อลดโอกาสจับรอยเปื้อนจางๆ เป็นคำตอบ
    public double MinDominanceGap { get; init; } = 0.08;

    // ค่า Adaptive Threshold block size (ต้องเป็นเลขคี่)
    public int AdaptiveBlockSize { get; init; } = 31;

    // ค่า C ของ Adaptive Threshold
    public double AdaptiveC { get; init; } = 12.0;

    // เปิดใช้งานการตรวจจับและหมุนภาพกลับหัว 180 องศาอัตโนมัติ (เหมาะสำหรับงานสแกน ADF)
    public bool AutoCorrectUpsideDown { get; init; } = true;

    // อนุญาตให้คำนวณมุมที่ 4 จาก 3 มุมที่ตรวจพบเพื่อทำ Perspective Warp แทนการ Resize แบบหยาบ
    public bool InferMissingFourthCorner { get; init; } = true;
}
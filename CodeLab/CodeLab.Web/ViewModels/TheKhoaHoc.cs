namespace CodeLab.Web.ViewModels;

// Tiến trình bài giảng tách biệt với phần trăm hoàn thành chương ở trang Tiến độ.
public record TheKhoaHoc(int Ma, string Ten, string MoTa, string TrinhDo, decimal Gia,
    bool MoBan, string? Anh, int NgonNgu, bool DaHoc, int SoBai, int SoTap, int Xong,
    int? Tiep, DateTime? GanNhat);

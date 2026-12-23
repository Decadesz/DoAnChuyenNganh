namespace CodeLab.Web.ViewModels;

public record MucHoc(int Id, string Ten, bool LaBaiTap, bool BatBuoc, bool DaXong, bool HienThi, decimal? Diem);

public record TienDoChuong(string Ten, List<MucHoc> Muc)
{
    // Chương trống không tự hoàn thành. Mục tự chọn không cản tiến độ.
    public bool DaXong => Muc.Count > 0 && Muc.All(x => !x.BatBuoc || x.DaXong);
    public int ConLai => Muc.Count(x => x.BatBuoc && !x.DaXong);
}

public record TienDoKhoa(int Id, string Ten, List<TienDoChuong> Chuong)
{
    public int DaXong => Chuong.Count(c => c.DaXong);
    public decimal? PhanTram => Chuong.Count == 0 ? null :
        Math.Round(100m * DaXong / Chuong.Count, 2, MidpointRounding.AwayFromZero);
    public MucHoc? TiepTheo => Chuong.SelectMany(c => c.Muc)
        .FirstOrDefault(x => x.BatBuoc && !x.DaXong && x.HienThi);
}

public record LanNop(long Id, int MaBaiTap, string TenBai, string TenKhoa, string NgonNgu,
    DateTime NgayNop, string TrangThai, decimal? Diem, int Dat, int Tong, bool ChoLamLai);

public class LichSuVm
{
    public int? Khoa { get; set; }
    public string? Tim { get; set; }
    public string? Loc { get; set; }
    public int Trang { get; set; }
    public int SoTrang { get; set; }
    public int Tong { get; set; }
    public Dictionary<int,string> KhoaHoc { get; set; } = new();
    public List<LanNop> DanhSach { get; set; } = new();
    public static string Nhan(string ma) => ma switch
    {
        "Accepted" => "Đã giải", "WrongAnswer" => "Sai đáp án",
        "CompileError" => "Lỗi biên dịch", "RuntimeError" => "Lỗi thực thi",
        "TimeLimit" => "Quá thời gian", "MemoryLimit" => "Vượt bộ nhớ",
        "ServiceError" => "Lỗi dịch vụ", "ChoCham" => "Chờ chấm", "DangCham" => "Đang chấm",
        _ => ma
    };
}

public record DongThang(int Thang, decimal Thu, int Don, int MienPhi, int Moi);
public record DongKhoa(string Ten, int NguoiMua, int Don, int MienPhi, decimal Thu);
public class ThongKeVm
{
    public int Nam { get; set; }
    public int Thang { get; set; }
    public int TongHocVien { get; set; }
    public int BiKhoa { get; set; }
    public int NguoiMua { get; set; }
    public List<DongThang> TheoThang { get; set; } = new();
    public List<DongKhoa> TheoKhoa { get; set; } = new();
    public decimal DoanhThu => TheoThang.Sum(x => x.Thu);
    public int SoDon => TheoThang.Sum(x => x.Don);
    public int MienPhi => TheoThang.Sum(x => x.MienPhi);
    public int Moi => TheoThang.Sum(x => x.Moi);
}

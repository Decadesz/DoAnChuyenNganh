namespace CodeLab.Web.Models;
public partial class BaiNop
{
    public long MaBaiNop
    {
        get; set;
    }
    public string MaHocVien { get; set; } = "";
    public int MaKhoaHoc
    {
        get; set;
    }
    public int MaBaiTap
    {
        get; set;
    }
    public int MaNgonNgu
    {
        get; set;
    }
    public string MaNguon { get; set; } = "";
    public string MaJDoodleLucNop { get; set; } = "";
    public int PhienBanJDoodleLucNop
    {
        get; set;
    }
    public string KieuSoSanhLucNop { get; set; } = "";
    public int GioiHanThoiGianMsLucNop
    {
        get; set;
    }
    public int GioiHanBoNhoKBLucNop
    {
        get; set;
    }
    public string TrangThai { get; set; } = "";
    public decimal? Diem
    {
        get; set;
    }
    public int TongTestCham
    {
        get; set;
    }
    public int SoTestDat
    {
        get; set;
    }
    public decimal? ThoiGianMs
    {
        get; set;
    }
    public decimal? BoNhoKB
    {
        get; set;
    }
    public string? ThongBaoLoi
    {
        get; set;
    }
    public DateTime NgayNop
    {
        get; set;
    }
    public DateTime? BatDauCham
    {
        get; set;
    }
    public DateTime? KetThucCham
    {
        get; set;
    }
    public byte[] RowVersion { get; set; } = [];
}

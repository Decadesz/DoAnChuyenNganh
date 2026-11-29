namespace CodeLab.Web.Models;
public partial class KetQuaKiemThu
{
    public long MaKetQua
    {
        get; set;
    }
    public long MaBaiNop
    {
        get; set;
    }
    public int MaTest
    {
        get; set;
    }
    public int MaBaiTap
    {
        get; set;
    }
    public int ThuTuLucCham
    {
        get; set;
    }
    public string DauVaoLucCham { get; set; } = "";
    public string DauRaMongDoiLucCham { get; set; } = "";
    public decimal DiemToiDaLucCham
    {
        get; set;
    }
    public string? DauRaThucTe
    {
        get; set;
    }
    public string TrangThai { get; set; } = "";
    public decimal? DiemDat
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
}

namespace CodeLab.Web.Models;
public partial class BaiTap
{
    public int MaBaiTap
    {
        get; set;
    }
    public int MaChuong
    {
        get; set;
    }
    public int MaKhoaHoc
    {
        get; set;
    }
    public string TenBaiTap { get; set; } = "";
    public string DeBai { get; set; } = "";
    public string? MoTaDauVao
    {
        get; set;
    }
    public string? MoTaDauRa
    {
        get; set;
    }
    public int ThuTu
    {
        get; set;
    }
    public bool BatBuoc
    {
        get; set;
    }
    public bool HienThi
    {
        get; set;
    }
    public int GioiHanThoiGianMs
    {
        get; set;
    }
    public int GioiHanBoNhoKB
    {
        get; set;
    }
    public string KieuSoSanh { get; set; } = "";
    public DateTime NgayTao
    {
        get; set;
    }
    public DateTime? NgayCapNhat
    {
        get; set;
    }
    public byte[] RowVersion { get; set; } = [];
}

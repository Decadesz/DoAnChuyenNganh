namespace CodeLab.Web.Models;
public partial class GiaoDichThanhToan
{
    public long MaGiaoDich
    {
        get; set;
    }
    public long MaDonHang
    {
        get; set;
    }
    public long MaLenhThanhToan
    {
        get; set;
    }
    public string? MaPaymentLink
    {
        get; set;
    }
    public string? MaThamChieu
    {
        get; set;
    }
    public decimal SoTien
    {
        get; set;
    }
    public string TrangThai { get; set; } = "";
    public bool DaXacMinh
    {
        get; set;
    }
    public string? PhuongThucXacMinh
    {
        get; set;
    }
    public DateTime? NgayXacMinh
    {
        get; set;
    }
    public string? MaLoi
    {
        get; set;
    }
    public string? ThongBao
    {
        get; set;
    }
    public DateTime NgayTao
    {
        get; set;
    }
    public DateTime? NgayCapNhat
    {
        get; set;
    }
    public DateTime? ThoiDiemThanhToan
    {
        get; set;
    }
    public byte[] RowVersion { get; set; } = [];
}

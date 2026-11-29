namespace CodeLab.Web.Models;
public partial class DonHang
{
    public long MaDonHang
    {
        get; set;
    }
    public string MaHocVien { get; set; } = "";
    public int MaKhoaHoc
    {
        get; set;
    }
    public string TenKhoaHocLucMua { get; set; } = "";
    public decimal SoTien
    {
        get; set;
    }
    public string TrangThai { get; set; } = "";
    public DateTime NgayTao
    {
        get; set;
    }
    public DateTime HetHanLuc
    {
        get; set;
    }
    public DateTime? NgayThanhToan
    {
        get; set;
    }
    public byte[] RowVersion { get; set; } = [];
}
